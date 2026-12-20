import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { DatabaseSync } from 'node:sqlite';
import { EPISODE_SERIES_BLUEPRINT } from './seriesBlueprint.js';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
export const ROOT_DIR = path.resolve(__dirname, '..', '..');
export const DATA_DIR = path.join(ROOT_DIR, 'data');
export const UPLOADS_DIR = path.join(ROOT_DIR, 'uploads');
export const OUTPUTS_DIR = path.join(ROOT_DIR, 'outputs');
export const DB_PATH = path.join(DATA_DIR, 'koi_flow.db');

let dbInstance = null;

export function ensureDirectories() {
  fs.mkdirSync(DATA_DIR, { recursive: true });
  fs.mkdirSync(UPLOADS_DIR, { recursive: true });
}

export function getDb() {
  if (dbInstance) return dbInstance;
  ensureDirectories();
  const db = new DatabaseSync(DB_PATH);
  db.exec('PRAGMA journal_mode = WAL;');
  db.exec('PRAGMA foreign_keys = OFF;');
  initSchema(db);
  dbInstance = db;
  return dbInstance;
}

function initSchema(db) {
  db.exec(`
    CREATE TABLE IF NOT EXISTS settings (
      key TEXT PRIMARY KEY,
      value TEXT
    );

    CREATE TABLE IF NOT EXISTS playlists (
      id TEXT NOT NULL,
      mode TEXT NOT NULL,
      title TEXT NOT NULL,
      description TEXT DEFAULT '',
      item_count INTEGER DEFAULT 0,
      thumbnail_url TEXT DEFAULT '',
      published_at TEXT DEFAULT '',
      is_tracked INTEGER DEFAULT 1,
      PRIMARY KEY (id, mode)
    );

    CREATE TABLE IF NOT EXISTS videos (
      id TEXT NOT NULL,
      mode TEXT NOT NULL,
      playlist_id TEXT DEFAULT '',
      title TEXT NOT NULL,
      description TEXT DEFAULT '',
      tags TEXT DEFAULT '[]',
      published_at TEXT DEFAULT '',
      privacy_status TEXT DEFAULT 'public',
      duration_sec INTEGER DEFAULT 0,
      is_short INTEGER DEFAULT 1,
      thumbnail_url TEXT DEFAULT '',
      views INTEGER DEFAULT 0,
      likes INTEGER DEFAULT 0,
      comments_count INTEGER DEFAULT 0,
      shares INTEGER DEFAULT 0,
      subscribers_gained INTEGER DEFAULT 0,
      us_views INTEGER DEFAULT 0,
      us_watch_time_min REAL DEFAULT 0,
      us_avg_view_duration_sec REAL DEFAULT 0,
      us_avg_view_pct REAL DEFAULT 0,
      global_watch_time_min REAL DEFAULT 0,
      global_avg_view_duration_sec REAL DEFAULT 0,
      global_avg_view_pct REAL DEFAULT 0,
      us_subscribers_gained INTEGER DEFAULT 0,
      hook_note TEXT DEFAULT '',
      updated_at TEXT DEFAULT '',
      PRIMARY KEY (id, mode)
    );

    CREATE TABLE IF NOT EXISTS video_country_metrics (
      mode TEXT NOT NULL,
      video_id TEXT NOT NULL,
      country_code TEXT NOT NULL,
      views INTEGER DEFAULT 0,
      watch_time_min REAL DEFAULT 0,
      avg_view_duration_sec REAL DEFAULT 0,
      avg_view_pct REAL DEFAULT 0,
      likes INTEGER DEFAULT 0,
      shares INTEGER DEFAULT 0,
      subscribers_gained INTEGER DEFAULT 0,
      PRIMARY KEY (mode, video_id, country_code)
    );

    CREATE TABLE IF NOT EXISTS video_traffic_metrics (
      mode TEXT NOT NULL,
      video_id TEXT NOT NULL,
      traffic_source TEXT NOT NULL,
      views INTEGER DEFAULT 0,
      watch_time_min REAL DEFAULT 0,
      PRIMARY KEY (mode, video_id, traffic_source)
    );

    CREATE TABLE IF NOT EXISTS daily_snapshots (
      mode TEXT NOT NULL,
      date TEXT NOT NULL,
      views INTEGER DEFAULT 0,
      us_views INTEGER DEFAULT 0,
      watch_time_min REAL DEFAULT 0,
      us_watch_time_min REAL DEFAULT 0,
      avg_view_pct REAL DEFAULT 0,
      us_avg_view_pct REAL DEFAULT 0,
      subscribers_gained INTEGER DEFAULT 0,
      PRIMARY KEY (mode, date)
    );

    CREATE TABLE IF NOT EXISTS comments (
      id TEXT NOT NULL,
      mode TEXT NOT NULL,
      video_id TEXT NOT NULL,
      author_name TEXT NOT NULL,
      text TEXT NOT NULL,
      like_count INTEGER DEFAULT 0,
      published_at TEXT DEFAULT '',
      sentiment TEXT DEFAULT 'neutral',
      topic_tag TEXT DEFAULT 'other',
      user_note TEXT DEFAULT '',
      is_reviewed INTEGER DEFAULT 0,
      PRIMARY KEY (id, mode)
    );

    CREATE TABLE IF NOT EXISTS upload_queue (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      mode TEXT NOT NULL,
      title TEXT NOT NULL,
      description TEXT DEFAULT '',
      tags TEXT DEFAULT '[]',
      playlist_id TEXT DEFAULT '',
      category_id TEXT DEFAULT '20',
      default_language TEXT DEFAULT 'en',
      privacy_status TEXT DEFAULT 'private',
      publish_at TEXT DEFAULT '',
      is_short INTEGER DEFAULT 1,
      video_filename TEXT DEFAULT '',
      video_original_name TEXT DEFAULT '',
      video_size_bytes INTEGER DEFAULT 0,
      thumbnail_filename TEXT DEFAULT '',
      status TEXT DEFAULT 'draft',
      upload_progress INTEGER DEFAULT 0,
      youtube_video_id TEXT DEFAULT '',
      error_message TEXT DEFAULT '',
      hook_note TEXT DEFAULT '',
      episode_code TEXT DEFAULT '',
      strategy_tag TEXT DEFAULT '',
      schedule_hint TEXT DEFAULT '',
      recording_guide TEXT DEFAULT '',
      ai_edit_prompt TEXT DEFAULT '',
      created_at TEXT DEFAULT '',
      updated_at TEXT DEFAULT ''
    );

    CREATE TABLE IF NOT EXISTS instagram_reels (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      mode TEXT NOT NULL,
      code TEXT DEFAULT '',
      title TEXT NOT NULL,
      caption TEXT DEFAULT '',
      hashtags TEXT DEFAULT '',
      video_filename TEXT DEFAULT '',
      video_original_name TEXT DEFAULT '',
      video_local_path TEXT DEFAULT '',
      video_size_bytes INTEGER DEFAULT 0,
      status TEXT DEFAULT 'draft',
      upload_progress INTEGER DEFAULT 0,
      ig_media_id TEXT DEFAULT '',
      ig_container_id TEXT DEFAULT '',
      ig_permalink TEXT DEFAULT '',
      published_at TEXT DEFAULT '',
      views INTEGER DEFAULT 0,
      reach INTEGER DEFAULT 0,
      us_pct REAL DEFAULT 0,
      us_views INTEGER DEFAULT 0,
      likes INTEGER DEFAULT 0,
      comments_count INTEGER DEFAULT 0,
      shares INTEGER DEFAULT 0,
      saves INTEGER DEFAULT 0,
      avg_watch_sec REAL DEFAULT 0,
      hook_note TEXT DEFAULT '',
      error_message TEXT DEFAULT '',
      created_at TEXT DEFAULT '',
      updated_at TEXT DEFAULT ''
    );
    CREATE INDEX IF NOT EXISTS idx_ig_reels_mode ON instagram_reels(mode, id DESC);

    CREATE TABLE IF NOT EXISTS market_channels (
      market_code TEXT PRIMARY KEY,
      label TEXT NOT NULL,
      flag TEXT DEFAULT '',
      language_code TEXT DEFAULT 'en',
      country_codes TEXT DEFAULT '[]',
      suggested_handle TEXT DEFAULT '',
      golden_hours_vn TEXT DEFAULT '',
      is_connected INTEGER DEFAULT 0,
      channel_id TEXT DEFAULT '',
      channel_title TEXT DEFAULT '',
      channel_handle TEXT DEFAULT '',
      channel_url TEXT DEFAULT '',
      subscriber_count INTEGER DEFAULT 0,
      view_count INTEGER DEFAULT 0,
      video_count INTEGER DEFAULT 0,
      target_country_views INTEGER DEFAULT 0,
      avg_view_pct REAL DEFAULT 0,
      likes INTEGER DEFAULT 0,
      comments_count INTEGER DEFAULT 0,
      last_sync_at TEXT DEFAULT '',
      updated_at TEXT DEFAULT ''
    );

    CREATE TABLE IF NOT EXISTS market_videos (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      market_code TEXT NOT NULL,
      code TEXT DEFAULT '',
      title TEXT NOT NULL,
      description TEXT DEFAULT '',
      tags TEXT DEFAULT '[]',
      default_language TEXT DEFAULT 'en',
      video_local_path TEXT DEFAULT '',
      video_original_name TEXT DEFAULT '',
      video_size_bytes INTEGER DEFAULT 0,
      privacy_status TEXT DEFAULT 'private',
      schedule_hint TEXT DEFAULT '',
      status TEXT DEFAULT 'draft',
      upload_progress INTEGER DEFAULT 0,
      youtube_video_id TEXT DEFAULT '',
      views INTEGER DEFAULT 0,
      target_country_views INTEGER DEFAULT 0,
      likes INTEGER DEFAULT 0,
      comments_count INTEGER DEFAULT 0,
      error_message TEXT DEFAULT '',
      created_at TEXT DEFAULT '',
      updated_at TEXT DEFAULT ''
    );
    CREATE INDEX IF NOT EXISTS idx_market_videos_code ON market_videos(market_code, id ASC);
  `);

  const existingCols = new Set(
    db.prepare('PRAGMA table_info(upload_queue)').all().map((c) => c.name)
  );
  const migrations = [
    ['episode_code', "TEXT DEFAULT ''"],
    ['strategy_tag', "TEXT DEFAULT ''"],
    ['schedule_hint', "TEXT DEFAULT ''"],
    ['recording_guide', "TEXT DEFAULT ''"],
    ['ai_edit_prompt', "TEXT DEFAULT ''"]
  ];
  for (const [col, def] of migrations) {
    if (!existingCols.has(col)) {
      db.exec(`ALTER TABLE upload_queue ADD COLUMN ${col} ${def};`);
    }
  }
}

export function getSetting(db, key, defaultValue = null) {
  const row = db.prepare('SELECT value FROM settings WHERE key = ?').get(key);
  if (!row) return defaultValue;
  try {
    return JSON.parse(row.value);
  } catch {
    return row.value;
  }
}

export function setSetting(db, key, value) {
  const serialized = typeof value === 'string' ? value : JSON.stringify(value);
  db.prepare(`
    INSERT INTO settings (key, value) VALUES (?, ?)
    ON CONFLICT(key) DO UPDATE SET value = excluded.value
  `).run(key, serialized);
}

export function getMode(db) {
  const mode = getSetting(db, 'app_mode', 'demo');
  return mode === 'live' ? 'live' : 'demo';
}

export function setMode(db, mode) {
  const normalized = mode === 'live' ? 'live' : 'demo';
  setSetting(db, 'app_mode', normalized);
  return normalized;
}

export function getOverviewData(db, mode, { playlistId = '', days = 28 } = {}) {
  const hasPlaylist = Boolean(playlistId && playlistId !== 'all');
  const videoFilterSql = hasPlaylist ? ' AND playlist_id = ?' : '';
  const videoParams = hasPlaylist ? [mode, playlistId] : [mode];

  const videos = db.prepare(`
    SELECT * FROM videos
    WHERE mode = ? ${videoFilterSql}
    ORDER BY published_at DESC
  `).all(...videoParams);

  const videoIds = videos.map((v) => v.id);

  let totals = {
    video_count: videos.length,
    short_count: videos.filter((v) => v.is_short === 1).length,
    views: 0,
    us_views: 0,
    likes: 0,
    comments_count: 0,
    shares: 0,
    subscribers_gained: 0,
    us_subscribers_gained: 0,
    global_watch_time_min: 0,
    us_watch_time_min: 0,
    global_avg_view_pct: 0,
    us_avg_view_pct: 0,
    global_avg_view_duration_sec: 0,
    us_avg_view_duration_sec: 0
  };

  if (videos.length > 0) {
    let weightedGlobalPct = 0;
    let weightedUsPct = 0;
    let weightedGlobalDur = 0;
    let weightedUsDur = 0;
    for (const v of videos) {
      totals.views += Number(v.views || 0);
      totals.us_views += Number(v.us_views || 0);
      totals.likes += Number(v.likes || 0);
      totals.comments_count += Number(v.comments_count || 0);
      totals.shares += Number(v.shares || 0);
      totals.subscribers_gained += Number(v.subscribers_gained || 0);
      totals.us_subscribers_gained += Number(v.us_subscribers_gained || 0);
      totals.global_watch_time_min += Number(v.global_watch_time_min || 0);
      totals.us_watch_time_min += Number(v.us_watch_time_min || 0);
      weightedGlobalPct += Number(v.global_avg_view_pct || 0) * Number(v.views || 0);
      weightedUsPct += Number(v.us_avg_view_pct || 0) * Number(v.us_views || 0);
      weightedGlobalDur += Number(v.global_avg_view_duration_sec || 0) * Number(v.views || 0);
      weightedUsDur += Number(v.us_avg_view_duration_sec || 0) * Number(v.us_views || 0);
    }
    totals.global_avg_view_pct = totals.views > 0 ? Number((weightedGlobalPct / totals.views).toFixed(1)) : 0;
    totals.us_avg_view_pct = totals.us_views > 0 ? Number((weightedUsPct / totals.us_views).toFixed(1)) : 0;
    totals.global_avg_view_duration_sec = totals.views > 0 ? Number((weightedGlobalDur / totals.views).toFixed(1)) : 0;
    totals.us_avg_view_duration_sec = totals.us_views > 0 ? Number((weightedUsDur / totals.us_views).toFixed(1)) : 0;
  }

  totals.us_share_pct = totals.views > 0 ? Number(((totals.us_views / totals.views) * 100).toFixed(1)) : 0;
  totals.engagement_rate_pct = totals.views > 0
    ? Number((((totals.likes + totals.comments_count + totals.shares) / totals.views) * 100).toFixed(2))
    : 0;

  let countries = [];
  let traffic = [];
  let commentStats = { total: 0, positive: 0, negative: 0, suggestion: 0, question: 0, neutral: 0 };

  if (videoIds.length > 0) {
    const placeholders = videoIds.map(() => '?').join(',');
    countries = db.prepare(`
      SELECT country_code,
             SUM(views) AS views,
             SUM(watch_time_min) AS watch_time_min,
             SUM(likes) AS likes,
             SUM(shares) AS shares,
             SUM(subscribers_gained) AS subscribers_gained,
             CASE WHEN SUM(views) > 0 THEN ROUND(SUM(avg_view_pct * views) / SUM(views), 1) ELSE 0 END AS avg_view_pct,
             CASE WHEN SUM(views) > 0 THEN ROUND(SUM(avg_view_duration_sec * views) / SUM(views), 1) ELSE 0 END AS avg_view_duration_sec
      FROM video_country_metrics
      WHERE mode = ? AND video_id IN (${placeholders})
      GROUP BY country_code
      ORDER BY views DESC
      LIMIT 12
    `).all(mode, ...videoIds);

    traffic = db.prepare(`
      SELECT traffic_source,
             SUM(views) AS views,
             SUM(watch_time_min) AS watch_time_min
      FROM video_traffic_metrics
      WHERE mode = ? AND video_id IN (${placeholders})
      GROUP BY traffic_source
      ORDER BY views DESC
    `).all(mode, ...videoIds);

    const cRows = db.prepare(`
      SELECT sentiment, COUNT(*) AS cnt
      FROM comments
      WHERE mode = ? AND video_id IN (${placeholders})
      GROUP BY sentiment
    `).all(mode, ...videoIds);

    for (const r of cRows) {
      commentStats[r.sentiment] = (commentStats[r.sentiment] || 0) + Number(r.cnt || 0);
      commentStats.total += Number(r.cnt || 0);
    }
  }

  const limitDays = Math.max(7, Math.min(90, Number(days) || 28));
  const daily = db.prepare(`
    SELECT * FROM (
      SELECT * FROM daily_snapshots
      WHERE mode = ?
      ORDER BY date DESC
      LIMIT ?
    ) sub ORDER BY date ASC
  `).all(mode, limitDays);

  const topVideos = [...videos]
    .sort((a, b) => Number(b.us_views || 0) - Number(a.us_views || 0))
    .slice(0, 6);

  return {
    totals,
    countries,
    traffic,
    daily,
    topVideos,
    commentStats
  };
}

export function listPlaylists(db, mode) {
  return db.prepare(`
    SELECT p.*,
           (SELECT COUNT(*) FROM videos v WHERE v.mode = p.mode AND v.playlist_id = p.id) AS synced_videos,
           (SELECT COALESCE(SUM(v.us_views), 0) FROM videos v WHERE v.mode = p.mode AND v.playlist_id = p.id) AS us_views,
           (SELECT COALESCE(SUM(v.views), 0) FROM videos v WHERE v.mode = p.mode AND v.playlist_id = p.id) AS total_views,
           (SELECT COUNT(*) FROM upload_queue u WHERE u.mode = p.mode AND u.playlist_id = p.id) AS queue_total,
           (SELECT COUNT(*) FROM upload_queue u WHERE u.mode = p.mode AND u.playlist_id = p.id AND u.status != 'uploaded' AND (u.video_filename != '' OR u.video_original_name != '')) AS queue_ready,
           (SELECT COUNT(*) FROM upload_queue u WHERE u.mode = p.mode AND u.playlist_id = p.id AND u.status = 'uploaded') AS queue_uploaded
    FROM playlists p
    WHERE p.mode = ?
    ORDER BY p.is_tracked DESC, p.published_at DESC
  `).all(mode);
}

export function listVideos(db, mode, { playlistId = '', search = '', sort = 'us_views' } = {}) {
  let sql = `
    SELECT v.*, p.title AS playlist_title
    FROM videos v
    LEFT JOIN playlists p ON p.id = v.playlist_id AND p.mode = v.mode
    WHERE v.mode = ?
  `;
  const params = [mode];
  if (playlistId && playlistId !== 'all') {
    sql += ' AND v.playlist_id = ?';
    params.push(playlistId);
  }
  if (search && search.trim()) {
    sql += ' AND (LOWER(v.title) LIKE ? OR LOWER(v.hook_note) LIKE ?)';
    const term = `%${search.trim().toLowerCase()}%`;
    params.push(term, term);
  }

  const sortMap = {
    us_views: 'v.us_views DESC',
    views: 'v.views DESC',
    us_avg_view_pct: 'v.us_avg_view_pct DESC',
    likes: 'v.likes DESC',
    published_at: 'v.published_at DESC'
  };
  sql += ` ORDER BY ${sortMap[sort] || 'v.us_views DESC'}`;

  return db.prepare(sql).all(...params).map((row) => ({
    ...row,
    tags: safeParseJson(row.tags, [])
  }));
}

export function getVideoDetail(db, mode, videoId) {
  const video = db.prepare(`
    SELECT v.*, p.title AS playlist_title
    FROM videos v
    LEFT JOIN playlists p ON p.id = v.playlist_id AND p.mode = v.mode
    WHERE v.mode = ? AND v.id = ?
  `).get(mode, videoId);
  if (!video) return null;

  const countries = db.prepare(`
    SELECT * FROM video_country_metrics
    WHERE mode = ? AND video_id = ?
    ORDER BY views DESC
  `).all(mode, videoId);

  const traffic = db.prepare(`
    SELECT * FROM video_traffic_metrics
    WHERE mode = ? AND video_id = ?
    ORDER BY views DESC
  `).all(mode, videoId);

  const comments = db.prepare(`
    SELECT * FROM comments
    WHERE mode = ? AND video_id = ?
    ORDER BY like_count DESC, published_at DESC
  `).all(mode, videoId);

  return {
    ...video,
    tags: safeParseJson(video.tags, []),
    countries,
    traffic,
    comments
  };
}

export function updateVideoHookNote(db, mode, videoId, hookNote) {
  const info = db.prepare(`
    UPDATE videos SET hook_note = ?, updated_at = ?
    WHERE mode = ? AND id = ?
  `).run(String(hookNote || ''), new Date().toISOString(), mode, videoId);
  return info.changes > 0;
}

export function listComments(db, mode, { videoId = '', sentiment = '', topic = '', search = '', onlyUnreviewed = false } = {}) {
  let sql = `
    SELECT c.*, v.title AS video_title, v.playlist_id
    FROM comments c
    LEFT JOIN videos v ON v.id = c.video_id AND v.mode = c.mode
    WHERE c.mode = ?
  `;
  const params = [mode];

  if (videoId && videoId !== 'all') {
    sql += ' AND c.video_id = ?';
    params.push(videoId);
  }
  if (sentiment && sentiment !== 'all') {
    sql += ' AND c.sentiment = ?';
    params.push(sentiment);
  }
  if (topic && topic !== 'all') {
    sql += ' AND c.topic_tag = ?';
    params.push(topic);
  }
  if (onlyUnreviewed) {
    sql += ' AND c.is_reviewed = 0';
  }
  if (search && search.trim()) {
    sql += ' AND (LOWER(c.text) LIKE ? OR LOWER(c.author_name) LIKE ? OR LOWER(c.user_note) LIKE ?)';
    const term = `%${search.trim().toLowerCase()}%`;
    params.push(term, term, term);
  }

  sql += ' ORDER BY c.published_at DESC, c.like_count DESC';
  return db.prepare(sql).all(...params);
}

export function updateCommentMeta(db, mode, commentId, fields) {
  const existing = db.prepare('SELECT * FROM comments WHERE mode = ? AND id = ?').get(mode, commentId);
  if (!existing) return null;
  const sentiment = fields.sentiment ?? existing.sentiment;
  const topic_tag = fields.topic_tag ?? existing.topic_tag;
  const user_note = fields.user_note ?? existing.user_note;
  const is_reviewed = fields.is_reviewed !== undefined ? (fields.is_reviewed ? 1 : 0) : existing.is_reviewed;

  db.prepare(`
    UPDATE comments
    SET sentiment = ?, topic_tag = ?, user_note = ?, is_reviewed = ?
    WHERE mode = ? AND id = ?
  `).run(sentiment, topic_tag, user_note, is_reviewed, mode, commentId);

  return db.prepare('SELECT * FROM comments WHERE mode = ? AND id = ?').get(mode, commentId);
}

export function listUploadQueue(db, mode) {
  return db.prepare(`
    SELECT u.*, p.title AS playlist_title
    FROM upload_queue u
    LEFT JOIN playlists p ON p.id = u.playlist_id AND p.mode = u.mode
    WHERE u.mode = ?
    ORDER BY
      CASE
        WHEN u.status = 'uploading' THEN 0
        WHEN u.status = 'draft' THEN 1
        WHEN u.status = 'failed' THEN 2
        ELSE 3
      END ASC,
      CASE WHEN u.episode_code != '' THEN 0 ELSE 1 END ASC,
      u.episode_code ASC,
      u.id DESC
  `).all(mode).map((row) => ({
    ...row,
    tags: safeParseJson(row.tags, [])
  }));
}

export function getUploadQueueItem(db, mode, id) {
  const row = db.prepare(`
    SELECT u.*, p.title AS playlist_title
    FROM upload_queue u
    LEFT JOIN playlists p ON p.id = u.playlist_id AND p.mode = u.mode
    WHERE u.mode = ? AND u.id = ?
  `).get(mode, Number(id));
  if (!row) return null;
  return {
    ...row,
    tags: safeParseJson(row.tags, [])
  };
}

export function createUploadQueueItem(db, mode, item) {
  const now = new Date().toISOString();
  const tagsJson = JSON.stringify(Array.isArray(item.tags) ? item.tags : parseTagsString(item.tags));
  const result = db.prepare(`
    INSERT INTO upload_queue (
      mode, title, description, tags, playlist_id, category_id, default_language,
      privacy_status, publish_at, is_short, video_filename, video_original_name,
      video_size_bytes, thumbnail_filename, status, upload_progress,
      youtube_video_id, error_message, hook_note,
      episode_code, strategy_tag, schedule_hint, recording_guide, ai_edit_prompt,
      created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `).run(
    mode,
    String(item.title || '').trim(),
    String(item.description || ''),
    tagsJson,
    String(item.playlist_id || ''),
    String(item.category_id || '20'),
    String(item.default_language || 'en'),
    String(item.privacy_status || 'private'),
    String(item.publish_at || ''),
    item.is_short === false || item.is_short === 0 || item.is_short === '0' ? 0 : 1,
    String(item.video_filename || ''),
    String(item.video_original_name || ''),
    Number(item.video_size_bytes || 0),
    String(item.thumbnail_filename || ''),
    String(item.status || 'draft'),
    Number(item.upload_progress || 0),
    String(item.youtube_video_id || ''),
    String(item.error_message || ''),
    String(item.hook_note || ''),
    String(item.episode_code || ''),
    String(item.strategy_tag || ''),
    String(item.schedule_hint || ''),
    String(item.recording_guide || ''),
    String(item.ai_edit_prompt || ''),
    now,
    now
  );
  return getUploadQueueItem(db, mode, result.lastInsertRowid);
}

export function updateUploadQueueItem(db, mode, id, fields) {
  const existing = getUploadQueueItem(db, mode, id);
  if (!existing) return null;

  const tagsJson = fields.tags !== undefined
    ? JSON.stringify(Array.isArray(fields.tags) ? fields.tags : parseTagsString(fields.tags))
    : JSON.stringify(existing.tags);

  db.prepare(`
    UPDATE upload_queue SET
      title = ?,
      description = ?,
      tags = ?,
      playlist_id = ?,
      category_id = ?,
      default_language = ?,
      privacy_status = ?,
      publish_at = ?,
      is_short = ?,
      status = ?,
      upload_progress = ?,
      youtube_video_id = ?,
      error_message = ?,
      hook_note = ?,
      episode_code = ?,
      strategy_tag = ?,
      schedule_hint = ?,
      recording_guide = ?,
      ai_edit_prompt = ?,
      updated_at = ?
    WHERE mode = ? AND id = ?
  `).run(
    fields.title !== undefined ? String(fields.title) : existing.title,
    fields.description !== undefined ? String(fields.description) : existing.description,
    tagsJson,
    fields.playlist_id !== undefined ? String(fields.playlist_id) : existing.playlist_id,
    fields.category_id !== undefined ? String(fields.category_id) : existing.category_id,
    fields.default_language !== undefined ? String(fields.default_language) : existing.default_language,
    fields.privacy_status !== undefined ? String(fields.privacy_status) : existing.privacy_status,
    fields.publish_at !== undefined ? String(fields.publish_at) : existing.publish_at,
    fields.is_short !== undefined ? (fields.is_short ? 1 : 0) : existing.is_short,
    fields.status !== undefined ? String(fields.status) : existing.status,
    fields.upload_progress !== undefined ? Number(fields.upload_progress) : existing.upload_progress,
    fields.youtube_video_id !== undefined ? String(fields.youtube_video_id) : existing.youtube_video_id,
    fields.error_message !== undefined ? String(fields.error_message) : existing.error_message,
    fields.hook_note !== undefined ? String(fields.hook_note) : existing.hook_note,
    fields.episode_code !== undefined ? String(fields.episode_code) : (existing.episode_code || ''),
    fields.strategy_tag !== undefined ? String(fields.strategy_tag) : (existing.strategy_tag || ''),
    fields.schedule_hint !== undefined ? String(fields.schedule_hint) : (existing.schedule_hint || ''),
    fields.recording_guide !== undefined ? String(fields.recording_guide) : (existing.recording_guide || ''),
    fields.ai_edit_prompt !== undefined ? String(fields.ai_edit_prompt) : (existing.ai_edit_prompt || ''),
    new Date().toISOString(),
    mode,
    Number(id)
  );
  return getUploadQueueItem(db, mode, id);
}

export function attachFilesToUploadItem(db, mode, id, { videoFile = null, thumbFile = null } = {}) {
  const existing = getUploadQueueItem(db, mode, id);
  if (!existing) return null;

  let video_filename = existing.video_filename || '';
  let video_original_name = existing.video_original_name || '';
  let video_size_bytes = Number(existing.video_size_bytes || 0);
  let thumbnail_filename = existing.thumbnail_filename || '';

  if (videoFile) {
    if (video_filename && video_filename !== videoFile.filename) {
      const oldPath = path.join(UPLOADS_DIR, video_filename);
      if (fs.existsSync(oldPath)) {
        try { fs.unlinkSync(oldPath); } catch { /* ignore */ }
      }
    }
    video_filename = videoFile.filename;
    video_original_name = videoFile.originalname || videoFile.filename;
    video_size_bytes = Number(videoFile.size || 0);
  }

  if (thumbFile) {
    if (thumbnail_filename && thumbnail_filename !== thumbFile.filename) {
      const oldThumb = path.join(UPLOADS_DIR, thumbnail_filename);
      if (fs.existsSync(oldThumb)) {
        try { fs.unlinkSync(oldThumb); } catch { /* ignore */ }
      }
    }
    thumbnail_filename = thumbFile.filename;
  }

  const nextStatus = existing.status === 'failed' ? 'draft' : existing.status;

  db.prepare(`
    UPDATE upload_queue SET
      video_filename = ?,
      video_original_name = ?,
      video_size_bytes = ?,
      thumbnail_filename = ?,
      status = ?,
      error_message = '',
      updated_at = ?
    WHERE mode = ? AND id = ?
  `).run(
    video_filename,
    video_original_name,
    video_size_bytes,
    thumbnail_filename,
    nextStatus,
    new Date().toISOString(),
    mode,
    Number(id)
  );

  return getUploadQueueItem(db, mode, id);
}

export function seedSeriesBlueprints(db, mode, { refreshDrafts = false } = {}) {
  const existingRows = db.prepare("SELECT id, episode_code, playlist_id, status FROM upload_queue WHERE mode = ? AND episode_code != ''").all(mode);
  const existingByCode = new Map(existingRows.map((r) => [r.episode_code, r]));
  const playlists = db.prepare('SELECT id, title FROM playlists WHERE mode = ?').all(mode);
  const findPlaylistId = (name) => {
    const exact = playlists.find((p) => p.title.toLowerCase() === name.toLowerCase());
    if (exact) return exact.id;
    const partial = playlists.find((p) =>
      p.title.toLowerCase().includes('can you solve') && name.toLowerCase().includes('can you solve')
      || p.title.toLowerCase().includes('satisfying') && name.toLowerCase().includes('satisfying')
      || p.title.toLowerCase().includes('devlog') && name.toLowerCase().includes('devlog')
    );
    return partial ? partial.id : (playlists[0]?.id || '');
  };

  let addedCount = 0;
  for (const ep of EPISODE_SERIES_BLUEPRINT) {
    const targetPlaylistId = findPlaylistId(ep.playlist_name);
    const prev = existingByCode.get(ep.episode_code);
    if (prev) {
      if (refreshDrafts && prev.status === 'draft') {
        updateUploadQueueItem(db, mode, prev.id, {
          title: ep.title,
          description: ep.description,
          tags: ep.tags,
          playlist_id: prev.playlist_id || targetPlaylistId,
          hook_note: ep.hook_note,
          strategy_tag: ep.strategy_tag,
          schedule_hint: ep.schedule_hint,
          recording_guide: ep.recording_guide,
          ai_edit_prompt: ep.ai_edit_prompt
        });
      } else if (!prev.playlist_id && targetPlaylistId) {
        db.prepare('UPDATE upload_queue SET playlist_id = ? WHERE mode = ? AND id = ?').run(targetPlaylistId, mode, prev.id);
      }
      continue;
    }
    createUploadQueueItem(db, mode, {
      title: ep.title,
      description: ep.description,
      tags: ep.tags,
      playlist_id: targetPlaylistId,
      category_id: '20',
      default_language: 'en',
      privacy_status: 'private',
      publish_at: '',
      is_short: 1,
      video_filename: '',
      video_original_name: '',
      video_size_bytes: 0,
      thumbnail_filename: '',
      status: 'draft',
      upload_progress: 0,
      youtube_video_id: '',
      error_message: '',
      hook_note: ep.hook_note,
      episode_code: ep.episode_code,
      strategy_tag: ep.strategy_tag,
      schedule_hint: ep.schedule_hint,
      recording_guide: ep.recording_guide,
      ai_edit_prompt: ep.ai_edit_prompt
    });
    addedCount += 1;
  }

  return addedCount;
}

export function deletePlaylistFromDb(db, mode, playlistId) {
  const id = String(playlistId || '').trim();
  if (!id) return false;
  db.prepare("UPDATE videos SET playlist_id = '' WHERE mode = ? AND playlist_id = ?").run(mode, id);
  db.prepare("UPDATE upload_queue SET playlist_id = '' WHERE mode = ? AND playlist_id = ?").run(mode, id);
  const info = db.prepare('DELETE FROM playlists WHERE mode = ? AND id = ?').run(mode, id);
  return info.changes > 0;
}

export function deleteVideoFromDb(db, mode, videoId) {
  const id = String(videoId || '').trim();
  if (!id) return false;
  db.prepare('DELETE FROM video_country_metrics WHERE mode = ? AND video_id = ?').run(mode, id);
  db.prepare('DELETE FROM video_traffic_metrics WHERE mode = ? AND video_id = ?').run(mode, id);
  db.prepare('DELETE FROM comments WHERE mode = ? AND video_id = ?').run(mode, id);
  db.prepare("UPDATE upload_queue SET status = 'draft', youtube_video_id = '', upload_progress = 0 WHERE mode = ? AND youtube_video_id = ?").run(mode, id);
  const info = db.prepare('DELETE FROM videos WHERE mode = ? AND id = ?').run(mode, id);
  return info.changes > 0;
}

export function deleteUploadQueueItem(db, mode, id) {
  const existing = getUploadQueueItem(db, mode, id);
  if (!existing) return false;
  if (existing.video_filename) {
    const vp = path.join(UPLOADS_DIR, existing.video_filename);
    if (fs.existsSync(vp)) {
      try { fs.unlinkSync(vp); } catch { /* ignore */ }
    }
  }
  if (existing.thumbnail_filename) {
    const tp = path.join(UPLOADS_DIR, existing.thumbnail_filename);
    if (fs.existsSync(tp)) {
      try { fs.unlinkSync(tp); } catch { /* ignore */ }
    }
  }
  const info = db.prepare('DELETE FROM upload_queue WHERE mode = ? AND id = ?').run(mode, Number(id));
  return info.changes > 0;
}

export function resolveSafeLocalVideoPath(relPath) {
  const raw = String(relPath || '').trim();
  if (!raw) return null;
  const resolved = path.resolve(OUTPUTS_DIR, raw);
  const baseWithSep = OUTPUTS_DIR.endsWith(path.sep) ? OUTPUTS_DIR : `${OUTPUTS_DIR}${path.sep}`;
  if (!resolved.startsWith(baseWithSep)) return null;
  try {
    const stat = fs.statSync(resolved);
    if (!stat.isFile()) return null;
    return resolved;
  } catch {
    return null;
  }
}

export function listLocalOutputVideos() {
  if (!fs.existsSync(OUTPUTS_DIR)) return [];
  const results = [];
  const walk = (dir, depth) => {
    let entries = [];
    try {
      entries = fs.readdirSync(dir, { withFileTypes: true });
    } catch {
      return;
    }
    for (const entry of entries) {
      const fullPath = path.join(dir, entry.name);
      if (entry.isDirectory() && depth < 3) {
        walk(fullPath, depth + 1);
      } else if (entry.isFile() && /\.(mp4|mov)$/i.test(entry.name)) {
        try {
          const stat = fs.statSync(fullPath);
          const relPath = path.relative(OUTPUTS_DIR, fullPath).replace(/\\/g, '/');
          results.push({
            relPath,
            name: entry.name,
            sizeBytes: stat.size,
            mtimeMs: stat.mtimeMs,
            depth
          });
        } catch {
          // ignore unreadable files
        }
      }
    }
  };
  walk(OUTPUTS_DIR, 0);
  results.sort((a, b) => (a.depth - b.depth) || (b.mtimeMs - a.mtimeMs));
  return results.map(({ relPath, name, sizeBytes, mtimeMs }) => ({ relPath, name, sizeBytes, mtimeMs }));
}

export function listInstagramReels(db, mode) {
  return db.prepare(`
    SELECT * FROM instagram_reels
    WHERE mode = ?
    ORDER BY CASE status
      WHEN 'uploading' THEN 0
      WHEN 'draft' THEN 1
      WHEN 'failed' THEN 2
      ELSE 3
    END, id DESC
  `).all(mode);
}

export function getInstagramReel(db, mode, id) {
  return db.prepare('SELECT * FROM instagram_reels WHERE mode = ? AND id = ?').get(mode, Number(id)) || null;
}

export function createInstagramReel(db, mode, payload) {
  const now = new Date().toISOString();
  const views = Math.max(0, Math.round(Number(payload.views || 0)));
  const usPct = Math.max(0, Math.min(100, Number(payload.us_pct || 0)));
  const usViews = Math.round((views * usPct) / 100);

  let videoFilename = '';
  let videoOriginalName = '';
  let videoLocalPath = '';
  let videoSizeBytes = 0;

  if (payload.videoFile) {
    videoFilename = payload.videoFile.filename || '';
    videoOriginalName = payload.videoFile.originalname || payload.videoFile.filename || '';
    videoSizeBytes = Number(payload.videoFile.size || 0);
  } else if (payload.video_local_path) {
    const safePath = resolveSafeLocalVideoPath(payload.video_local_path);
    if (safePath) {
      videoLocalPath = String(payload.video_local_path).replace(/\\/g, '/');
      videoOriginalName = path.basename(safePath);
      videoSizeBytes = fs.statSync(safePath).size;
    }
  }

  const info = db.prepare(`
    INSERT INTO instagram_reels (
      mode, code, title, caption, hashtags,
      video_filename, video_original_name, video_local_path, video_size_bytes,
      status, upload_progress, ig_media_id, ig_container_id, ig_permalink, published_at,
      views, reach, us_pct, us_views, likes, comments_count, shares, saves, avg_watch_sec,
      hook_note, error_message, created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `).run(
    mode,
    String(payload.code || ''),
    String(payload.title || 'Untitled Reel'),
    String(payload.caption || ''),
    String(payload.hashtags || ''),
    videoFilename,
    videoOriginalName,
    videoLocalPath,
    videoSizeBytes,
    String(payload.status || 'draft'),
    Number(payload.upload_progress || 0),
    String(payload.ig_media_id || ''),
    String(payload.ig_container_id || ''),
    String(payload.ig_permalink || ''),
    String(payload.published_at || ''),
    views,
    Math.max(0, Math.round(Number(payload.reach || 0))),
    usPct,
    usViews,
    Math.max(0, Math.round(Number(payload.likes || 0))),
    Math.max(0, Math.round(Number(payload.comments_count || 0))),
    Math.max(0, Math.round(Number(payload.shares || 0))),
    Math.max(0, Math.round(Number(payload.saves || 0))),
    Math.max(0, Number(payload.avg_watch_sec || 0)),
    String(payload.hook_note || ''),
    String(payload.error_message || ''),
    now,
    now
  );
  return getInstagramReel(db, mode, info.lastInsertRowid);
}

export function updateInstagramReel(db, mode, id, fields) {
  const existing = getInstagramReel(db, mode, id);
  if (!existing) return null;

  const sets = ['updated_at = ?'];
  const params = [new Date().toISOString()];
  const allow = [
    'code', 'title', 'caption', 'hashtags',
    'video_local_path', 'video_original_name', 'video_size_bytes',
    'status', 'upload_progress', 'ig_media_id', 'ig_container_id',
    'ig_permalink', 'published_at', 'views', 'reach', 'us_pct',
    'us_views', 'likes', 'comments_count', 'shares', 'saves',
    'avg_watch_sec', 'hook_note', 'error_message'
  ];

  const merged = { ...existing, ...fields };
  const viewsChanged = Object.prototype.hasOwnProperty.call(fields, 'views');
  const usPctChanged = Object.prototype.hasOwnProperty.call(fields, 'us_pct');
  const usViewsExplicit = Object.prototype.hasOwnProperty.call(fields, 'us_views');
  const nextFields = { ...fields };

  if ((viewsChanged || usPctChanged) && !usViewsExplicit) {
    const nextViews = Math.max(0, Math.round(Number(merged.views || 0)));
    const nextUsPct = Math.max(0, Math.min(100, Number(merged.us_pct || 0)));
    nextFields.views = nextViews;
    nextFields.us_pct = nextUsPct;
    nextFields.us_views = Math.round((nextViews * nextUsPct) / 100);
  }

  for (const key of allow) {
    if (nextFields[key] !== undefined) {
      sets.push(`${key} = ?`);
      params.push(nextFields[key]);
    }
  }
  params.push(mode, Number(id));
  db.prepare(`UPDATE instagram_reels SET ${sets.join(', ')} WHERE mode = ? AND id = ?`).run(...params);
  return getInstagramReel(db, mode, id);
}

export function attachVideoToInstagramReel(db, mode, id, { videoFile = null, localRelPath = '' } = {}) {
  const existing = getInstagramReel(db, mode, id);
  if (!existing) return null;
  const now = new Date().toISOString();

  if (videoFile) {
    db.prepare(`
      UPDATE instagram_reels
      SET video_filename = ?, video_original_name = ?, video_local_path = '', video_size_bytes = ?, updated_at = ?
      WHERE mode = ? AND id = ?
    `).run(
      videoFile.filename || '',
      videoFile.originalname || videoFile.filename || '',
      Number(videoFile.size || 0),
      now,
      mode,
      Number(id)
    );
  } else if (localRelPath) {
    const safePath = resolveSafeLocalVideoPath(localRelPath);
    if (!safePath) {
      throw new Error('Không tìm thấy file video trong thư mục outputs/.');
    }
    const normalized = String(localRelPath).replace(/\\/g, '/');
    const sizeBytes = fs.statSync(safePath).size;
    db.prepare(`
      UPDATE instagram_reels
      SET video_filename = '', video_original_name = ?, video_local_path = ?, video_size_bytes = ?, updated_at = ?
      WHERE mode = ? AND id = ?
    `).run(
      path.basename(safePath),
      normalized,
      sizeBytes,
      now,
      mode,
      Number(id)
    );
  }
  return getInstagramReel(db, mode, id);
}

export function deleteInstagramReel(db, mode, id) {
  const existing = getInstagramReel(db, mode, id);
  if (!existing) return false;
  if (existing.video_filename) {
    const vp = path.join(UPLOADS_DIR, existing.video_filename);
    if (fs.existsSync(vp)) {
      try { fs.unlinkSync(vp); } catch { /* ignore */ }
    }
  }
  const info = db.prepare('DELETE FROM instagram_reels WHERE mode = ? AND id = ?').run(mode, Number(id));
  return info.changes > 0;
}

export function getInstagramSummary(db, mode) {
  const rows = listInstagramReels(db, mode);
  const summary = {
    total_count: rows.length,
    published_count: rows.filter((r) => r.status === 'published').length,
    draft_count: rows.filter((r) => r.status !== 'published').length,
    views: 0,
    reach: 0,
    us_views: 0,
    likes: 0,
    comments_count: 0,
    shares: 0,
    saves: 0,
    us_share_pct: 0,
    engagement_rate_pct: 0,
    avg_watch_sec: 0
  };

  let watchWeighted = 0;
  let watchCount = 0;
  for (const r of rows) {
    const v = Number(r.views || 0);
    summary.views += v;
    summary.reach += Number(r.reach || 0);
    summary.us_views += Number(r.us_views || 0);
    summary.likes += Number(r.likes || 0);
    summary.comments_count += Number(r.comments_count || 0);
    summary.shares += Number(r.shares || 0);
    summary.saves += Number(r.saves || 0);
    if (Number(r.avg_watch_sec || 0) > 0) {
      watchWeighted += Number(r.avg_watch_sec);
      watchCount += 1;
    }
  }

  summary.us_share_pct = summary.views > 0
    ? Number(((summary.us_views / summary.views) * 100).toFixed(1))
    : 0;
  summary.engagement_rate_pct = summary.views > 0
    ? Number((((summary.likes + summary.comments_count + summary.shares + summary.saves) / summary.views) * 100).toFixed(2))
    : 0;
  summary.avg_watch_sec = watchCount > 0 ? Number((watchWeighted / watchCount).toFixed(1)) : 0;
  return summary;
}

export function seedDefaultInstagramReels(db, mode, { forceAddMissing = false } = {}) {
  const existingCount = db.prepare('SELECT COUNT(*) AS cnt FROM instagram_reels WHERE mode = ?').get(mode)?.cnt || 0;
  if (existingCount > 0 && !forceAddMissing) return 0;

  const existingCodes = new Set(
    db.prepare('SELECT code FROM instagram_reels WHERE mode = ?').all(mode).map((r) => r.code)
  );

  const isDemo = mode === 'demo';
  const defaults = [
    {
      code: 'IG01',
      title: '99% Fail Level 10! Can YOU Beat This Pond?',
      caption: '99% of players panic when the pond hits 12/12 on Level 10 😱🐟\nTap the right koi before the pond overflows — can you beat it?\n\nComment "PLAY" if you want early access to Koi Flow! 👇',
      hashtags: '#reels #puzzlegame #mobilegame #koiflow #braingame #indiegame #satisfying #gaming',
      video_local_path: 'Reels_9x16/EP01_Lv10_ASO_V2_AnimatedMascot_9x16.mp4',
      hook_note: 'Fail-bait Lv10 Super Hard + MascotKoi ôm đầu ở 27s',
      status: isDemo ? 'published' : 'draft',
      ig_permalink: isDemo ? 'https://www.instagram.com/reels/' : '',
      published_at: isDemo ? new Date(Date.now() - 4 * 86400000).toISOString() : '',
      views: isDemo ? 14200 : 0,
      reach: isDemo ? 12100 : 0,
      us_pct: isDemo ? 54.0 : 0,
      likes: isDemo ? 890 : 0,
      comments_count: isDemo ? 42 : 0,
      shares: isDemo ? 165 : 0,
      saves: isDemo ? 210 : 0,
      avg_watch_sec: isDemo ? 18.4 : 0
    },
    {
      code: 'IG02',
      title: "Don't Fill the Pond! 12/12 Panic → COMBO x34!",
      caption: "12/12 FULL pond... wait for that insane COMBO x34 comeback! 🐉🔥\nWould you have survived this clutch?\n\nFollow @koiflow for daily satisfying fish puzzles!",
      hashtags: '#reels #oddlysatisfying #puzzlegame #mobilegaming #koiflow #dragonkoi #indiegamedev',
      video_local_path: 'Reels_9x16/EP01_DontFillPond_MascotDragon_V2_9x16.mp4',
      hook_note: 'Clutch comeback 12/12 → COMBO x34 + MascotDragon hoảng sợ',
      status: isDemo ? 'published' : 'draft',
      ig_permalink: isDemo ? 'https://www.instagram.com/reels/' : '',
      published_at: isDemo ? new Date(Date.now() - 2 * 86400000).toISOString() : '',
      views: isDemo ? 9800 : 0,
      reach: isDemo ? 8450 : 0,
      us_pct: isDemo ? 48.5 : 0,
      likes: isDemo ? 640 : 0,
      comments_count: isDemo ? 29 : 0,
      shares: isDemo ? 112 : 0,
      saves: isDemo ? 145 : 0,
      avg_watch_sec: isDemo ? 16.2 : 0
    },
    {
      code: 'IG03',
      title: 'Feed Your Koi & Unlock Mythic Fish! (LV.5 MAX)',
      caption: 'Feed your koi, level up to LV.5 MAX, and unlock mythic fish for your pond! ✨🐟\nWhich koi design is your favorite? Drop a comment! 👇',
      hashtags: '#reels #cozygame #koifish #mobilegame #indiegame #koiflow #relaxinggames',
      video_local_path: 'Reels_9x16/Creative_HomeFeed_MascotCyanKoi_9x16.mp4',
      hook_note: 'Home → Feed → chuyển cảnh ánh sáng → Collection LV.5 MAX + MascotCyanKoi',
      status: isDemo ? 'published' : 'draft',
      ig_permalink: isDemo ? 'https://www.instagram.com/reels/' : '',
      published_at: isDemo ? new Date(Date.now() - 1 * 86400000).toISOString() : '',
      views: isDemo ? 6400 : 0,
      reach: isDemo ? 5500 : 0,
      us_pct: isDemo ? 41.0 : 0,
      likes: isDemo ? 410 : 0,
      comments_count: isDemo ? 18 : 0,
      shares: isDemo ? 74 : 0,
      saves: isDemo ? 98 : 0,
      avg_watch_sec: isDemo ? 13.9 : 0
    }
  ];

  let added = 0;
  for (const item of defaults) {
    if (existingCodes.has(item.code)) continue;
    createInstagramReel(db, mode, item);
    added += 1;
  }
  return added;
}

export function safeParseJson(str, fallback) {
  if (!str) return fallback;
  try {
    return JSON.parse(str);
  } catch {
    return fallback;
  }
}

export function ensureMarketChannels(db) {
  const now = new Date().toISOString();
  const markets = [
    {
      market_code: 'JP',
      label: 'Nhật Bản',
      flag: '🇯🇵',
      language_code: 'ja',
      country_codes: JSON.stringify(['JP']),
      suggested_handle: '@KoiFlow-JP',
      golden_hours_vn: '17:00 – 20:00 VN (19:00 – 22:00 JST)'
    },
    {
      market_code: 'KR',
      label: 'Hàn Quốc',
      flag: '🇰🇷',
      language_code: 'ko',
      country_codes: JSON.stringify(['KR']),
      suggested_handle: '@KoiFlow-KR',
      golden_hours_vn: '17:00 – 20:00 VN (19:00 – 22:00 KST)'
    },
    {
      market_code: 'TW',
      label: 'Đài Loan / HK',
      flag: '🇹🇼',
      language_code: 'zh-Hant',
      country_codes: JSON.stringify(['TW', 'HK']),
      suggested_handle: '@KoiFlow-TW',
      golden_hours_vn: '18:00 – 21:00 VN (19:00 – 22:00 CST)'
    }
  ];

  const stmt = db.prepare(`
    INSERT INTO market_channels (
      market_code, label, flag, language_code, country_codes,
      suggested_handle, golden_hours_vn, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(market_code) DO UPDATE SET
      label = excluded.label,
      flag = excluded.flag,
      language_code = excluded.language_code,
      country_codes = excluded.country_codes,
      suggested_handle = excluded.suggested_handle,
      golden_hours_vn = excluded.golden_hours_vn
  `);

  for (const m of markets) {
    stmt.run(
      m.market_code,
      m.label,
      m.flag,
      m.language_code,
      m.country_codes,
      m.suggested_handle,
      m.golden_hours_vn,
      now
    );
  }
}

export function listMarketChannels(db) {
  return db.prepare(`
    SELECT * FROM market_channels
    ORDER BY CASE market_code WHEN 'JP' THEN 1 WHEN 'KR' THEN 2 WHEN 'TW' THEN 3 ELSE 9 END
  `).all().map((row) => ({
    ...row,
    country_codes: safeParseJson(row.country_codes, [])
  }));
}

export function getMarketChannel(db, marketCode) {
  const row = db.prepare('SELECT * FROM market_channels WHERE market_code = ?').get(String(marketCode || '').toUpperCase());
  if (!row) return null;
  return {
    ...row,
    country_codes: safeParseJson(row.country_codes, [])
  };
}

export function updateMarketChannel(db, marketCode, fields) {
  const code = String(marketCode || '').toUpperCase();
  const existing = getMarketChannel(db, code);
  if (!existing) return null;
  const allow = [
    'is_connected', 'channel_id', 'channel_title', 'channel_handle', 'channel_url',
    'subscriber_count', 'view_count', 'video_count', 'target_country_views',
    'avg_view_pct', 'likes', 'comments_count', 'last_sync_at'
  ];
  const sets = ['updated_at = ?'];
  const params = [new Date().toISOString()];
  for (const k of allow) {
    if (fields[k] !== undefined) {
      sets.push(`${k} = ?`);
      params.push(fields[k]);
    }
  }
  params.push(code);
  db.prepare(`UPDATE market_channels SET ${sets.join(', ')} WHERE market_code = ?`).run(...params);
  return getMarketChannel(db, code);
}

export function listMarketVideos(db, marketCode = 'all') {
  const hasFilter = Boolean(marketCode && marketCode !== 'all');
  const rows = hasFilter
    ? db.prepare('SELECT * FROM market_videos WHERE market_code = ? ORDER BY id ASC').all(String(marketCode).toUpperCase())
    : db.prepare(`
        SELECT * FROM market_videos
        ORDER BY CASE market_code WHEN 'JP' THEN 1 WHEN 'KR' THEN 2 WHEN 'TW' THEN 3 ELSE 9 END, id ASC
      `).all();
  return rows.map((r) => ({ ...r, tags: safeParseJson(r.tags, []) }));
}

export function getMarketVideo(db, id) {
  const row = db.prepare('SELECT * FROM market_videos WHERE id = ?').get(Number(id));
  if (!row) return null;
  return { ...row, tags: safeParseJson(row.tags, []) };
}

export function updateMarketVideo(db, id, fields) {
  const existing = getMarketVideo(db, id);
  if (!existing) return null;
  const allow = [
    'title', 'description', 'tags', 'default_language', 'privacy_status',
    'schedule_hint', 'status', 'upload_progress', 'youtube_video_id',
    'views', 'target_country_views', 'likes', 'comments_count',
    'error_message', 'video_local_path', 'video_original_name', 'video_size_bytes'
  ];
  const sets = ['updated_at = ?'];
  const params = [new Date().toISOString()];
  for (const k of allow) {
    if (fields[k] !== undefined) {
      sets.push(`${k} = ?`);
      if (k === 'tags') {
        params.push(JSON.stringify(parseTagsString(fields[k])));
      } else {
        params.push(fields[k]);
      }
    }
  }
  params.push(Number(id));
  db.prepare(`UPDATE market_videos SET ${sets.join(', ')} WHERE id = ?`).run(...params);
  return getMarketVideo(db, id);
}

export function refreshMarketVideoFileSizes(db) {
  const rows = db.prepare('SELECT id, video_local_path, video_size_bytes FROM market_videos').all();
  const upd = db.prepare('UPDATE market_videos SET video_size_bytes = ?, video_original_name = ? WHERE id = ?');
  for (const r of rows) {
    if (!r.video_local_path) continue;
    const safePath = resolveSafeLocalVideoPath(r.video_local_path);
    const sizeBytes = safePath ? fs.statSync(safePath).size : 0;
    const baseName = safePath ? path.basename(safePath) : path.basename(r.video_local_path);
    if (sizeBytes !== Number(r.video_size_bytes || 0)) {
      upd.run(sizeBytes, baseName, r.id);
    }
  }
}

export function seedDefaultMarketVideos(db) {
  const existingCodes = new Set(
    db.prepare('SELECT code FROM market_videos').all().map((r) => r.code)
  );
  const now = new Date().toISOString();

  const items = [
    // JAPAN (JP)
    {
      market_code: 'JP',
      code: 'JP01',
      title: '99%が失敗するレベル10！この池をクリアできる？ #shorts #パズルゲーム',
      description: '池が12/12で満タンになる超激ムズLv.10！正しい順番で錦鯉をタップして脱出しよう🐟\n「クリアできそう！」と思ったらコメントで教えてね！\n\n#shorts #コイフロー #パズルゲーム #スマホゲーム #脳トレ #錦鯉 #インディーゲーム',
      tags: ['shorts', 'パズルゲーム', 'スマホゲーム', '脳トレ', '錦鯉', 'Koi Flow', '激ムズ', 'ゲーム実況'],
      default_language: 'ja',
      video_local_path: 'Localized/JP/JP01_Lv10_FailBait.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 JST)'
    },
    {
      market_code: 'JP',
      code: 'JP02',
      title: '12/12ギリギリから34コンボ大逆転！気持ちよすぎる錦鯉パズル #shorts',
      description: '池があふれる寸前のピンチから奇跡の34コンボ連撃！🐉✨\n最後スッキリしたい人はぜひ見てね！\n\n#shorts #スッキリ #パズルゲーム #コイフロー #スマホゲーム #癒やしゲーム',
      tags: ['shorts', 'スッキリ', 'コンボ', 'パズルゲーム', 'Koi Flow', 'スマホゲーム', '錦鯉'],
      default_language: 'ja',
      video_local_path: 'Localized/JP/JP02_DontFillPond_Dragon.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 JST)'
    },
    {
      market_code: 'JP',
      code: 'JP03',
      title: '錦鯉にエサをあげてLV.5 MAXへ！レア魚が可愛すぎる癒やし池 #shorts',
      description: 'タップでエサをあげてお気に入りの錦鯉を育てよう！神話レベルのレア錦鯉も解放できるよ✨🐟\nあなたの推し鯉はどれ？コメントで教えてね！\n\n#shorts #癒やしゲーム #錦鯉 #育成ゲーム #コイフロー #スマホゲーム #インディーゲーム',
      tags: ['shorts', '癒やしゲーム', '育成ゲーム', '錦鯉', 'Koi Flow', 'スマホゲーム', 'アクアリウム'],
      default_language: 'ja',
      video_local_path: 'Localized/JP/JP03_HomeFeed_CyanKoi.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 JST)'
    },
    // KOREA (KR)
    {
      market_code: 'KR',
      code: 'KR01',
      title: '99%가 실패하는 레벨 10! 이 연못 깰 수 있어요? #shorts #퍼즐게임',
      description: '연못이 12/12 가득 차면 탈락! 극악 난이도 레벨 10에서 알맞은 비단잉어를 탭해 탈출해보세요🐟\n직접 플레이해보고 싶다면 댓글 남겨주세요!\n\n#shorts #퍼즐게임 #모바일게임 #코이플로우 #두뇌게임 #비단잉어 #인디게임',
      tags: ['shorts', '퍼즐게임', '모바일게임', '두뇌게임', 'Koi Flow', '비단잉어', '극악난이도'],
      default_language: 'ko',
      video_local_path: 'Localized/KR/KR01_Lv10_FailBait.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 KST)'
    },
    {
      market_code: 'KR',
      code: 'KR02',
      title: '12/12 위기에서 34콤보 대역전! 쾌감 폭발 물고기 퍼즐 #shorts',
      description: '연못이 넘치기 직전! 아슬아슬한 순간에 터지는 34콤보 클리어!🐉🔥\n보는 것만으로도 힐링되는 퍼즐 게임!\n\n#shorts #힐링게임 #퍼즐게임 #콤보 #코이플로우 #모바일게임',
      tags: ['shorts', '힐링게임', '퍼즐게임', '콤보', 'Koi Flow', '모바일게임', 'ASMR게임'],
      default_language: 'ko',
      video_local_path: 'Localized/KR/KR02_DontFillPond_Dragon.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 KST)'
    },
    {
      market_code: 'KR',
      code: 'KR03',
      title: '비단잉어 먹이주고 LV.5 MAX 달성! 신화 잉어 해금 #shorts #힐링게임',
      description: '터치로 먹이를 주고 나만의 연못을 꾸며보세요! 신화 등급 비단잉어를 수집해 보석 보너스까지✨🐟\n제일 마음에 드는 잉어는 무엇인가요?\n\n#shorts #힐링게임 #키우기게임 #비단잉어 #코이플로우 #모바일게임',
      tags: ['shorts', '힐링게임', '키우기게임', '비단잉어', 'Koi Flow', '수집게임', '모바일게임'],
      default_language: 'ko',
      video_local_path: 'Localized/KR/KR03_HomeFeed_CyanKoi.mp4',
      schedule_hint: '17:00 – 20:00 VN (19:00 – 22:00 KST)'
    },
    // TAIWAN / HONG KONG (TW - Traditional Chinese)
    {
      market_code: 'TW',
      code: 'TW01',
      title: '99%的人都過不了第10關！你能守住這座魚池嗎？ #shorts #益智遊戲',
      description: '魚池達到12/12就會爆滿失敗！地獄級難度第10關，點擊正確的錦鯉才能脫困🐟\n你覺得自己過得了嗎？歡迎在下方留言挑戰！\n\n#shorts #益智遊戲 #手機遊戲 #錦鯉 #KoiFlow #動腦遊戲 #獨立遊戲',
      tags: ['shorts', '益智遊戲', '手機遊戲', '動腦遊戲', '錦鯉', 'Koi Flow', '解謎遊戲'],
      default_language: 'zh-Hant',
      video_local_path: 'Localized/TW/TW01_Lv10_FailBait.mp4',
      schedule_hint: '18:00 – 21:00 VN (19:00 – 22:00 CST)'
    },
    {
      market_code: 'TW',
      code: 'TW02',
      title: '12/12極限危機→34連擊大翻盤！超紓壓錦鯉益智 #shorts',
      description: '差一點就滿池失敗，結果一口氣打出超狂34連擊清場！🐉🔥\n看完超紓壓的休閒益智手遊，你喜歡這種玩法嗎？\n\n#shorts #超紓壓 #益智遊戲 #手機遊戲 #錦鯉 #KoiFlow #休閒遊戲',
      tags: ['shorts', '超紓壓', '益智遊戲', '連擊', '手機遊戲', 'Koi Flow', '休閒遊戲'],
      default_language: 'zh-Hant',
      video_local_path: 'Localized/TW/TW02_DontFillPond_Dragon.mp4',
      schedule_hint: '18:00 – 21:00 VN (19:00 – 22:00 CST)'
    },
    {
      market_code: 'TW',
      code: 'TW03',
      title: '點擊餵養錦鯉衝到LV.5 MAX！解鎖超美神話魚 #shorts #療癒遊戲',
      description: '輕鬆點擊餵魚、培育專屬的療癒錦鯉魚池，收集神話魚種還能獲得寶石加成✨🐟\n你最喜歡哪一隻錦鯉呢？留言告訴我們！\n\n#shorts #療癒遊戲 #養成遊戲 #錦鯉 #手機遊戲 #KoiFlow #獨立遊戲',
      tags: ['shorts', '療癒遊戲', '養成遊戲', '錦鯉', '手機遊戲', 'Koi Flow', '收集遊戲'],
      default_language: 'zh-Hant',
      video_local_path: 'Localized/TW/TW03_HomeFeed_CyanKoi.mp4',
      schedule_hint: '18:00 – 21:00 VN (19:00 – 22:00 CST)'
    }
  ];

  const stmt = db.prepare(`
    INSERT INTO market_videos (
      market_code, code, title, description, tags, default_language,
      video_local_path, video_original_name, video_size_bytes,
      privacy_status, schedule_hint, status, created_at, updated_at
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, 'private', ?, 'draft', ?, ?)
  `);

  let added = 0;
  for (const item of items) {
    if (existingCodes.has(item.code)) continue;
    const safePath = resolveSafeLocalVideoPath(item.video_local_path);
    const sizeBytes = safePath ? fs.statSync(safePath).size : 0;
    const baseName = path.basename(item.video_local_path);
    stmt.run(
      item.market_code,
      item.code,
      item.title,
      item.description,
      JSON.stringify(item.tags),
      item.default_language,
      item.video_local_path,
      baseName,
      sizeBytes,
      item.schedule_hint,
      now,
      now
    );
    added += 1;
  }
  refreshMarketVideoFileSizes(db);
  return added;
}

export function parseTagsString(input) {
  if (!input) return [];
  if (Array.isArray(input)) return input.map((t) => String(t).trim()).filter(Boolean);
  return String(input)
    .split(',')
    .map((t) => t.trim())
    .filter(Boolean);
}
