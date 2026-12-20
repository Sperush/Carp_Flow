import express from 'express';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  ensureMarketChannels,
  getDb,
  getSetting,
  refreshMarketVideoFileSizes,
  seedDefaultInstagramReels,
  seedDefaultMarketVideos,
  seedSeriesBlueprints,
  setSetting
} from './db/database.js';
import { seedDemoIfEmpty } from './db/seedDemo.js';
import { createApiRouter } from './routes/api.js';
import { getPort } from './services/youtube.js';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT_DIR = path.resolve(__dirname, '..');
const PUBLIC_DIR = path.join(ROOT_DIR, 'public');
const CHART_UMD_PATH = path.join(ROOT_DIR, 'node_modules', 'chart.js', 'dist', 'chart.umd.js');

const app = express();
const db = getDb();
seedDemoIfEmpty(db);
const blueprintVer = getSetting(db, 'series_blueprint_version', '');
const shouldRefresh = blueprintVer !== 'v2_real_mechanics';
seedSeriesBlueprints(db, 'demo', { refreshDrafts: shouldRefresh });
seedSeriesBlueprints(db, 'live', { refreshDrafts: shouldRefresh });
if (shouldRefresh) {
  setSetting(db, 'series_blueprint_version', 'v2_real_mechanics');
}
seedDefaultInstagramReels(db, 'demo');
seedDefaultInstagramReels(db, 'live');
ensureMarketChannels(db);
seedDefaultMarketVideos(db);
refreshMarketVideoFileSizes(db);

app.use(express.json({ limit: '5mb' }));
app.use(express.urlencoded({ extended: true, limit: '5mb' }));

// Serve Chart.js locally so the dashboard works offline without CDN dependencies
app.get('/vendor/chart.umd.js', (_req, res) => {
  res.sendFile(CHART_UMD_PATH);
});

app.use('/api', createApiRouter(db));
app.use(express.static(PUBLIC_DIR));

app.use((err, _req, res, _next) => {
  console.error('[Server Error]', err);
  res.status(500).json({ error: err?.message || 'Internal Server Error' });
});

const port = getPort();
app.listen(port, '127.0.0.1', () => {
  console.log(`\n  Koi-Flow YouTube Local Studio đang chạy tại: http://localhost:${port}`);
  console.log(`  Nhấn Ctrl+C để dừng server.\n`);
});
