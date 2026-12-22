import express from 'express';
import fs from 'node:fs';
import path from 'node:path';
import multer from 'multer';
import {
  UPLOADS_DIR,
  attachFilesToUploadItem,
  attachVideoToInstagramReel,
  createInstagramReel,
  createUploadQueueItem,
  deleteInstagramReel,
  deletePlaylistFromDb,
  deleteUploadQueueItem,
  deleteVideoFromDb,
  getInstagramReel,
  getInstagramSummary,
  getMarketVideo,
  getMode,
  getOverviewData,
  getSetting,
  getUploadQueueItem,
  getVideoDetail,
  listComments,
  listInstagramReels,
  listLocalOutputVideos,
  listMarketChannels,
  listMarketVideos,
  listPlaylists,
  listUploadQueue,
  listVideos,
  refreshMarketVideoFileSizes,
  resolveSafeLocalVideoPath,
  seedDefaultInstagramReels,
  seedDefaultMarketVideos,
  seedSeriesBlueprints,
  setMode,
  setSetting,
  updateCommentMeta,
  updateInstagramReel,
  updateMarketVideo,
  updateUploadQueueItem,
  updateVideoHookNote
} from '../db/database.js';
import { resetDemoData } from '../db/seedDemo.js';
import { computeUsFitScore, generateMarkdownReport } from '../services/classifier.js';
import {
  clearInstagramConfig,
  discoverInstagramAccounts,
  getInstagramStatus,
  publishReelToInstagram,
  readInstagramConfig,
  resolveReelVideoFile,
  saveInstagramConfig,
  syncInstagramInsights
} from '../services/instagram.js';
import {
  createLivePlaylist,
  deleteLivePlaylist,
  deleteLiveVideo,
  disconnectAuth,
  disconnectMarketAuth,
  getAuthStatus,
  getAuthUrl,
  getMarketAuthUrl,
  handleAuthCallback,
  handleMarketAuthCallback,
  hasMarketToken,
  saveClientSecretConfig,
  syncLiveData,
  syncMarketChannel,
  uploadMarketVideoToYouTube,
  uploadQueueItemToYouTube
} from '../services/youtube.js';

const storage = multer.diskStorage({
  destination: (_req, _file, cb) => {
    fs.mkdirSync(UPLOADS_DIR, { recursive: true });
    cb(null, UPLOADS_DIR);
  },
  filename: (_req, file, cb) => {
    const ext = path.extname(file.originalname || '').slice(0, 12);
    const safeBase = path
      .basename(file.originalname || 'file', ext)
      .replace(/[^a-zA-Z0-9_-]/g, '_')
      .slice(0, 40);
    cb(null, `${Date.now()}_${safeBase}${ext}`);
  }
});

const upload = multer({
  storage,
  limits: {
    fileSize: 2 * 1024 * 1024 * 1024 // 2GB max video
  }
});

function csvEscape(val) {
  const s = String(val ?? '');
  if (/[",\r\n]/.test(s)) {
    return `"${s.replace(/"/g, '""')}"`;
  }
  return s;
}

export function createApiRouter(db) {
  const router = express.Router();

  // Status & mode
  router.get('/status', (_req, res) => {
    const mode = getMode(db);
    const auth = getAuthStatus(db);
    const channel = mode === 'live'
      ? (auth.channel || { title: 'Chưa kết nối', handle: '@Koi-Flow', url: 'https://www.youtube.com/@Koi-Flow' })
      : getSetting(db, 'demo_channel', { title: 'Koi-Flow', handle: '@Koi-Flow', url: 'https://www.youtube.com/@Koi-Flow' });

    const lastSyncAt = getSetting(db, mode === 'live' ? 'live_last_sync_at' : 'demo_last_sync_at', null);

    res.json({
      mode,
      channel,
      lastSyncAt,
      auth,
      quotaInfo: {
        dailyLimit: 10000,
        uploadCost: 1600,
        maxDailyUploadsApprox: 6
      }
    });
  });

  router.post('/mode', (req, res) => {
    const nextMode = setMode(db, req.body?.mode);
    res.json({ mode: nextMode });
  });

  router.post('/demo/reset', (_req, res) => {
    resetDemoData(db);
    res.json({ ok: true, message: 'Đã khôi phục dữ liệu Demo mặc định.' });
  });

  // OAuth Credentials & Flow
  router.post('/auth/credentials', (req, res) => {
    try {
      let payload = req.body;
      if (typeof payload?.rawJson === 'string') {
        payload = JSON.parse(payload.rawJson);
      }
      saveClientSecretConfig(payload);
      res.json({ ok: true, status: getAuthStatus(db) });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.get('/auth/url', (_req, res) => {
    try {
      const url = getAuthUrl();
      res.json({ url });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.get('/auth/callback', async (req, res) => {
    const code = req.query.code;
    const errParam = req.query.error;
    const stateParam = String(req.query.state || '');
    const marketMatch = stateParam.match(/^market:(JP|KR|TW)$/);

    if (marketMatch) {
      const marketCode = marketMatch[1];
      if (errParam) {
        return res.redirect(`/?tab=markets&marketAuthError=${encodeURIComponent(String(errParam))}`);
      }
      if (!code) {
        return res.redirect('/?tab=markets&marketAuthError=missing_code');
      }
      try {
        await handleMarketAuthCallback(db, marketCode, String(code));
        try {
          await syncMarketChannel(db, marketCode, { days: 28 });
        } catch {
          // User can sync manually later
        }
        return res.redirect(`/?tab=markets&marketConnected=${encodeURIComponent(marketCode)}`);
      } catch (err) {
        return res.redirect(`/?tab=markets&marketAuthError=${encodeURIComponent(err.message)}`);
      }
    }

    if (errParam) {
      return res.redirect(`/?tab=settings&authError=${encodeURIComponent(String(errParam))}`);
    }
    if (!code) {
      return res.redirect('/?tab=settings&authError=missing_code');
    }
    try {
      await handleAuthCallback(db, String(code));
      setMode(db, 'live');
      try {
        await syncLiveData(db, { days: 28 });
      } catch {
        // User can also click Sync manually if first sync fails
      }
      return res.redirect('/?tab=settings&connected=1');
    } catch (err) {
      return res.redirect(`/?tab=settings&authError=${encodeURIComponent(err.message)}`);
    }
  });

  router.post('/auth/disconnect', (_req, res) => {
    disconnectAuth(db);
    res.json({ ok: true, status: getAuthStatus(db) });
  });

  // Sync
  router.post('/sync', async (req, res) => {
    const mode = getMode(db);
    if (mode === 'demo') {
      const now = new Date().toISOString();
      setSetting(db, 'demo_last_sync_at', now);
      return res.json({
        mode: 'demo',
        syncedAt: now,
        warnings: [],
        message: 'Đã làm mới dữ liệu Demo.'
      });
    }

    try {
      const result = await syncLiveData(db, {
        days: Number(req.body?.days || 28),
        playlistId: req.body?.playlistId || ''
      });
      return res.json({ mode: 'live', ...result });
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  // Overview + US Fit Score
  router.get('/overview', (req, res) => {
    const mode = getMode(db);
    const playlistId = String(req.query.playlistId || 'all');
    const days = Number(req.query.days || 28);
    const overview = getOverviewData(db, mode, { playlistId, days });
    const usFit = computeUsFitScore({
      totalViews: overview.totals.views,
      usViews: overview.totals.us_views,
      usAvgViewPct: overview.totals.us_avg_view_pct,
      engagementRatePct: overview.totals.engagement_rate_pct,
      commentStats: overview.commentStats
    });
    res.json({ mode, ...overview, usFit });
  });

  // Playlists
  router.get('/playlists', (_req, res) => {
    const mode = getMode(db);
    res.json({ items: listPlaylists(db, mode) });
  });

  router.post('/playlists', async (req, res) => {
    const mode = getMode(db);
    const title = String(req.body?.title || '').trim();
    const description = String(req.body?.description || '');
    const privacyStatus = String(req.body?.privacyStatus || 'public');
    if (!title) {
      return res.status(400).json({ error: 'Tên Playlist không được để trống.' });
    }

    if (mode === 'demo') {
      const id = `PL_DEMO_${Date.now()}`;
      db.prepare(`
        INSERT INTO playlists (id, mode, title, description, item_count, thumbnail_url, published_at, is_tracked)
        VALUES (?, 'demo', ?, ?, 0, '', ?, 1)
      `).run(id, title, description, new Date().toISOString());
      return res.json({ ok: true, id, title });
    }

    try {
      const created = await createLivePlaylist(db, { title, description, privacyStatus });
      return res.json({ ok: true, id: created.id, title: created.snippet?.title || title });
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  router.delete('/playlists/:id', async (req, res) => {
    const mode = getMode(db);
    const id = String(req.params.id || '').trim();
    if (!id) return res.status(400).json({ error: 'Thiếu ID Playlist.' });

    if (mode === 'demo' || req.query.localOnly === '1') {
      const removed = deletePlaylistFromDb(db, mode, id);
      if (!removed) return res.status(404).json({ error: 'Không tìm thấy Playlist.' });
      return res.json({ ok: true, id, localOnly: true });
    }

    try {
      const result = await deleteLivePlaylist(db, id);
      return res.json(result);
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  // Videos
  router.get('/videos', (req, res) => {
    const mode = getMode(db);
    const items = listVideos(db, mode, {
      playlistId: String(req.query.playlistId || 'all'),
      search: String(req.query.search || ''),
      sort: String(req.query.sort || 'us_views')
    });
    res.json({ items });
  });

  router.get('/videos/:id', (req, res) => {
    const mode = getMode(db);
    const detail = getVideoDetail(db, mode, req.params.id);
    if (!detail) return res.status(404).json({ error: 'Không tìm thấy video.' });
    res.json(detail);
  });

  router.patch('/videos/:id', (req, res) => {
    const mode = getMode(db);
    const ok = updateVideoHookNote(db, mode, req.params.id, req.body?.hook_note ?? '');
    if (!ok) return res.status(404).json({ error: 'Không tìm thấy video.' });
    res.json({ ok: true });
  });

  router.delete('/videos/:id', async (req, res) => {
    const mode = getMode(db);
    const id = String(req.params.id || '').trim();
    if (!id) return res.status(400).json({ error: 'Thiếu ID video.' });

    if (mode === 'demo' || req.query.localOnly === '1') {
      const removed = deleteVideoFromDb(db, mode, id);
      if (!removed) return res.status(404).json({ error: 'Không tìm thấy video.' });
      return res.json({ ok: true, id, localOnly: true });
    }

    try {
      const result = await deleteLiveVideo(db, id);
      return res.json(result);
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  // Comments
  router.get('/comments', (req, res) => {
    const mode = getMode(db);
    const items = listComments(db, mode, {
      videoId: String(req.query.videoId || 'all'),
      sentiment: String(req.query.sentiment || 'all'),
      topic: String(req.query.topic || 'all'),
      search: String(req.query.search || ''),
      onlyUnreviewed: req.query.onlyUnreviewed === '1' || req.query.onlyUnreviewed === 'true'
    });
    res.json({ items });
  });

  router.patch('/comments/:id', (req, res) => {
    const mode = getMode(db);
    const updated = updateCommentMeta(db, mode, req.params.id, req.body || {});
    if (!updated) return res.status(404).json({ error: 'Không tìm thấy bình luận.' });
    res.json(updated);
  });

  // Upload queue
  router.get('/uploads', (_req, res) => {
    const mode = getMode(db);
    res.json({ items: listUploadQueue(db, mode) });
  });

  router.post(
    '/uploads',
    upload.fields([
      { name: 'video', maxCount: 1 },
      { name: 'thumbnail', maxCount: 1 }
    ]),
    (req, res) => {
      const mode = getMode(db);
      const title = String(req.body?.title || '').trim();
      if (!title) {
        return res.status(400).json({ error: 'Tiêu đề video không được để trống.' });
      }

      const videoFile = req.files?.video?.[0];
      const thumbFile = req.files?.thumbnail?.[0];

      const created = createUploadQueueItem(db, mode, {
        title,
        description: req.body?.description || '',
        tags: req.body?.tags || '',
        playlist_id: req.body?.playlist_id || '',
        category_id: req.body?.category_id || '20',
        default_language: req.body?.default_language || 'en',
        privacy_status: req.body?.privacy_status || 'private',
        publish_at: req.body?.publish_at || '',
        is_short: req.body?.is_short !== '0' && req.body?.is_short !== 'false',
        video_filename: videoFile?.filename || '',
        video_original_name: videoFile?.originalname || (mode === 'demo' ? (req.body?.demo_filename || '') : ''),
        video_size_bytes: videoFile?.size || 0,
        thumbnail_filename: thumbFile?.filename || '',
        hook_note: req.body?.hook_note || '',
        episode_code: req.body?.episode_code || '',
        strategy_tag: req.body?.strategy_tag || '',
        schedule_hint: req.body?.schedule_hint || '',
        recording_guide: req.body?.recording_guide || '',
        ai_edit_prompt: req.body?.ai_edit_prompt || '',
        status: 'draft'
      });

      res.json(created);
    }
  );

  router.post('/uploads/seed-series', (_req, res) => {
    const mode = getMode(db);
    const addedCount = seedSeriesBlueprints(db, mode);
    res.json({
      ok: true,
      addedCount,
      items: listUploadQueue(db, mode)
    });
  });

  router.post(
    '/uploads/:id/attach',
    upload.fields([
      { name: 'video', maxCount: 1 },
      { name: 'thumbnail', maxCount: 1 }
    ]),
    (req, res) => {
      const mode = getMode(db);
      const videoFile = req.files?.video?.[0] || null;
      const thumbFile = req.files?.thumbnail?.[0] || null;
      if (!videoFile && !thumbFile) {
        return res.status(400).json({ error: 'Vui lòng chọn file video hoặc thumbnail để gắn vào tập này.' });
      }
      const updated = attachFilesToUploadItem(db, mode, req.params.id, { videoFile, thumbFile });
      if (!updated) return res.status(404).json({ error: 'Không tìm thấy mục upload.' });
      res.json(updated);
    }
  );

  router.patch('/uploads/:id', (req, res) => {
    const mode = getMode(db);
    const updated = updateUploadQueueItem(db, mode, req.params.id, req.body || {});
    if (!updated) return res.status(404).json({ error: 'Không tìm thấy mục upload.' });
    res.json(updated);
  });

  router.delete('/uploads/:id', (req, res) => {
    const mode = getMode(db);
    const ok = deleteUploadQueueItem(db, mode, req.params.id);
    if (!ok) return res.status(404).json({ error: 'Không tìm thấy mục upload.' });
    res.json({ ok: true });
  });

  router.post('/uploads/:id/publish', async (req, res) => {
    const mode = getMode(db);
    const item = getUploadQueueItem(db, mode, req.params.id);
    if (!item) return res.status(404).json({ error: 'Không tìm thấy mục upload.' });
    if (item.status === 'uploading') {
      return res.status(409).json({ error: 'Video này đang được upload.' });
    }
    if (mode === 'live' && (!item.video_filename || !fs.existsSync(path.join(UPLOADS_DIR, item.video_filename)))) {
      return res.status(400).json({
        error: "Vui lòng bấm 'Chèn Video' để gắn file .mp4/.mov cho tập này trước khi Upload lên YouTube."
      });
    }

    updateUploadQueueItem(db, mode, item.id, {
      status: 'uploading',
      upload_progress: 5,
      error_message: ''
    });

    if (mode === 'demo') {
      // Simulate quick background progress in Demo mode
      let pct = 15;
      const timer = setInterval(() => {
        pct += 30;
        if (pct < 100) {
          updateUploadQueueItem(db, 'demo', item.id, { upload_progress: pct });
        } else {
          clearInterval(timer);
          const demoVidId = `KF_DEMO_${item.id}`;
          updateUploadQueueItem(db, 'demo', item.id, {
            status: 'uploaded',
            upload_progress: 100,
            youtube_video_id: demoVidId
          });
          db.prepare(`
            INSERT INTO videos (
              id, mode, playlist_id, title, description, tags, published_at, privacy_status,
              duration_sec, is_short, thumbnail_url, views, likes, comments_count, shares,
              subscribers_gained, us_views, us_watch_time_min, us_avg_view_duration_sec,
              us_avg_view_pct, global_watch_time_min, global_avg_view_duration_sec,
              global_avg_view_pct, us_subscribers_gained, hook_note, updated_at
            ) VALUES (?, 'demo', ?, ?, ?, ?, ?, ?, 26, ?, '', 120, 14, 2, 3, 2, 72, 31.2, 26, 98.0, 48.0, 24, 91.5, 2, ?, ?)
            ON CONFLICT(id, mode) DO NOTHING
          `).run(
            demoVidId,
            item.playlist_id || 'PL_CARP_US_TEST',
            item.title,
            item.description,
            JSON.stringify(item.tags || []),
            new Date().toISOString(),
            item.privacy_status || 'private',
            item.is_short ? 1 : 0,
            item.hook_note || '',
            new Date().toISOString()
          );
        }
      }, 350);

      return res.json({ ok: true, mode: 'demo', message: 'Đang mô phỏng upload trong Demo Mode...' });
    }

    // Live YouTube resumable upload in background
    (async () => {
      try {
        const result = await uploadQueueItemToYouTube(db, item, (pct) => {
          updateUploadQueueItem(db, 'live', item.id, { upload_progress: pct });
        });
        updateUploadQueueItem(db, 'live', item.id, {
          status: 'uploaded',
          upload_progress: 100,
          youtube_video_id: result.youtubeVideoId,
          privacy_status: result.actualPrivacyStatus,
          error_message: result.warnings.join(' | ')
        });
      } catch (err) {
        updateUploadQueueItem(db, 'live', item.id, {
          status: 'failed',
          error_message: err.message
        });
      }
    })();

    return res.json({ ok: true, mode: 'live', message: 'Đã bắt đầu upload lên YouTube @Koi-Flow.' });
  });

  // Exports
  router.get('/export/report', (req, res) => {
    const mode = getMode(db);
    const playlistId = String(req.query.playlistId || 'all');
    const days = Number(req.query.days || 28);

    const overview = getOverviewData(db, mode, { playlistId, days });
    const usFit = computeUsFitScore({
      totalViews: overview.totals.views,
      usViews: overview.totals.us_views,
      usAvgViewPct: overview.totals.us_avg_view_pct,
      engagementRatePct: overview.totals.engagement_rate_pct,
      commentStats: overview.commentStats
    });

    const channel = mode === 'live'
      ? getSetting(db, 'live_channel', { handle: '@Koi-Flow' })
      : getSetting(db, 'demo_channel', { handle: '@Koi-Flow' });

    const playlists = listPlaylists(db, mode);
    const pl = playlists.find((p) => p.id === playlistId);
    const comments = listComments(db, mode, {});

    const md = generateMarkdownReport({
      mode,
      channel,
      playlistTitle: pl ? pl.title : 'Tất cả video',
      overview,
      usFit,
      comments
    });

    if (req.query.format === 'json') {
      return res.json({ markdown: md, usFit, overview });
    }

    const dateTag = new Date().toISOString().slice(0, 10);
    res.setHeader('Content-Type', 'text/markdown; charset=utf-8');
    res.setHeader('Content-Disposition', `attachment; filename="koi-flow-us-report-${dateTag}.md"`);
    res.send(md);
  });

  router.get('/export/comments.csv', (req, res) => {
    const mode = getMode(db);
    const items = listComments(db, mode, {
      videoId: String(req.query.videoId || 'all'),
      sentiment: String(req.query.sentiment || 'all'),
      topic: String(req.query.topic || 'all'),
      search: String(req.query.search || '')
    });

    const header = ['Video', 'Author', 'Sentiment', 'Topic', 'Likes', 'PublishedAt', 'Reviewed', 'Comment', 'DevNote'];
    const rows = items.map((c) => [
      csvEscape(c.video_title || c.video_id),
      csvEscape(c.author_name),
      csvEscape(c.sentiment),
      csvEscape(c.topic_tag),
      csvEscape(c.like_count),
      csvEscape(c.published_at),
      csvEscape(c.is_reviewed ? 'Yes' : 'No'),
      csvEscape(c.text),
      csvEscape(c.user_note)
    ].join(','));

    // UTF-8 BOM for clean Vietnamese display in Excel on Windows
    const csv = `\uFEFF${header.join(',')}\r\n${rows.join('\r\n')}`;
    const dateTag = new Date().toISOString().slice(0, 10);
    res.setHeader('Content-Type', 'text/csv; charset=utf-8');
    res.setHeader('Content-Disposition', `attachment; filename="koi-flow-comments-${dateTag}.csv"`);
    res.send(csv);
  });

  // Instagram Reels & Graph API
  router.get('/instagram/status', (_req, res) => {
    const mode = getMode(db);
    res.json({
      mode,
      ...getInstagramStatus(db)
    });
  });

  router.post('/instagram/config', async (req, res) => {
    try {
      const status = await saveInstagramConfig(db, req.body || {});
      res.json({ ok: true, status });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.post('/instagram/discover', async (req, res) => {
    try {
      const saved = readInstagramConfig();
      const token = String(req.body?.accessToken || saved.accessToken || '').trim();
      const { accounts } = await discoverInstagramAccounts(token);
      const selected = accounts[0];
      const status = await saveInstagramConfig(db, {
        accessToken: token,
        igUserId: selected.igUserId,
        igUsername: selected.igUsername,
        igName: selected.igName,
        pageId: selected.pageId,
        pageName: selected.pageName
      });
      res.json({ ok: true, accounts, selected, status });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.post('/instagram/disconnect', (_req, res) => {
    clearInstagramConfig();
    res.json({ ok: true, status: getInstagramStatus(db) });
  });

  router.post('/instagram/sync', async (_req, res) => {
    const mode = getMode(db);
    if (mode === 'demo') {
      setSetting(db, 'demo_ig_last_sync_at', new Date().toISOString());
      return res.json({
        ok: true,
        mode: 'demo',
        message: 'Đang ở Demo Mode — số liệu IG Reels mẫu đã sẵn sàng.'
      });
    }
    try {
      const result = await syncInstagramInsights(db);
      return res.json({ ok: true, mode: 'live', ...result });
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  router.get('/instagram/local-outputs', (_req, res) => {
    res.json({ items: listLocalOutputVideos() });
  });

  router.get('/instagram/reels', (req, res) => {
    const mode = getMode(db);
    const days = Number(req.query.days || 28);
    const items = listInstagramReels(db, mode);
    const summary = getInstagramSummary(db, mode);
    const ytOverview = getOverviewData(db, mode, { playlistId: 'all', days });
    const youtubeComparison = {
      video_count: ytOverview.totals.video_count,
      short_count: ytOverview.totals.short_count,
      views: ytOverview.totals.views,
      us_views: ytOverview.totals.us_views,
      us_share_pct: ytOverview.totals.us_share_pct,
      likes: ytOverview.totals.likes,
      comments_count: ytOverview.totals.comments_count,
      shares: ytOverview.totals.shares,
      engagement_rate_pct: ytOverview.totals.engagement_rate_pct
    };
    res.json({ mode, items, summary, youtubeComparison });
  });

  router.post('/instagram/reels/seed-creatives', (_req, res) => {
    const mode = getMode(db);
    const addedCount = seedDefaultInstagramReels(db, mode, { forceAddMissing: true });
    res.json({ ok: true, addedCount });
  });

  router.post('/instagram/reels', upload.single('video'), (req, res) => {
    try {
      const mode = getMode(db);
      const body = req.body || {};
      const title = String(body.title || '').trim();
      if (!title) {
        return res.status(400).json({ error: 'Vui lòng nhập tiêu đề cho Reel.' });
      }
      const localPath = String(body.video_local_path || '').trim();
      if (localPath && !resolveSafeLocalVideoPath(localPath)) {
        return res.status(400).json({ error: 'File video trong thư mục outputs/ không tồn tại hoặc không hợp lệ.' });
      }

      const item = createInstagramReel(db, mode, {
        code: body.code || '',
        title,
        caption: body.caption || '',
        hashtags: body.hashtags || '',
        videoFile: req.file || null,
        video_local_path: localPath,
        hook_note: body.hook_note || '',
        status: body.status === 'published' ? 'published' : 'draft',
        ig_permalink: body.ig_permalink || ''
      });
      return res.status(201).json(item);
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  router.post('/instagram/reels/:id/attach', upload.single('video'), (req, res) => {
    try {
      const mode = getMode(db);
      const localRelPath = String(req.body?.video_local_path || '').trim();
      if (!req.file && !localRelPath) {
        return res.status(400).json({ error: 'Chưa chọn file video (.mp4) hoặc file trong outputs/.' });
      }
      const updated = attachVideoToInstagramReel(db, mode, req.params.id, {
        videoFile: req.file || null,
        localRelPath
      });
      if (!updated) return res.status(404).json({ error: 'Không tìm thấy Reel.' });
      return res.json(updated);
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }
  });

  router.patch('/instagram/reels/:id', (req, res) => {
    const mode = getMode(db);
    const body = req.body || {};
    const fields = {};

    if (body.code !== undefined) fields.code = String(body.code);
    if (body.title !== undefined) fields.title = String(body.title);
    if (body.caption !== undefined) fields.caption = String(body.caption);
    if (body.hashtags !== undefined) fields.hashtags = String(body.hashtags);
    if (body.hook_note !== undefined) fields.hook_note = String(body.hook_note);
    if (body.ig_permalink !== undefined) fields.ig_permalink = String(body.ig_permalink).trim();
    if (body.status !== undefined && ['draft', 'published', 'failed'].includes(body.status)) {
      fields.status = body.status;
    }

    const intFields = ['views', 'reach', 'likes', 'comments_count', 'shares', 'saves'];
    for (const k of intFields) {
      if (body[k] !== undefined && body[k] !== '') {
        fields[k] = Math.max(0, Math.round(Number(body[k] || 0)));
      }
    }
    if (body.us_pct !== undefined && body.us_pct !== '') {
      fields.us_pct = Math.max(0, Math.min(100, Number(body.us_pct || 0)));
    }
    if (body.avg_watch_sec !== undefined && body.avg_watch_sec !== '') {
      fields.avg_watch_sec = Math.max(0, Number(body.avg_watch_sec || 0));
    }

    const updated = updateInstagramReel(db, mode, req.params.id, fields);
    if (!updated) return res.status(404).json({ error: 'Không tìm thấy Reel.' });
    return res.json({ item: updated, summary: getInstagramSummary(db, mode) });
  });

  router.delete('/instagram/reels/:id', (req, res) => {
    const ok = deleteInstagramReel(db, getMode(db), req.params.id);
    if (!ok) return res.status(404).json({ error: 'Không tìm thấy Reel.' });
    return res.json({ ok: true });
  });

  router.post('/instagram/reels/:id/publish', (req, res) => {
    const mode = getMode(db);
    const item = getInstagramReel(db, mode, req.params.id);
    if (!item) return res.status(404).json({ error: 'Không tìm thấy Reel.' });

    if (mode === 'demo') {
      updateInstagramReel(db, 'demo', item.id, {
        status: 'uploading',
        upload_progress: 25,
        error_message: ''
      });
      setTimeout(() => {
        updateInstagramReel(db, 'demo', item.id, { upload_progress: 65 });
      }, 900);
      setTimeout(() => {
        const fakeId = `179${Date.now().toString().slice(-14)}`;
        updateInstagramReel(db, 'demo', item.id, {
          status: 'published',
          upload_progress: 100,
          ig_media_id: fakeId,
          ig_permalink: 'https://www.instagram.com/reels/',
          published_at: new Date().toISOString(),
          views: item.views || 4200,
          us_pct: item.us_pct || 52.0,
          likes: item.likes || 280,
          comments_count: item.comments_count || 14,
          shares: item.shares || 48,
          saves: item.saves || 62
        });
      }, 2200);
      return res.json({ ok: true, mode: 'demo', message: 'Đang mô phỏng đăng Reels lên Instagram (Demo Mode).' });
    }

    const igStatus = getInstagramStatus(db);
    if (!igStatus.isConnected) {
      return res.status(400).json({
        error: 'Chưa kết nối Instagram Graph API. Hãy cấu hình Access Token + IG User ID ở bên dưới hoặc dùng nút Copy Caption để đăng thủ công.'
      });
    }

    try {
      resolveReelVideoFile(item);
    } catch (err) {
      return res.status(400).json({ error: err.message });
    }

    updateInstagramReel(db, 'live', item.id, {
      status: 'uploading',
      upload_progress: 10,
      error_message: ''
    });

    (async () => {
      try {
        const result = await publishReelToInstagram(db, item, (pct, extra = {}) => {
          updateInstagramReel(db, 'live', item.id, {
            upload_progress: pct,
            ...extra
          });
        });
        updateInstagramReel(db, 'live', item.id, {
          status: 'published',
          upload_progress: 100,
          ig_media_id: result.igMediaId,
          ig_container_id: result.igContainerId,
          ig_permalink: result.igPermalink,
          published_at: result.publishedAt,
          error_message: ''
        });
      } catch (err) {
        updateInstagramReel(db, 'live', item.id, {
          status: 'failed',
          error_message: err.message
        });
      }
    })();

    return res.json({ ok: true, mode: 'live', message: 'Đang tải video & đăng tự động lên Instagram Reels...' });
  });

  // Multi-Market Channels (JP / KR / TW)
  router.get('/markets/overview', (req, res) => {
    const days = Number(req.query.days || 28);
    refreshMarketVideoFileSizes(db);
    const usOverview = getOverviewData(db, 'live', { playlistId: 'all', days });
    const usChannel = getSetting(db, 'live_channel', null) || {};
    const usAuth = getAuthStatus(db);

    const us = {
      market_code: 'US',
      label: 'Hoa Kỳ / Tier-1 EN',
      flag: '🇺🇸',
      language_code: 'en',
      is_connected: usAuth.isConnected ? 1 : 0,
      channel_handle: usChannel.handle || '@Koi-Flow',
      channel_title: usChannel.title || 'Koi-Flow',
      channel_url: usChannel.url || 'https://www.youtube.com/@Koi-Flow',
      subscriber_count: Number(usChannel.subscriberCount || 0),
      view_count: Number(usOverview.totals.views || usChannel.viewCount || 0),
      video_count: Number(usOverview.totals.video_count || usChannel.videoCount || 0),
      target_country_views: Number(usOverview.totals.us_views || 0),
      avg_view_pct: Number(usOverview.totals.us_avg_view_pct || usOverview.totals.global_avg_view_pct || 0),
      likes: Number(usOverview.totals.likes || 0),
      comments_count: Number(usOverview.totals.comments_count || 0),
      golden_hours_vn: '05:30 – 08:30 & 23:00 VN (US Peak)'
    };

    const allVideos = listMarketVideos(db, 'all');
    const markets = listMarketChannels(db).map((m) => {
      const uploadedVids = allVideos.filter(
        (v) => v.market_code === m.market_code && v.status === 'uploaded'
      );
      const sumVideoViews = uploadedVids.reduce((acc, v) => acc + Number(v.views || 0), 0);
      const sumLikes = uploadedVids.reduce((acc, v) => acc + Number(v.likes || 0), 0);
      const sumComments = uploadedVids.reduce((acc, v) => acc + Number(v.comments_count || 0), 0);
      return {
        ...m,
        view_count: uploadedVids.length > 0 ? sumVideoViews : Number(m.view_count || 0),
        video_count: uploadedVids.length > 0 ? uploadedVids.length : Number(m.video_count || 0),
        likes: uploadedVids.length > 0 ? sumLikes : Number(m.likes || 0),
        comments_count: uploadedVids.length > 0 ? sumComments : Number(m.comments_count || 0),
        hasToken: hasMarketToken(m.market_code),
        is_connected: hasMarketToken(m.market_code) ? 1 : 0
      };
    });
    const reqMarket = String(req.query.market || 'all').toUpperCase();
    const videos = reqMarket === 'ALL' ? allVideos : allVideos.filter((v) => v.market_code === reqMarket);
    res.json({ us, markets, videos });
  });

  router.post('/markets/sync-all', async (req, res) => {
    const days = Number(req.body?.days || 28);
    const results = {};
    const warnings = [];
    let syncedCount = 0;

    if (getAuthStatus(db).isConnected) {
      try {
        const sr = await syncLiveData(db, { days });
        const usTotals = getOverviewData(db, 'live', { playlistId: 'all', days }).totals;
        results.US = { ok: true, views: usTotals.views, videoCount: usTotals.video_count };
        if (sr.warnings?.length) warnings.push(...sr.warnings);
        syncedCount += 1;
      } catch (err) {
        results.US = { ok: false, error: err.message };
        warnings.push(`US: ${err.message}`);
      }
    }

    for (const code of ['JP', 'KR', 'TW']) {
      if (!hasMarketToken(code)) continue;
      try {
        const sr = await syncMarketChannel(db, code, { days });
        results[code] = { ok: true, views: sr.channel?.view_count || 0, videoCount: sr.channel?.video_count || 0 };
        if (sr.warnings?.length) warnings.push(...sr.warnings.map((w) => `${code}: ${w}`));
        syncedCount += 1;
      } catch (err) {
        results[code] = { ok: false, error: err.message };
        warnings.push(`${code}: ${err.message}`);
      }
    }

    res.json({ ok: true, syncedCount, results, warnings });
  });

  router.post('/markets/seed', (_req, res) => {
    const addedCount = seedDefaultMarketVideos(db);
    res.json({ ok: true, addedCount });
  });

  router.get('/markets/:code/auth/url', (req, res) => {
    try {
      const url = getMarketAuthUrl(req.params.code);
      res.json({ url });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.post('/markets/:code/auth/disconnect', (req, res) => {
    try {
      const channel = disconnectMarketAuth(db, req.params.code);
      res.json({ ok: true, channel });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.post('/markets/:code/sync', async (req, res) => {
    try {
      const result = await syncMarketChannel(db, req.params.code, { days: Number(req.body?.days || 28) });
      res.json({ ok: true, ...result });
    } catch (err) {
      res.status(400).json({ error: err.message });
    }
  });

  router.patch('/markets/videos/:id', (req, res) => {
    const body = req.body || {};
    const fields = {};
    if (body.title !== undefined) fields.title = String(body.title);
    if (body.description !== undefined) fields.description = String(body.description);
    if (body.tags !== undefined) fields.tags = body.tags;
    if (body.privacy_status !== undefined && ['private', 'unlisted', 'public'].includes(body.privacy_status)) {
      fields.privacy_status = body.privacy_status;
    }
    if (body.video_local_path !== undefined) {
      const nextRel = String(body.video_local_path || '').trim().replace(/\\/g, '/');
      const safePath = resolveSafeLocalVideoPath(nextRel);
      if (!safePath) {
        return res.status(400).json({ error: `Không tìm thấy file video outputs/${nextRel}.` });
      }
      fields.video_local_path = nextRel;
      fields.video_original_name = path.basename(safePath);
      fields.video_size_bytes = fs.statSync(safePath).size;
    }
    const updated = updateMarketVideo(db, req.params.id, fields);
    if (!updated) return res.status(404).json({ error: 'Không tìm thấy video thị trường.' });
    return res.json({ item: updated });
  });

  router.post('/markets/videos/:id/publish', (req, res) => {
    const item = getMarketVideo(db, req.params.id);
    if (!item) return res.status(404).json({ error: 'Không tìm thấy video thị trường.' });

    if (!hasMarketToken(item.market_code)) {
      return res.status(400).json({
        error: `Kênh ${item.market_code} chưa kết nối OAuth. Hãy tạo Brand Account và bấm "🔗 Kết nối kênh" trước.`
      });
    }
    if (!resolveSafeLocalVideoPath(item.video_local_path)) {
      return res.status(400).json({
        error: `Chưa tìm thấy file video outputs/${item.video_local_path}. Hãy chờ render xong hoặc bấm làm mới.`
      });
    }

    updateMarketVideo(db, item.id, { status: 'uploading', upload_progress: 5, error_message: '' });

    (async () => {
      try {
        const result = await uploadMarketVideoToYouTube(db, item, (pct) => {
          updateMarketVideo(db, item.id, { upload_progress: pct });
        });
        updateMarketVideo(db, item.id, {
          status: 'uploaded',
          upload_progress: 100,
          youtube_video_id: result.youtubeVideoId,
          privacy_status: result.actualPrivacyStatus,
          error_message: ''
        });
      } catch (err) {
        updateMarketVideo(db, item.id, {
          status: 'failed',
          error_message: err.message
        });
      }
    })();

    return res.json({ ok: true, message: `Đang upload ${item.code} lên kênh YouTube ${item.market_code}...` });
  });

  return router;
}
