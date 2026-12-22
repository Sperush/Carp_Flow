import fs from 'node:fs';
import path from 'node:path';
import { google } from 'googleapis';
import { DATA_DIR, OUTPUTS_DIR, getDb } from '../src/db/database.js';
import { syncLiveData, syncMarketChannel } from '../src/services/youtube.js';

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const cfg = JSON.parse(fs.readFileSync(path.join(DATA_DIR, 'client_secret.json'), 'utf8'));
const sec = cfg.web || cfg.installed || cfg;

function makeYoutube(tokenFile) {
  const tokenPath = path.join(DATA_DIR, tokenFile);
  const readTok = () => JSON.parse(fs.readFileSync(tokenPath, 'utf8'));
  const auth = new google.auth.OAuth2(sec.client_id, sec.client_secret);
  auth.setCredentials(readTok());
  auth.on('tokens', (newTokens) => {
    const current = readTok();
    fs.writeFileSync(tokenPath, JSON.stringify({ ...current, ...newTokens }, null, 2), 'utf8');
  });
  return google.youtube({ version: 'v3', auth });
}

const JOBS = [
  {
    market: 'US',
    handle: '@koi-flow',
    tokenFile: 'tokens.json',
    code: 'US_DRAGON_V3',
    relPath: 'Voiced/US/US02_DontFillPond_Dragon_Female.mp4',
    lang: 'en',
    audioLang: 'en-US',
    playlistTitle: 'Koi Flow — Can You Solve This?',
    title: 'Do You Like This NEW Koi Style? 🐟❄️ 13/13 to 59 Combo! #shorts #puzzle',
    description:
      'We updated the koi art style & winter pond visuals in Koi Flow: Fish Loop Puzzle! 🐟✨\n' +
      'One fish away from losing at 13/13... then a massive 59x Fever Overdrive comeback! 🐉🔥\n\n' +
      'What do you think of this new koi look — better than before? Drop your honest thoughts in the comments! 👇\n\n' +
      '#shorts #koiflow #puzzlegame #mobilegame #indiegame #koi #oddlysatisfying #casualgame',
    tags: [
      'shorts', 'Koi Flow', 'puzzle game', 'mobile game', 'koi',
      'new art style', 'indie game', 'oddly satisfying', 'fish puzzle', 'combo'
    ],
    comment:
      'We just redesigned our koi style & winter pond look! 🐟❄️ Do you like this new style better, and did that 13/13 → 59 combo comeback feel satisfying? Let us know honestly! 👇'
  },
  {
    market: 'JP',
    handle: '@koiflow-jp',
    tokenFile: 'tokens_market_JP.json',
    code: 'JP05',
    relPath: 'Voiced/JP/JP02_DontFillPond_Dragon_Female.mp4',
    lang: 'ja',
    audioLang: 'ja',
    title: 'この新しい錦鯉スタイル好き？🐟❄️ 13/13限界から59コンボ大逆転！ #shorts',
    description:
      '『Koi Flow』の錦鯉デザインと冬の池を新しくアップデートしました！🐟✨\n' +
      '13/13の限界ピンチから一気に59コンボの大逆転クリア！🐉🔥\n\n' +
      'この新しい錦鯉スタイル、気に入ってもらえましたか？ぜひコメントで感想を教えてください👇\n\n' +
      '#shorts #コイフロー #パズルゲーム #錦鯉 #スマホゲーム #インディーゲーム #スッキリ',
    tags: [
      'shorts', 'パズルゲーム', '錦鯉', 'コイフロー', 'Koi Flow',
      'スマホゲーム', 'インディーゲーム', 'スッキリ', 'コンボ'
    ],
    comment:
      '錦鯉のデザインと冬の池を新しくしてみました！🐟❄️ この新しいスタイル好きですか？13/13からの59コンボ逆転も気持ちよかったら教えてください👇'
  },
  {
    market: 'KR',
    handle: '@koiflow-kr',
    tokenFile: 'tokens_market_KR.json',
    code: 'KR05',
    relPath: 'Voiced/KR/KR02_DontFillPond_Dragon_Female.mp4',
    lang: 'ko',
    audioLang: 'ko',
    title: '이 새로운 비단잉어 스타일 어때요? 🐟❄️ 13/13 위기→59콤보 대역전! #shorts',
    description:
      '비단잉어 디자인과 겨울 얼음 연못 그래픽을 새롭게 업데이트했어요! 🐟✨\n' +
      '13/13 아슬아슬한 위기에서 터지는 59콤보 대역전 클리어! 🐉🔥\n\n' +
      '이번에 바뀐 새로운 비단잉어 스타일 마음에 드시나요? 댓글로 솔직한 의견 남겨주세요! 👇\n\n' +
      '#shorts #퍼즐게임 #비단잉어 #코이플로우 #모바일게임 #인디게임 #힐링게임',
    tags: [
      'shorts', '퍼즐게임', '비단잉어', '코이플로우', 'Koi Flow',
      '모바일게임', '인디게임', '콤보', '힐링게임'
    ],
    comment:
      '비단잉어 스타일이랑 겨울 연못 비주얼을 새로 바꿔봤어요! 🐟❄️ 이 새 스타일 마음에 드시나요? 13/13에서 59콤보 역전도 시원했는지 댓글로 알려주세요 👇'
  },
  {
    market: 'TW',
    handle: '@koiflow-tw',
    tokenFile: 'tokens_market_TW.json',
    code: 'TW05',
    relPath: 'Voiced/TW/TW02_DontFillPond_Dragon_Female.mp4',
    lang: 'zh-Hant',
    audioLang: 'zh-Hant',
    title: '你喜歡這個全新錦鯉風格嗎？🐟❄️ 13/13危機→59連擊大翻盤！ #shorts',
    description:
      '我們全新升級了《Koi Flow》的錦鯉畫風與冬日冰池視覺！🐟✨\n' +
      '差一隻就滿池失敗的13/13極限危機，直接打出59連擊清場翻盤！🐉🔥\n\n' +
      '你喜歡這次的新錦鯉風格嗎？歡迎在下方留言告訴我們你的想法！👇\n\n' +
      '#shorts #益智遊戲 #錦鯉 #手機遊戲 #KoiFlow #獨立遊戲 #超紓壓',
    tags: [
      'shorts', '益智遊戲', '錦鯉', '手機遊戲', 'Koi Flow',
      '獨立遊戲', '超紓壓', '連擊'
    ],
    comment:
      '我們剛幫錦鯉和冬日魚池換了全新風格！🐟❄️ 你喜歡這個新的錦鯉畫風嗎？看到13/13直接59連擊翻盤覺得過癮嗎？留言告訴我們吧 👇'
  }
];

async function postCommentWithRetry(youtube, videoId, text, maxAttempts = 3) {
  let lastErr = null;
  for (let attempt = 1; attempt <= maxAttempts; attempt++) {
    try {
      const ins = await youtube.commentThreads.insert({
        part: ['snippet'],
        requestBody: {
          snippet: {
            videoId,
            topLevelComment: { snippet: { textOriginal: text } }
          }
        }
      });
      return { ok: true, commentId: ins.data.id, attempt };
    } catch (err) {
      lastErr = err;
      console.log(`  [comment retry ${attempt}/${maxAttempts}] ${err?.message || err}`);
      if (attempt < maxAttempts) await sleep(5000);
    }
  }
  return { ok: false, error: String(lastErr?.message || lastErr) };
}

async function main() {
  const db = getDb();
  const results = [];

  for (const job of JOBS) {
    const filePath = path.join(OUTPUTS_DIR, job.relPath);
    if (!fs.existsSync(filePath)) {
      throw new Error(`Missing video file: ${filePath}`);
    }
    const fileSize = fs.statSync(filePath).size;
    console.log(`\n=== [${job.market}] ${job.handle} | Uploading ${job.relPath} (${(fileSize / (1024 * 1024)).toFixed(2)} MB) ===`);

    const youtube = makeYoutube(job.tokenFile);
    const entry = {
      market: job.market,
      handle: job.handle,
      code: job.code,
      title: job.title,
      videoId: null,
      actualPrivacyStatus: null,
      playlistAdded: null,
      commentResult: null,
      error: null
    };

    try {
      const up = await youtube.videos.insert({
        part: ['snippet', 'status'],
        notifySubscribers: true,
        requestBody: {
          snippet: {
            title: job.title,
            description: job.description,
            tags: job.tags,
            categoryId: '20',
            defaultLanguage: job.lang,
            defaultAudioLanguage: job.audioLang
          },
          status: {
            privacyStatus: 'public',
            selfDeclaredMadeForKids: false
          }
        },
        media: {
          body: fs.createReadStream(filePath)
        }
      });

      const videoId = up.data.id;
      const actualPrivacy = up.data.status?.privacyStatus || 'unknown';
      entry.videoId = videoId;
      entry.actualPrivacyStatus = actualPrivacy;
      console.log(`  UPLOADED: https://www.youtube.com/shorts/${videoId} | privacy=${actualPrivacy}`);

      // Add US video to target playlist
      let matchedPlaylistId = '';
      if (job.market === 'US' && job.playlistTitle) {
        try {
          const plRes = await youtube.playlists.list({
            part: ['snippet'],
            mine: true,
            maxResults: 50
          });
          const found = (plRes.data.items || []).find((p) => p.snippet?.title === job.playlistTitle);
          if (found) {
            matchedPlaylistId = found.id;
            await youtube.playlistItems.insert({
              part: ['snippet'],
              requestBody: {
                snippet: {
                  playlistId: found.id,
                  resourceId: { kind: 'youtube#video', videoId }
                }
              }
            });
            entry.playlistAdded = `${job.playlistTitle} (${found.id})`;
            console.log(`  PLAYLIST ADDED: ${entry.playlistAdded}`);
          } else {
            entry.playlistAdded = `NOT_FOUND: ${job.playlistTitle}`;
            console.log(`  PLAYLIST NOT FOUND: ${job.playlistTitle}`);
          }
        } catch (plErr) {
          entry.playlistAdded = `ERR: ${plErr?.message || plErr}`;
          console.log(`  PLAYLIST ERR: ${plErr?.message || plErr}`);
        }
      }

      // Record in local SQLite DB immediately
      const nowIso = new Date().toISOString();
      if (job.market === 'US') {
        db.prepare(`
          INSERT INTO videos (
            id, mode, playlist_id, title, description, tags, published_at, privacy_status,
            duration_sec, is_short, thumbnail_url, hook_note, updated_at
          ) VALUES (?, 'live', ?, ?, ?, ?, ?, ?, 31, 1, '', ?, ?)
          ON CONFLICT(id, mode) DO UPDATE SET
            playlist_id = CASE WHEN excluded.playlist_id != '' THEN excluded.playlist_id ELSE videos.playlist_id END,
            title = excluded.title,
            description = excluded.description,
            tags = excluded.tags,
            privacy_status = excluded.privacy_status,
            updated_at = excluded.updated_at
        `).run(
          videoId,
          matchedPlaylistId,
          job.title,
          job.description,
          JSON.stringify(job.tags),
          nowIso,
          actualPrivacy,
          'NEW Koi Style — DontFillPond Dragon Female (Lv41 13/13 -> 59 Combo)',
          nowIso
        );
      } else {
        const existing = db.prepare('SELECT id FROM market_videos WHERE market_code = ? AND code = ?').get(job.market, job.code);
        if (!existing) {
          db.prepare(`
            INSERT INTO market_videos (
              market_code, code, title, description, tags, default_language,
              video_local_path, video_original_name, video_size_bytes,
              privacy_status, schedule_hint, status, upload_progress,
              youtube_video_id, created_at, updated_at
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, '', 'uploaded', 100, ?, ?, ?)
          `).run(
            job.market,
            job.code,
            job.title,
            job.description,
            JSON.stringify(job.tags),
            job.lang,
            job.relPath,
            path.basename(job.relPath),
            fileSize,
            actualPrivacy,
            videoId,
            nowIso,
            nowIso
          );
        } else {
          db.prepare(`
            UPDATE market_videos SET
              title = ?, description = ?, tags = ?, privacy_status = ?,
              status = 'uploaded', upload_progress = 100, youtube_video_id = ?,
              video_local_path = ?, video_original_name = ?, video_size_bytes = ?, updated_at = ?
            WHERE id = ?
          `).run(
            job.title, job.description, JSON.stringify(job.tags), actualPrivacy,
            videoId, job.relPath, path.basename(job.relPath), fileSize, nowIso, existing.id
          );
        }
      }

      // Wait 4s then post creator comment
      console.log('  Waiting 4s before posting creator comment...');
      await sleep(4000);
      const cRes = await postCommentWithRetry(youtube, videoId, job.comment, 3);
      entry.commentResult = cRes;
      if (cRes.ok) {
        console.log(`  COMMENT OK: ${cRes.commentId} (attempt ${cRes.attempt})`);
      } else {
        console.log(`  COMMENT FAIL: ${cRes.error}`);
      }
    } catch (err) {
      entry.error = String(err?.message || err);
      console.log(`  UPLOAD FAIL [${job.market}]: ${entry.error}`);
    }

    results.push(entry);
  }

  // Sync local DB with YouTube
  const syncResults = {};
  try {
    const r = await syncLiveData(db, { days: 28 });
    syncResults.US = { ok: true, videosCount: r.videosCount, warnings: r.warnings };
  } catch (e) {
    syncResults.US = { ok: false, error: e?.message || String(e) };
  }
  for (const m of ['JP', 'KR', 'TW']) {
    try {
      const r = await syncMarketChannel(db, m, { days: 28 });
      syncResults[m] = { ok: true, videos: r.channel?.video_count, views: r.channel?.view_count, comments: r.channel?.comments_count };
    } catch (e) {
      syncResults[m] = { ok: false, error: e?.message || String(e) };
    }
  }

  console.log('\n=== SUMMARY ===');
  console.log(JSON.stringify({ results, syncResults }, null, 2));
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
