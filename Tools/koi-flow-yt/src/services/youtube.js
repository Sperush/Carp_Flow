import fs from 'node:fs';
import path from 'node:path';
import { google } from 'googleapis';
import {
  DATA_DIR,
  UPLOADS_DIR,
  deletePlaylistFromDb,
  deleteVideoFromDb,
  getMarketChannel,
  getSetting,
  listMarketVideos,
  resolveSafeLocalVideoPath,
  setSetting,
  updateMarketChannel,
  updateMarketVideo
} from '../db/database.js';
import { classifyComment } from './classifier.js';

const CLIENT_SECRET_PATH = path.join(DATA_DIR, 'client_secret.json');
const TOKENS_PATH = path.join(DATA_DIR, 'tokens.json');

const SCOPES = [
  'https://www.googleapis.com/auth/youtube.upload',
  'https://www.googleapis.com/auth/youtube',
  'https://www.googleapis.com/auth/youtube.force-ssl',
  'https://www.googleapis.com/auth/yt-analytics.readonly'
];

export function getPort() {
  return Number(process.env.PORT || 4321);
}

export function getRedirectUri() {
  return `http://localhost:${getPort()}/api/auth/callback`;
}

function readClientSecretConfig() {
  if (!fs.existsSync(CLIENT_SECRET_PATH)) return null;
  try {
    const raw = JSON.parse(fs.readFileSync(CLIENT_SECRET_PATH, 'utf8'));
    const section = raw.web || raw.installed || raw;
    if (!section.client_id || !section.client_secret) return null;
    return {
      client_id: String(section.client_id).trim(),
      client_secret: String(section.client_secret).trim(),
      redirect_uris: Array.isArray(section.redirect_uris) ? section.redirect_uris : []
    };
  } catch {
    return null;
  }
}

export function saveClientSecretConfig(payload) {
  let normalized;
  if (payload && (payload.web || payload.installed)) {
    const section = payload.web || payload.installed;
    if (!section.client_id || !section.client_secret) {
      throw new Error('File JSON không chứa client_id hoặc client_secret hợp lệ.');
    }
    normalized = payload;
  } else if (payload && payload.client_id && payload.client_secret) {
    normalized = {
      web: {
        client_id: String(payload.client_id).trim(),
        client_secret: String(payload.client_secret).trim(),
        redirect_uris: [getRedirectUri()]
      }
    };
  } else {
    throw new Error('Vui lòng cung cấp file client_secret.json từ Google Cloud Console hoặc nhập đủ Client ID và Client Secret.');
  }

  fs.mkdirSync(DATA_DIR, { recursive: true });
  fs.writeFileSync(CLIENT_SECRET_PATH, JSON.stringify(normalized, null, 2), 'utf8');
  return true;
}

function readTokens() {
  if (!fs.existsSync(TOKENS_PATH)) return null;
  try {
    return JSON.parse(fs.readFileSync(TOKENS_PATH, 'utf8'));
  } catch {
    return null;
  }
}

function writeTokens(tokens) {
  fs.mkdirSync(DATA_DIR, { recursive: true });
  fs.writeFileSync(TOKENS_PATH, JSON.stringify(tokens, null, 2), 'utf8');
}

function createOAuthClient() {
  const cfg = readClientSecretConfig();
  if (!cfg) {
    throw new Error('Chưa cấu hình OAuth client_secret.json. Vào tab Cài đặt để nạp key từ Google Cloud.');
  }
  const oauth2Client = new google.auth.OAuth2(
    cfg.client_id,
    cfg.client_secret,
    getRedirectUri()
  );

  const tokens = readTokens();
  if (tokens) {
    oauth2Client.setCredentials(tokens);
  }

  oauth2Client.on('tokens', (newTokens) => {
    const current = readTokens() || {};
    writeTokens({ ...current, ...newTokens });
  });

  return oauth2Client;
}

export function getAuthStatus(db) {
  const cfg = readClientSecretConfig();
  const tokens = readTokens();
  const liveChannel = getSetting(db, 'live_channel', null);
  const clientIdMasked = cfg?.client_id
    ? `${cfg.client_id.slice(0, 14)}...${cfg.client_id.slice(-18)}`
    : null;

  return {
    hasClientSecret: Boolean(cfg),
    clientIdMasked,
    isConnected: Boolean(cfg && tokens && (tokens.access_token || tokens.refresh_token)),
    redirectUri: getRedirectUri(),
    channel: liveChannel
  };
}

export function getAuthUrl() {
  const oauth2Client = createOAuthClient();
  return oauth2Client.generateAuthUrl({
    access_type: 'offline',
    prompt: 'consent',
    scope: SCOPES
  });
}

export async function handleAuthCallback(db, code) {
  const oauth2Client = createOAuthClient();
  const { tokens } = await oauth2Client.getToken(code);
  writeTokens(tokens);
  oauth2Client.setCredentials(tokens);

  const youtube = google.youtube({ version: 'v3', auth: oauth2Client });
  const res = await youtube.channels.list({
    part: ['snippet', 'statistics', 'contentDetails'],
    mine: true
  });

  const ch = res.data.items?.[0];
  if (ch) {
    const info = {
      id: ch.id,
      title: ch.snippet?.title || 'Koi-Flow',
      handle: ch.snippet?.customUrl || '@Koi-Flow',
      url: ch.snippet?.customUrl ? `https://www.youtube.com/${ch.snippet.customUrl}` : `https://www.youtube.com/channel/${ch.id}`,
      subscriberCount: Number(ch.statistics?.subscriberCount || 0),
      viewCount: Number(ch.statistics?.viewCount || 0),
      videoCount: Number(ch.statistics?.videoCount || 0),
      uploadsPlaylistId: ch.contentDetails?.relatedPlaylists?.uploads || ''
    };
    setSetting(db, 'live_channel', info);
  }
  return true;
}

export function disconnectAuth(db) {
  if (fs.existsSync(TOKENS_PATH)) {
    fs.unlinkSync(TOKENS_PATH);
  }
  setSetting(db, 'live_channel', null);
}

export function parseIsoDurationSec(iso) {
  if (!iso) return 0;
  const match = String(iso).match(/^PT(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?$/);
  if (!match) return 0;
  const h = Number(match[1] || 0);
  const m = Number(match[2] || 0);
  const s = Number(match[3] || 0);
  return h * 3600 + m * 60 + s;
}

function getDateRange(days = 28) {
  const end = new Date();
  const start = new Date();
  start.setUTCDate(end.getUTCDate() - Math.max(7, Math.min(90, Number(days) || 28)));
  return {
    startDate: start.toISOString().slice(0, 10),
    endDate: end.toISOString().slice(0, 10)
  };
}

export async function createLivePlaylist(db, { title, description = '', privacyStatus = 'public' }) {
  const auth = createOAuthClient();
  const youtube = google.youtube({ version: 'v3', auth });
  const res = await youtube.playlists.insert({
    part: ['snippet', 'status'],
    requestBody: {
      snippet: {
        title: String(title).trim(),
        description: String(description || ''),
        defaultLanguage: 'en'
      },
      status: {
        privacyStatus: privacyStatus === 'private' || privacyStatus === 'unlisted' ? privacyStatus : 'public'
      }
    }
  });

  const p = res.data;
  db.prepare(`
    INSERT INTO playlists (id, mode, title, description, item_count, thumbnail_url, published_at, is_tracked)
    VALUES (?, 'live', ?, ?, 0, ?, ?, 1)
    ON CONFLICT(id, mode) DO UPDATE SET title = excluded.title, description = excluded.description
  `).run(
    p.id,
    p.snippet?.title || title,
    p.snippet?.description || description,
    p.snippet?.thumbnails?.medium?.url || '',
    p.snippet?.publishedAt || new Date().toISOString()
  );

  return p;
}

export async function deleteLivePlaylist(db, playlistId) {
  const id = String(playlistId || '').trim();
  if (!id) {
    throw new Error('Thiếu ID Playlist cần xóa.');
  }

  const auth = createOAuthClient();
  const youtube = google.youtube({ version: 'v3', auth });
  let alreadyDeletedOnYoutube = false;

  try {
    await youtube.playlists.delete({ id });
  } catch (err) {
    const code = Number(err?.code || err?.response?.status || 0);
    const msg = String(err?.message || '').toLowerCase();
    const reasons = (err?.errors || err?.response?.data?.error?.errors || []).map((e) => e.reason);
    if (code === 404 || reasons.includes('playlistNotFound') || msg.includes('not found')) {
      alreadyDeletedOnYoutube = true;
    } else {
      throw err;
    }
  }

  deletePlaylistFromDb(db, 'live', id);
  return { ok: true, id, alreadyDeletedOnYoutube };
}

export async function deleteLiveVideo(db, videoId) {
  const id = String(videoId || '').trim();
  if (!id) {
    throw new Error('Thiếu ID video cần xóa.');
  }

  const auth = createOAuthClient();
  const youtube = google.youtube({ version: 'v3', auth });
  let alreadyDeletedOnYoutube = false;

  try {
    await youtube.videos.delete({ id });
  } catch (err) {
    const code = Number(err?.code || err?.response?.status || 0);
    const msg = String(err?.message || '').toLowerCase();
    const reasons = (err?.errors || err?.response?.data?.error?.errors || []).map((e) => e.reason);
    if (code === 404 || reasons.includes('videoNotFound') || msg.includes('not found')) {
      alreadyDeletedOnYoutube = true;
    } else {
      throw err;
    }
  }

  deleteVideoFromDb(db, 'live', id);
  return { ok: true, id, alreadyDeletedOnYoutube };
}

export async function syncLiveData(db, { days = 28, playlistId = '' } = {}) {
  const auth = createOAuthClient();
  const youtube = google.youtube({ version: 'v3', auth });
  const ytAnalytics = google.youtubeAnalytics({ version: 'v2', auth });
  const warnings = [];

  // 1. Channel details
  const chRes = await youtube.channels.list({
    part: ['snippet', 'statistics', 'contentDetails'],
    mine: true
  });
  const ch = chRes.data.items?.[0];
  if (!ch) {
    throw new Error('Không tìm thấy kênh YouTube nào thuộc tài khoản Google vừa đăng nhập.');
  }

  const uploadsPlaylistId = ch.contentDetails?.relatedPlaylists?.uploads || '';
  const channelInfo = {
    id: ch.id,
    title: ch.snippet?.title || 'Koi-Flow',
    handle: ch.snippet?.customUrl || '@Koi-Flow',
    url: ch.snippet?.customUrl ? `https://www.youtube.com/${ch.snippet.customUrl}` : `https://www.youtube.com/channel/${ch.id}`,
    subscriberCount: Number(ch.statistics?.subscriberCount || 0),
    viewCount: Number(ch.statistics?.viewCount || 0),
    videoCount: Number(ch.statistics?.videoCount || 0),
    uploadsPlaylistId
  };
  setSetting(db, 'live_channel', channelInfo);

  // 2. Playlists
  const plRes = await youtube.playlists.list({
    part: ['snippet', 'contentDetails'],
    mine: true,
    maxResults: 50
  });
  const playlists = plRes.data.items || [];
  const upsertPl = db.prepare(`
    INSERT INTO playlists (id, mode, title, description, item_count, thumbnail_url, published_at, is_tracked)
    VALUES (?, 'live', ?, ?, ?, ?, ?, 1)
    ON CONFLICT(id, mode) DO UPDATE SET
      title = excluded.title,
      description = excluded.description,
      item_count = excluded.item_count,
      thumbnail_url = excluded.thumbnail_url
  `);
  for (const pl of playlists) {
    upsertPl.run(
      pl.id,
      pl.snippet?.title || 'Untitled Playlist',
      pl.snippet?.description || '',
      Number(pl.contentDetails?.itemCount || 0),
      pl.snippet?.thumbnails?.medium?.url || '',
      pl.snippet?.publishedAt || ''
    );
  }

  // Prune any local live playlists that were deleted on YouTube
  const livePlaylistIds = new Set(playlists.map((p) => p.id));
  const localPlRows = db.prepare("SELECT id FROM playlists WHERE mode = 'live'").all();
  for (const row of localPlRows) {
    if (!livePlaylistIds.has(row.id)) {
      deletePlaylistFromDb(db, 'live', row.id);
    }
  }

  // Map videoId -> playlistId (check tracked playlists) and prune ghost "Deleted video" items
  const videoPlaylistMap = new Map();
  for (const pl of playlists) {
    if (playlistId && playlistId !== 'all' && pl.id !== playlistId) continue;
    try {
      const itemsRes = await youtube.playlistItems.list({
        part: ['snippet', 'contentDetails', 'status'],
        playlistId: pl.id,
        maxResults: 50
      });
      let activeCount = 0;
      for (const item of itemsRes.data.items || []) {
        const isGhost = item.snippet?.title === 'Deleted video' || item.status?.privacyStatus === 'privacyStatusUnspecified';
        if (isGhost) {
          try {
            await youtube.playlistItems.delete({ id: item.id });
          } catch {
            // Ignore if already gone or unremovable
          }
          continue;
        }
        activeCount += 1;
        const vid = item.contentDetails?.videoId;
        if (vid && !videoPlaylistMap.has(vid)) {
          videoPlaylistMap.set(vid, pl.id);
        }
      }
      db.prepare("UPDATE playlists SET item_count = ? WHERE mode = 'live' AND id = ?").run(activeCount, pl.id);
    } catch (err) {
      warnings.push(`Không đọc được playlist ${pl.snippet?.title}: ${err.message}`);
    }
  }

  // Also fetch recent uploads if no specific playlist filter or to catch un-playlisted videos
  const allVideoIds = new Set(videoPlaylistMap.keys());
  let fetchedAllUploads = false;
  if ((!playlistId || playlistId === 'all') && uploadsPlaylistId) {
    let pageToken = undefined;
    for (let page = 0; page < 2; page++) {
      const upRes = await youtube.playlistItems.list({
        part: ['contentDetails'],
        playlistId: uploadsPlaylistId,
        maxResults: 50,
        pageToken
      });
      for (const item of upRes.data.items || []) {
        if (item.contentDetails?.videoId) allVideoIds.add(item.contentDetails.videoId);
      }
      pageToken = upRes.data.nextPageToken;
      if (!pageToken) {
        fetchedAllUploads = true;
        break;
      }
    }
  }

  const videoIdList = Array.from(allVideoIds);
  const videoDetails = [];
  for (let i = 0; i < videoIdList.length; i += 50) {
    const batch = videoIdList.slice(i, i + 50);
    const vRes = await youtube.videos.list({
      part: ['snippet', 'statistics', 'contentDetails', 'status'],
      id: batch
    });
    videoDetails.push(...(vRes.data.items || []));
  }

  const nowIso = new Date().toISOString();
  const existingNotesRows = db.prepare("SELECT id, hook_note FROM videos WHERE mode = 'live'").all();
  const hookNoteMap = new Map(existingNotesRows.map((r) => [r.id, r.hook_note]));

  const upsertVideo = db.prepare(`
    INSERT INTO videos (
      id, mode, playlist_id, title, description, tags, published_at, privacy_status,
      duration_sec, is_short, thumbnail_url, views, likes, comments_count,
      hook_note, updated_at
    ) VALUES (?, 'live', ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(id, mode) DO UPDATE SET
      playlist_id = CASE WHEN excluded.playlist_id != '' THEN excluded.playlist_id ELSE videos.playlist_id END,
      title = excluded.title,
      description = excluded.description,
      tags = excluded.tags,
      published_at = excluded.published_at,
      privacy_status = excluded.privacy_status,
      duration_sec = excluded.duration_sec,
      is_short = excluded.is_short,
      thumbnail_url = excluded.thumbnail_url,
      views = excluded.views,
      likes = excluded.likes,
      comments_count = excluded.comments_count,
      updated_at = excluded.updated_at
  `);

  for (const v of videoDetails) {
    const dur = parseIsoDurationSec(v.contentDetails?.duration);
    const isShort = dur > 0 && dur <= 180 ? 1 : 0;
    const thumb = v.snippet?.thumbnails?.high?.url || v.snippet?.thumbnails?.medium?.url || '';
    upsertVideo.run(
      v.id,
      videoPlaylistMap.get(v.id) || '',
      v.snippet?.title || 'Untitled',
      v.snippet?.description || '',
      JSON.stringify(v.snippet?.tags || []),
      v.snippet?.publishedAt || '',
      v.status?.privacyStatus || 'public',
      dur,
      isShort,
      thumb,
      Number(v.statistics?.viewCount || 0),
      Number(v.statistics?.likeCount || 0),
      Number(v.statistics?.commentCount || 0),
      hookNoteMap.get(v.id) || '',
      nowIso
    );
  }

  // When all channel uploads were fetched, refresh playlist membership & prune deleted YouTube videos
  if (fetchedAllUploads) {
    const liveVideoIds = new Set(videoDetails.map((v) => v.id));
    for (const v of videoDetails) {
      db.prepare("UPDATE videos SET playlist_id = ? WHERE mode = 'live' AND id = ?").run(videoPlaylistMap.get(v.id) || '', v.id);
    }
    const localVideoRows = db.prepare("SELECT id FROM videos WHERE mode = 'live'").all();
    for (const row of localVideoRows) {
      if (!liveVideoIds.has(row.id)) {
        deleteVideoFromDb(db, 'live', row.id);
      }
    }
  }

  // 3. YouTube Analytics API (wrapped safely for channels with <48h data)
  const { startDate, endDate } = getDateRange(days);

  try {
    // 3a. Daily global + US trend
    const dailyGlobalRes = await ytAnalytics.reports.query({
      ids: 'channel==MINE',
      startDate,
      endDate,
      metrics: 'views,estimatedMinutesWatched,averageViewPercentage,subscribersGained',
      dimensions: 'day',
      sort: 'day'
    });

    const dailyUsRes = await ytAnalytics.reports.query({
      ids: 'channel==MINE',
      startDate,
      endDate,
      metrics: 'views,estimatedMinutesWatched,averageViewPercentage',
      dimensions: 'day',
      filters: 'country==US',
      sort: 'day'
    });

    const usDayMap = new Map();
    for (const row of dailyUsRes.data.rows || []) {
      usDayMap.set(row[0], {
        us_views: Number(row[1] || 0),
        us_watch_time_min: Number(row[2] || 0),
        us_avg_view_pct: Number(row[3] || 0)
      });
    }

    const upsertDaily = db.prepare(`
      INSERT INTO daily_snapshots (
        mode, date, views, us_views, watch_time_min, us_watch_time_min,
        avg_view_pct, us_avg_view_pct, subscribers_gained
      ) VALUES ('live', ?, ?, ?, ?, ?, ?, ?, ?)
      ON CONFLICT(mode, date) DO UPDATE SET
        views = excluded.views,
        us_views = excluded.us_views,
        watch_time_min = excluded.watch_time_min,
        us_watch_time_min = excluded.us_watch_time_min,
        avg_view_pct = excluded.avg_view_pct,
        us_avg_view_pct = excluded.us_avg_view_pct,
        subscribers_gained = excluded.subscribers_gained
    `);

    for (const row of dailyGlobalRes.data.rows || []) {
      const dateStr = row[0];
      const us = usDayMap.get(dateStr) || { us_views: 0, us_watch_time_min: 0, us_avg_view_pct: 0 };
      upsertDaily.run(
        dateStr,
        Number(row[1] || 0),
        us.us_views,
        Number(row[2] || 0),
        us.us_watch_time_min,
        Number(row[3] || 0),
        us.us_avg_view_pct,
        Number(row[4] || 0)
      );
    }
  } catch (err) {
    warnings.push(`Chưa lấy được biểu đồ Analytics theo ngày (có thể kênh mới đăng video < 48h): ${err.message}`);
  }

  // 3b. Per-video global & US metrics + top countries + traffic sources
  if (videoIdList.length > 0) {
    const updateVidAnalytics = db.prepare(`
      UPDATE videos SET
        shares = ?,
        subscribers_gained = ?,
        global_watch_time_min = ?,
        global_avg_view_duration_sec = ?,
        global_avg_view_pct = ?
      WHERE mode = 'live' AND id = ?
    `);

    const updateVidUsAnalytics = db.prepare(`
      UPDATE videos SET
        us_views = ?,
        us_watch_time_min = ?,
        us_avg_view_duration_sec = ?,
        us_avg_view_pct = ?,
        us_subscribers_gained = ?
      WHERE mode = 'live' AND id = ?
    `);

    const upsertCountry = db.prepare(`
      INSERT INTO video_country_metrics (
        mode, video_id, country_code, views, watch_time_min,
        avg_view_duration_sec, avg_view_pct, likes, shares, subscribers_gained
      ) VALUES ('live', ?, ?, ?, ?, ?, ?, 0, 0, ?)
      ON CONFLICT(mode, video_id, country_code) DO UPDATE SET
        views = excluded.views,
        watch_time_min = excluded.watch_time_min,
        avg_view_duration_sec = excluded.avg_view_duration_sec,
        avg_view_pct = excluded.avg_view_pct,
        subscribers_gained = excluded.subscribers_gained
    `);

    const upsertTraffic = db.prepare(`
      INSERT INTO video_traffic_metrics (mode, video_id, traffic_source, views, watch_time_min)
      VALUES ('live', ?, ?, ?, ?)
      ON CONFLICT(mode, video_id, traffic_source) DO UPDATE SET
        views = excluded.views,
        watch_time_min = excluded.watch_time_min
    `);

    for (let i = 0; i < videoIdList.length; i += 40) {
      const chunk = videoIdList.slice(i, i + 40);
      const vidFilter = `video==${chunk.join(',')}`;

      try {
        const gRes = await ytAnalytics.reports.query({
          ids: 'channel==MINE',
          startDate,
          endDate,
          metrics: 'views,estimatedMinutesWatched,averageViewDuration,averageViewPercentage,shares,subscribersGained',
          dimensions: 'video',
          filters: vidFilter
        });
        for (const r of gRes.data.rows || []) {
          updateVidAnalytics.run(
            Number(r[5] || 0),
            Number(r[6] || 0),
            Number(r[2] || 0),
            Number(r[3] || 0),
            Number(r[4] || 0),
            r[0]
          );
        }

        const usRes = await ytAnalytics.reports.query({
          ids: 'channel==MINE',
          startDate,
          endDate,
          metrics: 'views,estimatedMinutesWatched,averageViewDuration,averageViewPercentage,subscribersGained',
          dimensions: 'video',
          filters: `${vidFilter};country==US`
        });
        for (const r of usRes.data.rows || []) {
          updateVidUsAnalytics.run(
            Number(r[1] || 0),
            Number(r[2] || 0),
            Number(r[3] || 0),
            Number(r[4] || 0),
            Number(r[5] || 0),
            r[0]
          );
        }

        const cRes = await ytAnalytics.reports.query({
          ids: 'channel==MINE',
          startDate,
          endDate,
          metrics: 'views,estimatedMinutesWatched,averageViewDuration,averageViewPercentage,subscribersGained',
          dimensions: 'video,country',
          filters: vidFilter,
          sort: '-views',
          maxResults: 200
        });
        for (const r of cRes.data.rows || []) {
          upsertCountry.run(
            r[0],
            r[1],
            Number(r[2] || 0),
            Number(r[3] || 0),
            Number(r[4] || 0),
            Number(r[5] || 0),
            Number(r[6] || 0)
          );
        }

        const tRes = await ytAnalytics.reports.query({
          ids: 'channel==MINE',
          startDate,
          endDate,
          metrics: 'views,estimatedMinutesWatched',
          dimensions: 'video,insightTrafficSourceType',
          filters: vidFilter,
          sort: '-views',
          maxResults: 200
        });
        for (const r of tRes.data.rows || []) {
          upsertTraffic.run(r[0], r[1], Number(r[2] || 0), Number(r[3] || 0));
        }
      } catch (err) {
        warnings.push(`Một phần số liệu Analytics video chưa sẵn sàng: ${err.message}`);
      }
    }
  }

  // 4. Comments for up to 25 most recent videos
  const existingComments = db.prepare("SELECT id, sentiment, topic_tag, user_note, is_reviewed FROM comments WHERE mode = 'live'").all();
  const commentMetaMap = new Map(existingComments.map((c) => [c.id, c]));

  const upsertComment = db.prepare(`
    INSERT INTO comments (
      id, mode, video_id, author_name, text, like_count, published_at,
      sentiment, topic_tag, user_note, is_reviewed
    ) VALUES (?, 'live', ?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(id, mode) DO UPDATE SET
      text = excluded.text,
      like_count = excluded.like_count
  `);

  const recentVideos = [...videoDetails]
    .sort((a, b) => String(b.snippet?.publishedAt || '').localeCompare(String(a.snippet?.publishedAt || '')))
    .slice(0, 25);

  for (const v of recentVideos) {
    try {
      const cRes = await youtube.commentThreads.list({
        part: ['snippet'],
        videoId: v.id,
        maxResults: 50,
        order: 'relevance',
        textFormat: 'plainText'
      });
      for (const thread of cRes.data.items || []) {
        const top = thread.snippet?.topLevelComment;
        if (!top) continue;
        const cid = top.id;
        const text = top.snippet?.textDisplay || '';
        const prev = commentMetaMap.get(cid);
        const cls = classifyComment(text);
        upsertComment.run(
          cid,
          v.id,
          top.snippet?.authorDisplayName || 'Viewer',
          text,
          Number(top.snippet?.likeCount || 0),
          top.snippet?.publishedAt || '',
          prev ? prev.sentiment : cls.sentiment,
          prev ? prev.topic_tag : cls.topic_tag,
          prev ? prev.user_note : '',
          prev ? prev.is_reviewed : 0
        );
      }
    } catch {
      // Ignore commentsDisabled or video not supporting comments
    }
  }

  setSetting(db, 'live_last_sync_at', nowIso);

  return {
    channel: channelInfo,
    playlistsCount: playlists.length,
    videosCount: videoDetails.length,
    warnings,
    syncedAt: nowIso
  };
}

export async function uploadQueueItemToYouTube(db, item, onProgress) {
  const auth = createOAuthClient();
  const youtube = google.youtube({ version: 'v3', auth });

  const videoPath = path.join(UPLOADS_DIR, item.video_filename || '');
  if (!item.video_filename || !fs.existsSync(videoPath)) {
    throw new Error('Không tìm thấy file video trên máy local để upload.');
  }

  const fileSize = fs.statSync(videoPath).size || item.video_size_bytes || 1;
  const tags = Array.isArray(item.tags) ? item.tags : [];

  const statusObj = {
    privacyStatus: item.privacy_status || 'private',
    selfDeclaredMadeForKids: false
  };
  if (item.publish_at && statusObj.privacyStatus === 'private') {
    const dt = new Date(item.publish_at);
    if (!Number.isNaN(dt.getTime()) && dt.getTime() > Date.now() + 60_000) {
      statusObj.publishAt = dt.toISOString();
    }
  }

  const res = await youtube.videos.insert(
    {
      part: ['snippet', 'status'],
      notifySubscribers: true,
      requestBody: {
        snippet: {
          title: item.title,
          description: item.description || '',
          tags,
          categoryId: item.category_id || '20',
          defaultLanguage: item.default_language || 'en',
          defaultAudioLanguage: item.default_language === 'vi' ? 'vi' : 'en-US'
        },
        status: statusObj
      },
      media: {
        body: fs.createReadStream(videoPath)
      }
    },
    {
      onUploadProgress: (evt) => {
        if (evt && typeof evt.bytesRead === 'number' && onProgress) {
          const pct = Math.min(98, Math.max(1, Math.round((evt.bytesRead / fileSize) * 100)));
          onProgress(pct);
        }
      }
    }
  );

  const videoId = res.data.id;
  const warnings = [];

  if (item.thumbnail_filename) {
    const thumbPath = path.join(UPLOADS_DIR, item.thumbnail_filename);
    if (fs.existsSync(thumbPath)) {
      try {
        await youtube.thumbnails.set({
          videoId,
          media: {
            body: fs.createReadStream(thumbPath)
          }
        });
      } catch (err) {
        warnings.push(`Upload video thành công nhưng chưa gắn được thumbnail (kênh cần xác minh SĐT trên YouTube): ${err.message}`);
      }
    }
  }

  if (item.playlist_id) {
    try {
      await youtube.playlistItems.insert({
        part: ['snippet'],
        requestBody: {
          snippet: {
            playlistId: item.playlist_id,
            resourceId: {
              kind: 'youtube#video',
              videoId
            }
          }
        }
      });
    } catch (err) {
      warnings.push(`Đã up video nhưng chưa thêm được vào playlist: ${err.message}`);
    }
  }

  // Insert starter record in live videos table
  db.prepare(`
    INSERT INTO videos (
      id, mode, playlist_id, title, description, tags, published_at, privacy_status,
      duration_sec, is_short, thumbnail_url, hook_note, updated_at
    ) VALUES (?, 'live', ?, ?, ?, ?, ?, ?, 0, ?, '', ?, ?)
    ON CONFLICT(id, mode) DO NOTHING
  `).run(
    videoId,
    item.playlist_id || '',
    item.title,
    item.description || '',
    JSON.stringify(tags),
    new Date().toISOString(),
    res.data.status?.privacyStatus || statusObj.privacyStatus,
    item.is_short ? 1 : 0,
    item.hook_note || '',
    new Date().toISOString()
  );

  if (onProgress) onProgress(100);
  return {
    youtubeVideoId: videoId,
    actualPrivacyStatus: res.data.status?.privacyStatus || statusObj.privacyStatus,
    warnings
  };
}

// ---------- Multi-Market Brand Account Channels (JP / KR / TW) ----------
export const VALID_MARKETS = ['JP', 'KR', 'TW'];

function normalizeMarketCode(marketCode) {
  const code = String(marketCode || '').toUpperCase();
  if (!VALID_MARKETS.includes(code)) {
    throw new Error(`Thị trường không hợp lệ: ${marketCode}. Chỉ hỗ trợ JP, KR, TW.`);
  }
  return code;
}

export function getMarketTokensPath(marketCode) {
  const code = normalizeMarketCode(marketCode);
  return path.join(DATA_DIR, `tokens_market_${code}.json`);
}

export function readMarketTokens(marketCode) {
  const tp = getMarketTokensPath(marketCode);
  if (!fs.existsSync(tp)) return null;
  try {
    return JSON.parse(fs.readFileSync(tp, 'utf8'));
  } catch {
    return null;
  }
}

function writeMarketTokens(marketCode, tokens) {
  fs.mkdirSync(DATA_DIR, { recursive: true });
  fs.writeFileSync(getMarketTokensPath(marketCode), JSON.stringify(tokens, null, 2), 'utf8');
}

export function hasMarketToken(marketCode) {
  const t = readMarketTokens(marketCode);
  return Boolean(t && (t.access_token || t.refresh_token));
}

function createMarketOAuthClient(marketCode) {
  const code = normalizeMarketCode(marketCode);
  const cfg = readClientSecretConfig();
  if (!cfg) {
    throw new Error('Chưa cấu hình OAuth client_secret.json. Vào tab 6. Cài đặt để nạp key từ Google Cloud.');
  }
  const oauth2Client = new google.auth.OAuth2(
    cfg.client_id,
    cfg.client_secret,
    getRedirectUri()
  );
  const tokens = readMarketTokens(code);
  if (tokens) {
    oauth2Client.setCredentials(tokens);
  }
  oauth2Client.on('tokens', (newTokens) => {
    const current = readMarketTokens(code) || {};
    writeMarketTokens(code, { ...current, ...newTokens });
  });
  return oauth2Client;
}

export function getMarketAuthUrl(marketCode) {
  const code = normalizeMarketCode(marketCode);
  const oauth2Client = createMarketOAuthClient(code);
  return oauth2Client.generateAuthUrl({
    access_type: 'offline',
    prompt: 'select_account consent',
    scope: SCOPES,
    state: `market:${code}`
  });
}

export async function handleMarketAuthCallback(db, marketCode, authCode) {
  const code = normalizeMarketCode(marketCode);
  const oauth2Client = createMarketOAuthClient(code);
  const { tokens } = await oauth2Client.getToken(authCode);
  writeMarketTokens(code, tokens);
  oauth2Client.setCredentials(tokens);

  const youtube = google.youtube({ version: 'v3', auth: oauth2Client });
  const res = await youtube.channels.list({
    part: ['snippet', 'statistics', 'contentDetails'],
    mine: true
  });
  const ch = res.data.items?.[0];
  if (!ch) {
    throw new Error('Tài khoản Google vừa chọn chưa có kênh YouTube nào.');
  }

  const channelUrl = ch.snippet?.customUrl
    ? `https://www.youtube.com/${ch.snippet.customUrl}`
    : `https://www.youtube.com/channel/${ch.id}`;

  return updateMarketChannel(db, code, {
    is_connected: 1,
    channel_id: ch.id,
    channel_title: ch.snippet?.title || `KoiFlow-${code}`,
    channel_handle: ch.snippet?.customUrl || `@KoiFlow-${code}`,
    channel_url: channelUrl,
    subscriber_count: Number(ch.statistics?.subscriberCount || 0),
    view_count: Number(ch.statistics?.viewCount || 0),
    video_count: Number(ch.statistics?.videoCount || 0),
    last_sync_at: new Date().toISOString()
  });
}

export function disconnectMarketAuth(db, marketCode) {
  const code = normalizeMarketCode(marketCode);
  const tp = getMarketTokensPath(code);
  if (fs.existsSync(tp)) {
    fs.unlinkSync(tp);
  }
  return updateMarketChannel(db, code, { is_connected: 0 });
}

export async function syncMarketChannel(db, marketCode, { days = 28 } = {}) {
  const code = normalizeMarketCode(marketCode);
  if (!hasMarketToken(code)) {
    throw new Error(`Kênh thị trường ${code} chưa được kết nối OAuth.`);
  }
  const auth = createMarketOAuthClient(code);
  const youtube = google.youtube({ version: 'v3', auth });
  const ytAnalytics = google.youtubeAnalytics({ version: 'v2', auth });
  const meta = getMarketChannel(db, code);
  const warnings = [];

  const chRes = await youtube.channels.list({
    part: ['snippet', 'statistics', 'contentDetails'],
    mine: true
  });
  const ch = chRes.data.items?.[0];
  if (!ch) {
    throw new Error(`Không tìm thấy kênh YouTube cho thị trường ${code}.`);
  }

  const uploadsPl = ch.contentDetails?.relatedPlaylists?.uploads;
  const localRows = listMarketVideos(db, code);
  const liveIdSet = new Set();
  let fetchedAllUploads = false;
  if (uploadsPl) {
    try {
      let pageToken = undefined;
      for (let page = 0; page < 2; page++) {
        const plRes = await youtube.playlistItems.list({
          part: ['contentDetails'],
          playlistId: uploadsPl,
          maxResults: 50,
          pageToken
        });
        for (const it of plRes.data.items || []) {
          if (it.contentDetails?.videoId) liveIdSet.add(it.contentDetails.videoId);
        }
        pageToken = plRes.data.nextPageToken;
        if (!pageToken) {
          fetchedAllUploads = true;
          break;
        }
      }
    } catch (err) {
      warnings.push(`Chưa đọc được danh sách uploads: ${err.message}`);
    }
  }

  const liveIdList = Array.from(liveIdSet);
  const liveVideos = [];
  for (let i = 0; i < liveIdList.length; i += 50) {
    const chunk = liveIdList.slice(i, i + 50);
    const vRes = await youtube.videos.list({
      part: ['snippet', 'statistics', 'status'],
      id: chunk
    });
    liveVideos.push(...(vRes.data.items || []));
  }

  const liveMap = new Map(liveVideos.map((v) => [v.id, v]));
  const matchedLiveIds = new Set();
  const nowIso = new Date().toISOString();

  let totalVideoViews = 0;
  let totalLikes = 0;
  let totalComments = 0;
  for (const v of liveVideos) {
    totalVideoViews += Number(v.statistics?.viewCount || 0);
    totalLikes += Number(v.statistics?.likeCount || 0);
    totalComments += Number(v.statistics?.commentCount || 0);
  }

  // Reconcile existing local rows against live YouTube videos
  for (const row of localRows) {
    if (!row.youtube_video_id) continue;
    const live = liveMap.get(row.youtube_video_id);
    if (live) {
      matchedLiveIds.add(live.id);
      updateMarketVideo(db, row.id, {
        status: 'uploaded',
        title: live.snippet?.title || row.title,
        description: live.snippet?.description ?? row.description,
        tags: live.snippet?.tags || row.tags || [],
        privacy_status: live.status?.privacyStatus || row.privacy_status,
        views: Number(live.statistics?.viewCount || 0),
        likes: Number(live.statistics?.likeCount || 0),
        comments_count: Number(live.statistics?.commentCount || 0),
        error_message: ''
      });
    } else if (fetchedAllUploads) {
      updateMarketVideo(db, row.id, {
        status: 'deleted',
        views: 0,
        likes: 0,
        comments_count: 0,
        error_message: 'Video đã bị xóa trên YouTube'
      });
    }
  }

  // Auto-import any live YouTube video missing from local DB
  const insertStmt = db.prepare(`
    INSERT INTO market_videos (
      market_code, code, title, description, tags, default_language,
      video_local_path, video_original_name, video_size_bytes,
      privacy_status, schedule_hint, status, upload_progress,
      youtube_video_id, views, likes, comments_count,
      error_message, created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, '', '', 0, ?, ?, 'uploaded', 100, ?, ?, ?, ?, '', ?, ?)
  `);
  let importIdx = 1;
  const existingCodes = new Set(localRows.map((r) => r.code));
  for (const v of liveVideos) {
    if (matchedLiveIds.has(v.id)) continue;
    let newCode = `${code}_YT_${String(importIdx).padStart(2, '0')}`;
    while (existingCodes.has(newCode)) {
      importIdx += 1;
      newCode = `${code}_YT_${String(importIdx).padStart(2, '0')}`;
    }
    existingCodes.add(newCode);
    importIdx += 1;
    insertStmt.run(
      code,
      newCode,
      v.snippet?.title || 'Untitled',
      v.snippet?.description || '',
      JSON.stringify(v.snippet?.tags || []),
      meta?.language_code || 'en',
      v.status?.privacyStatus || 'public',
      meta?.golden_hours_vn || '',
      v.id,
      Number(v.statistics?.viewCount || 0),
      Number(v.statistics?.likeCount || 0),
      Number(v.statistics?.commentCount || 0),
      v.snippet?.publishedAt || nowIso,
      nowIso
    );
  }

  let targetCountryViews = 0;
  let avgViewPct = 0;
  let analyticsHasRows = false;
  try {
    const { startDate, endDate } = getDateRange(days);
    const aRes = await ytAnalytics.reports.query({
      ids: 'channel==MINE',
      startDate,
      endDate,
      metrics: 'views,averageViewPercentage',
      dimensions: 'country'
    });
    const rows = aRes.data.rows || [];
    if (rows.length > 0) analyticsHasRows = true;
    const targetSet = new Set(meta?.country_codes || [code]);
    let weightedSum = 0;
    for (const [country, v, pct] of rows) {
      if (targetSet.has(String(country || '').toUpperCase())) {
        const vv = Number(v || 0);
        targetCountryViews += vv;
        weightedSum += vv * Number(pct || 0);
      }
    }
    avgViewPct = targetCountryViews > 0 ? Number((weightedSum / targetCountryViews).toFixed(1)) : 0;

    if (targetCountryViews === 0) {
      const totRes = await ytAnalytics.reports.query({
        ids: 'channel==MINE',
        startDate,
        endDate,
        metrics: 'views,averageViewPercentage'
      });
      const totRow = totRes.data.rows?.[0];
      if (totRow && Number(totRow[0] || 0) > 0) {
        analyticsHasRows = true;
        if (Number(totRow[1] || 0) > 0) {
          avgViewPct = Number(Number(totRow[1]).toFixed(1));
        }
      }
    }

    if (!analyticsHasRows && totalVideoViews > 0) {
      warnings.push('YouTube Analytics API trễ 48–72h nên Views đúng nước & % Giữ chân sẽ hiện sau khi YouTube xử lý xong.');
    }
  } catch (err) {
    warnings.push(`YouTube Analytics chưa sẵn sàng (thường trễ 48–72h với kênh mới): ${err.message}`);
  }

  const channelUrl = ch.snippet?.customUrl
    ? `https://www.youtube.com/${ch.snippet.customUrl}`
    : `https://www.youtube.com/channel/${ch.id}`;

  const updated = updateMarketChannel(db, code, {
    is_connected: 1,
    channel_id: ch.id,
    channel_title: ch.snippet?.title || `KoiFlow-${code}`,
    channel_handle: ch.snippet?.customUrl || `@KoiFlow-${code}`,
    channel_url: channelUrl,
    subscriber_count: Number(ch.statistics?.subscriberCount || 0),
    view_count: totalVideoViews > 0 ? totalVideoViews : Number(ch.statistics?.viewCount || 0),
    video_count: fetchedAllUploads ? liveVideos.length : Number(ch.statistics?.videoCount || liveVideos.length),
    target_country_views: targetCountryViews,
    avg_view_pct: avgViewPct,
    likes: totalLikes,
    comments_count: totalComments,
    last_sync_at: nowIso
  });

  return { channel: updated, warnings };
}

export async function uploadMarketVideoToYouTube(db, item, onProgress) {
  const code = normalizeMarketCode(item.market_code);
  if (!hasMarketToken(code)) {
    throw new Error(`Chưa kết nối kênh YouTube ${code}. Hãy bấm "🔗 Kết nối kênh" trước.`);
  }
  const videoPath = resolveSafeLocalVideoPath(item.video_local_path);
  if (!videoPath) {
    throw new Error(`Không tìm thấy file video: outputs/${item.video_local_path}`);
  }

  const auth = createMarketOAuthClient(code);
  const youtube = google.youtube({ version: 'v3', auth });
  const fileSize = fs.statSync(videoPath).size;
  const tags = Array.isArray(item.tags) ? item.tags : [];
  const privacy = ['public', 'unlisted', 'private'].includes(item.privacy_status) ? item.privacy_status : 'private';
  const lang = item.default_language || 'en';

  const res = await youtube.videos.insert(
    {
      part: ['snippet', 'status'],
      requestBody: {
        snippet: {
          title: item.title,
          description: item.description || '',
          tags,
          categoryId: '20',
          defaultLanguage: lang,
          defaultAudioLanguage: lang
        },
        status: {
          privacyStatus: privacy,
          selfDeclaredMadeForKids: false
        }
      },
      media: {
        body: fs.createReadStream(videoPath)
      }
    },
    {
      onUploadProgress: (evt) => {
        if (evt && typeof evt.bytesRead === 'number' && onProgress) {
          const pct = Math.min(98, Math.max(1, Math.round((evt.bytesRead / fileSize) * 100)));
          onProgress(pct);
        }
      }
    }
  );

  if (onProgress) onProgress(100);
  return {
    youtubeVideoId: res.data.id,
    actualPrivacyStatus: res.data.status?.privacyStatus || privacy
  };
}
