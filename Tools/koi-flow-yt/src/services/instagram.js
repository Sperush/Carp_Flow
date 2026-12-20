import fs from 'node:fs';
import path from 'node:path';
import {
  DATA_DIR,
  UPLOADS_DIR,
  createInstagramReel,
  getSetting,
  listInstagramReels,
  resolveSafeLocalVideoPath,
  setSetting,
  updateInstagramReel
} from '../db/database.js';

export const GRAPH_VERSION = 'v21.0';
export const GRAPH_BASE = `https://graph.facebook.com/${GRAPH_VERSION}`;
export const RUPLOAD_BASE = `https://rupload.facebook.com/ig-api-upload/${GRAPH_VERSION}`;
export const IG_CONFIG_PATH = path.join(DATA_DIR, 'instagram_config.json');

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export function maskSecret(str) {
  const s = String(str || '').trim();
  if (!s) return '';
  if (s.length <= 10) return `${s.slice(0, 2)}***${s.slice(-2)}`;
  return `${s.slice(0, 6)}...${s.slice(-4)}`;
}

export function readInstagramConfig() {
  if (!fs.existsSync(IG_CONFIG_PATH)) return {};
  try {
    return JSON.parse(fs.readFileSync(IG_CONFIG_PATH, 'utf8')) || {};
  } catch {
    return {};
  }
}

export function writeInstagramConfig(cfg) {
  fs.mkdirSync(DATA_DIR, { recursive: true });
  fs.writeFileSync(IG_CONFIG_PATH, JSON.stringify(cfg, null, 2), 'utf8');
}

export function clearInstagramConfig() {
  if (fs.existsSync(IG_CONFIG_PATH)) {
    fs.unlinkSync(IG_CONFIG_PATH);
  }
}

export function getInstagramStatus(db) {
  const cfg = readInstagramConfig();
  return {
    isConnected: Boolean(cfg.accessToken && cfg.igUserId),
    hasToken: Boolean(cfg.accessToken),
    tokenMasked: maskSecret(cfg.accessToken),
    hasAppSecret: Boolean(cfg.appSecret),
    appId: cfg.appId || '',
    igUserId: cfg.igUserId || '',
    igUsername: cfg.igUsername || '',
    igName: cfg.igName || '',
    pageId: cfg.pageId || '',
    pageName: cfg.pageName || '',
    followersCount: Number(cfg.followersCount || 0),
    mediaCount: Number(cfg.mediaCount || 0),
    tokenExpiresAt: cfg.tokenExpiresAt || '',
    lastSyncAt: getSetting(db, 'ig_last_sync_at', null),
    graphVersion: GRAPH_VERSION
  };
}

async function graphRequest(url, options = {}) {
  const res = await fetch(url, options);
  const text = await res.text();
  let data = {};
  try {
    data = text ? JSON.parse(text) : {};
  } catch {
    data = { rawText: text };
  }

  if (!res.ok || data?.error) {
    const errObj = data?.error || {};
    const detail = [errObj.message, errObj.error_user_msg].filter(Boolean).join(' — ');
    const codeTag = errObj.code ? ` (Meta code ${errObj.code})` : '';
    throw new Error((detail || `Meta Graph API HTTP ${res.status}`) + codeTag);
  }
  return data;
}

export async function exchangeLongLivedToken({ appId, appSecret, shortToken }) {
  const cid = String(appId || '').trim();
  const csec = String(appSecret || '').trim();
  const tok = String(shortToken || '').trim();
  if (!cid || !csec || !tok) {
    throw new Error('Cần đủ Meta App ID, App Secret và Access Token ngắn hạn để đổi sang Token 60 ngày.');
  }

  const q = new URLSearchParams({
    grant_type: 'fb_exchange_token',
    client_id: cid,
    client_secret: csec,
    fb_exchange_token: tok
  });
  const data = await graphRequest(`${GRAPH_BASE}/oauth/access_token?${q.toString()}`);
  const expiresSec = Number(data.expires_in || 5184000);
  const tokenExpiresAt = new Date(Date.now() + expiresSec * 1000).toISOString();
  return {
    accessToken: data.access_token || tok,
    expiresIn: expiresSec,
    tokenExpiresAt
  };
}

export async function discoverInstagramAccounts(accessToken) {
  const tok = String(accessToken || '').trim();
  if (!tok) {
    throw new Error('Vui lòng dán Meta Access Token trước khi tự nhận tài khoản Instagram.');
  }

  const q = new URLSearchParams({
    fields: 'id,name,instagram_business_account{id,username,name,followers_count,media_count}',
    access_token: tok
  });
  const data = await graphRequest(`${GRAPH_BASE}/me/accounts?${q.toString()}`);
  const pages = Array.isArray(data.data) ? data.data : [];

  const accounts = pages
    .filter((p) => p?.instagram_business_account?.id)
    .map((p) => ({
      pageId: p.id,
      pageName: p.name || '',
      igUserId: p.instagram_business_account.id,
      igUsername: p.instagram_business_account.username || '',
      igName: p.instagram_business_account.name || '',
      followersCount: Number(p.instagram_business_account.followers_count || 0),
      mediaCount: Number(p.instagram_business_account.media_count || 0)
    }));

  if (!accounts.length) {
    throw new Error(
      'Không tìm thấy Instagram Business/Creator Account liên kết với Facebook Page nào trong Token này. Hãy kiểm tra: (1) IG đã chuyển sang Business/Creator và liên kết với 1 Facebook Page, (2) Token có quyền pages_show_list + instagram_basic.'
    );
  }
  return { accounts };
}

export async function saveInstagramConfig(db, payload = {}) {
  const prev = readInstagramConfig();
  const next = {
    ...prev,
    updatedAt: new Date().toISOString()
  };

  if (payload.accessToken !== undefined && String(payload.accessToken).trim()) {
    next.accessToken = String(payload.accessToken).trim();
  }
  if (payload.igUserId !== undefined) {
    next.igUserId = String(payload.igUserId || '').trim();
  }
  if (payload.appId !== undefined) {
    next.appId = String(payload.appId || '').trim();
  }
  if (payload.appSecret !== undefined && String(payload.appSecret).trim()) {
    next.appSecret = String(payload.appSecret).trim();
  }
  if (payload.pageId !== undefined) next.pageId = String(payload.pageId || '').trim();
  if (payload.pageName !== undefined) next.pageName = String(payload.pageName || '').trim();
  if (payload.igUsername !== undefined) next.igUsername = String(payload.igUsername || '').trim();
  if (payload.igName !== undefined) next.igName = String(payload.igName || '').trim();

  if (payload.exchangeLongLived && next.appId && next.appSecret && next.accessToken) {
    const exchanged = await exchangeLongLivedToken({
      appId: next.appId,
      appSecret: next.appSecret,
      shortToken: next.accessToken
    });
    next.accessToken = exchanged.accessToken;
    next.tokenExpiresAt = exchanged.tokenExpiresAt;
  }

  if (next.igUserId && next.accessToken) {
    try {
      const q = new URLSearchParams({
        fields: 'id,username,name,followers_count,media_count',
        access_token: next.accessToken
      });
      const profile = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(next.igUserId)}?${q.toString()}`);
      next.igUsername = profile.username || next.igUsername || '';
      next.igName = profile.name || next.igName || '';
      next.followersCount = Number(profile.followers_count || 0);
      next.mediaCount = Number(profile.media_count || 0);
    } catch {
      // Keep saved config even if optional profile lookup lacks a field
    }
  }

  writeInstagramConfig(next);
  return getInstagramStatus(db);
}

export function resolveReelVideoFile(reel) {
  if (!reel) {
    throw new Error('Không tìm thấy mục Reel.');
  }
  if (reel.video_filename) {
    const fp = path.join(UPLOADS_DIR, reel.video_filename);
    if (fs.existsSync(fp)) {
      const stat = fs.statSync(fp);
      if (stat.isFile() && stat.size > 0) {
        return { filePath: fp, sizeBytes: stat.size };
      }
    }
  }
  if (reel.video_local_path) {
    const safePath = resolveSafeLocalVideoPath(reel.video_local_path);
    if (safePath) {
      const stat = fs.statSync(safePath);
      if (stat.size > 0) {
        return { filePath: safePath, sizeBytes: stat.size };
      }
    }
  }
  throw new Error('Chưa đính kèm file video (.mp4) hợp lệ cho Reel này.');
}

export async function publishReelToInstagram(db, reel, onProgress = () => {}) {
  const cfg = readInstagramConfig();
  if (!cfg.accessToken || !cfg.igUserId) {
    throw new Error('Chưa kết nối Instagram Graph API (thiếu Access Token hoặc IG User ID).');
  }

  const { filePath } = resolveReelVideoFile(reel);
  const fullCaption = [reel.caption, reel.hashtags]
    .map((s) => String(s || '').trim())
    .filter(Boolean)
    .join('\n\n');

  onProgress(15);

  // Step A: Create Resumable Reels container
  const createBody = new URLSearchParams({
    media_type: 'REELS',
    upload_type: 'resumable',
    caption: fullCaption,
    share_to_feed: 'true',
    access_token: cfg.accessToken
  });

  const created = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(cfg.igUserId)}/media`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: createBody.toString()
  });

  const containerId = created.id;
  if (!containerId) {
    throw new Error('Meta không trả về container ID khi khởi tạo upload Reels.');
  }
  const uploadUri = created.uri || `${RUPLOAD_BASE}/${containerId}`;
  onProgress(25, { ig_container_id: containerId });

  // Step B: Stream raw binary MP4 via Meta rupload endpoint (no public URL needed)
  const fileBuffer = await fs.promises.readFile(filePath);
  const ruploadRes = await fetch(uploadUri, {
    method: 'POST',
    headers: {
      Authorization: `OAuth ${cfg.accessToken}`,
      offset: '0',
      file_size: String(fileBuffer.length),
      'Content-Type': 'application/octet-stream'
    },
    body: fileBuffer
  });
  const ruploadText = await ruploadRes.text();
  let ruploadData = {};
  try {
    ruploadData = ruploadText ? JSON.parse(ruploadText) : {};
  } catch {
    ruploadData = { rawText: ruploadText };
  }
  if (!ruploadRes.ok || ruploadData?.error || ruploadData?.success === false) {
    const msg = ruploadData?.error?.message || ruploadData?.debug_info?.message || ruploadText || `HTTP ${ruploadRes.status}`;
    throw new Error(`Tải file video lên rupload.facebook.com thất bại: ${msg}`);
  }
  onProgress(55);

  // Step C: Poll container processing status until FINISHED
  let finished = false;
  let lastStatus = '';
  for (let attempt = 1; attempt <= 45; attempt += 1) {
    await sleep(3000);
    const statusQuery = new URLSearchParams({
      fields: 'status_code,status',
      access_token: cfg.accessToken
    });
    const statusRes = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(containerId)}?${statusQuery.toString()}`);
    const code = String(statusRes.status_code || '').toUpperCase();
    lastStatus = statusRes.status || code;

    if (code === 'FINISHED') {
      finished = true;
      break;
    }
    if (code === 'ERROR' || code === 'EXPIRED') {
      throw new Error(`Meta xử lý video Reels bị lỗi (${code}): ${lastStatus}`);
    }
    onProgress(Math.min(88, 55 + attempt * 2));
  }

  if (!finished) {
    throw new Error(`Quá thời gian chờ Meta xử lý video (container ${containerId}, trạng thái cuối: ${lastStatus || 'IN_PROGRESS'}).`);
  }

  // Step D: Publish container
  onProgress(92);
  const publishBody = new URLSearchParams({
    creation_id: containerId,
    access_token: cfg.accessToken
  });
  const published = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(cfg.igUserId)}/media_publish`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: publishBody.toString()
  });

  const igMediaId = published.id;
  if (!igMediaId) {
    throw new Error('media_publish không trả về Media ID.');
  }

  // Step E: Fetch permalink & timestamp
  let igPermalink = 'https://www.instagram.com/';
  let publishedAt = new Date().toISOString();
  try {
    const infoQuery = new URLSearchParams({
      fields: 'id,permalink,timestamp',
      access_token: cfg.accessToken
    });
    const info = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(igMediaId)}?${infoQuery.toString()}`);
    if (info.permalink) igPermalink = info.permalink;
    if (info.timestamp) publishedAt = info.timestamp;
  } catch {
    // Non-fatal
  }

  onProgress(100);
  return {
    igMediaId,
    igContainerId: containerId,
    igPermalink,
    publishedAt
  };
}

function parseInsightsMetrics(insightList = []) {
  const out = {};
  for (const m of insightList) {
    const val = m?.values?.[0]?.value ?? m?.total_value?.value ?? 0;
    if (m?.name) out[m.name] = Number(val || 0);
  }
  return out;
}

async function fetchMediaInsightsBestEffort(mediaId, accessToken) {
  const candidates = [
    'views,reach,saved,shares',
    'plays,reach,saved,shares',
    'reach,saved,shares'
  ];
  for (const metrics of candidates) {
    try {
      const q = new URLSearchParams({ metric: metrics, access_token: accessToken });
      const res = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(mediaId)}/insights?${q.toString()}`);
      return parseInsightsMetrics(res.data || []);
    } catch {
      // try next fallback metric list
    }
  }
  return {};
}

export async function syncInstagramInsights(db) {
  const cfg = readInstagramConfig();
  if (!cfg.accessToken || !cfg.igUserId) {
    throw new Error('Chưa kết nối Instagram Graph API.');
  }

  const warnings = [];

  // Refresh profile stats
  try {
    const pq = new URLSearchParams({
      fields: 'id,username,name,followers_count,media_count',
      access_token: cfg.accessToken
    });
    const profile = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(cfg.igUserId)}?${pq.toString()}`);
    cfg.igUsername = profile.username || cfg.igUsername || '';
    cfg.igName = profile.name || cfg.igName || '';
    cfg.followersCount = Number(profile.followers_count || 0);
    cfg.mediaCount = Number(profile.media_count || 0);
    cfg.updatedAt = new Date().toISOString();
    writeInstagramConfig(cfg);
  } catch (err) {
    warnings.push(`Không làm mới được thông tin profile IG: ${err.message}`);
  }

  // Fetch recent media
  const mq = new URLSearchParams({
    fields: 'id,caption,media_type,media_product_type,permalink,timestamp,like_count,comments_count',
    limit: '25',
    access_token: cfg.accessToken
  });
  const mediaRes = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(cfg.igUserId)}/media?${mq.toString()}`);
  const allMedia = Array.isArray(mediaRes.data) ? mediaRes.data : [];
  const reels = allMedia.filter((m) => m.media_product_type === 'REELS' || m.media_type === 'VIDEO');

  // Optional account-level US follower demographics (requires >= 100 followers on Meta)
  let accountUsPct = null;
  try {
    const dq = new URLSearchParams({
      metric: 'follower_demographics',
      period: 'lifetime',
      metric_type: 'total_value',
      breakdown: 'country',
      access_token: cfg.accessToken
    });
    const demoRes = await graphRequest(`${GRAPH_BASE}/${encodeURIComponent(cfg.igUserId)}/insights?${dq.toString()}`);
    const results = demoRes?.data?.[0]?.total_value?.breakdowns?.[0]?.results || [];
    const totalFollowers = results.reduce((acc, r) => acc + Number(r.value || 0), 0);
    const usEntry = results.find((r) => (r.dimension_values || [])[0] === 'US');
    if (totalFollowers > 0 && usEntry) {
      accountUsPct = Number(((Number(usEntry.value || 0) / totalFollowers) * 100).toFixed(1));
    }
  } catch {
    warnings.push('Meta yêu cầu >= 100 followers mới mở API follower_demographics theo quốc gia; hãy nhập US % thủ công từ app Instagram.');
  }

  const existingRows = listInstagramReels(db, 'live');
  let syncedCount = 0;

  for (const m of reels) {
    const metrics = await fetchMediaInsightsBestEffort(m.id, cfg.accessToken);
    const views = Number(metrics.views ?? metrics.plays ?? metrics.reach ?? 0);
    const reach = Number(metrics.reach ?? 0);
    const saves = Number(metrics.saved ?? 0);
    const shares = Number(metrics.shares ?? 0);
    const likes = Number(m.like_count ?? 0);
    const commentsCount = Number(m.comments_count ?? 0);

    const matched = existingRows.find(
      (r) => (r.ig_media_id && r.ig_media_id === m.id) || (m.permalink && r.ig_permalink === m.permalink)
    );

    if (matched) {
      const nextUsPct = Number(matched.us_pct || 0) > 0
        ? Number(matched.us_pct)
        : (accountUsPct !== null ? accountUsPct : 0);

      updateInstagramReel(db, 'live', matched.id, {
        status: 'published',
        ig_media_id: m.id,
        ig_permalink: m.permalink || matched.ig_permalink,
        published_at: m.timestamp || matched.published_at,
        views: views || matched.views,
        reach: reach || matched.reach,
        us_pct: nextUsPct,
        likes,
        comments_count: commentsCount,
        shares: shares || matched.shares,
        saves: saves || matched.saves
      });
    } else {
      const firstLine = String(m.caption || '').split(/\r?\n/)[0].trim();
      const title = firstLine ? firstLine.slice(0, 80) : `IG Reel ${m.id.slice(-6)}`;
      createInstagramReel(db, 'live', {
        code: `IG${String(m.id).slice(-3)}`,
        title,
        caption: m.caption || '',
        hashtags: '',
        status: 'published',
        ig_media_id: m.id,
        ig_permalink: m.permalink || '',
        published_at: m.timestamp || '',
        views,
        reach,
        us_pct: accountUsPct !== null ? accountUsPct : 0,
        likes,
        comments_count: commentsCount,
        shares,
        saves
      });
    }
    syncedCount += 1;
  }

  setSetting(db, 'ig_last_sync_at', new Date().toISOString());
  return {
    syncedCount,
    accountUsPct,
    warnings,
    status: getInstagramStatus(db)
  };
}
