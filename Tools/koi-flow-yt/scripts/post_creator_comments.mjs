import fs from 'node:fs';
import path from 'node:path';
import { google } from 'googleapis';
import { DATA_DIR, getDb } from '../src/db/database.js';
import { syncLiveData, syncMarketChannel } from '../src/services/youtube.js';

const db = getDb();
const cfg = JSON.parse(fs.readFileSync(path.join(DATA_DIR, 'client_secret.json'), 'utf8'));
const sec = cfg.web || cfg.installed || cfg;

function makeYoutube(tokenFile) {
  const tok = JSON.parse(fs.readFileSync(path.join(DATA_DIR, tokenFile), 'utf8'));
  const auth = new google.auth.OAuth2(sec.client_id, sec.client_secret);
  auth.setCredentials(tok);
  return google.youtube({ version: 'v3', auth });
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const JOBS = [
  // JP (@koiflow-jp)
  { market: 'JP', channelId: 'UCbZ-3tb_Hclu8fQ5W7-Itqg', tokenFile: 'tokens_market_JP.json', code: 'JP01', videoId: 'j546hvg4AP4', text: '雲のギミックで12/12満タンになっちゃった😭 みんなならレベル10クリアできる？' },
  { market: 'JP', channelId: 'UCbZ-3tb_Hclu8fQ5W7-Itqg', tokenFile: 'tokens_market_JP.json', code: 'JP02', videoId: '5YJO5gUVmgU', text: '12/12で終わったと思ったら34コンボ大逆転🔥 ハラハラした？それともスッキリ？' },
  { market: 'JP', channelId: 'UCbZ-3tb_Hclu8fQ5W7-Itqg', tokenFile: 'tokens_market_JP.json', code: 'JP03', videoId: 'oGdFQfN39pU', text: 'やっとLV.5 MAXまで育てた✨ こういう癒やし系ゲーム好き？' },
  { market: 'JP', channelId: 'UCbZ-3tb_Hclu8fQ5W7-Itqg', tokenFile: 'tokens_market_JP.json', code: 'JP04', videoId: 'I6-Igb6rVUI', text: 'どの池のテーマが一番好き？通常・ハロウィン・クリスマス・旧正月👇' },

  // KR (@koiflow-kr)
  { market: 'KR', channelId: 'UC1KDzpW57OA4cPV0WNwCq2g', tokenFile: 'tokens_market_KR.json', code: 'KR01', videoId: 'XumYyfsQ5ME', text: '구름에 가려진 물고기 때문에 12/12에서 망했어요 😭 여러분은 레벨 10 깰 수 있나요?' },
  { market: 'KR', channelId: 'UC1KDzpW57OA4cPV0WNwCq2g', tokenFile: 'tokens_market_KR.json', code: 'KR02', videoId: 'N8HbVG8khQM', text: '12/12에서 끝난 줄 알았는데 34콤보 대역전 🔥 보는 내내 쫄깃했나요?' },
  { market: 'KR', channelId: 'UC1KDzpW57OA4cPV0WNwCq2g', tokenFile: 'tokens_market_KR.json', code: 'KR03', videoId: 'Ibhf2kYeQy8', text: '드디어 비단잉어 LV.5 MAX 달성 ✨ 이런 힐링 게임 좋아하세요?' },
  { market: 'KR', channelId: 'UC1KDzpW57OA4cPV0WNwCq2g', tokenFile: 'tokens_market_KR.json', code: 'KR04', videoId: 'A8ku4WbN5X4', text: '4가지 연못 테마 중 뭐가 제일 예뻐요? 기본 / 할로윈 / 크리스마스 / 설날 👇' },

  // TW (@koiflow-tw)
  { market: 'TW', channelId: 'UC5BC0fcETEN91QJ-6ot-eYQ', tokenFile: 'tokens_market_TW.json', code: 'TW01', videoId: '1BRMp-5ygaE', text: '被雲朵擋住結果12/12爆池失敗了 😭 你覺得自己過得了第10關嗎？' },
  { market: 'TW', channelId: 'UC5BC0fcETEN91QJ-6ot-eYQ', tokenFile: 'tokens_market_TW.json', code: 'TW02', videoId: 'BlMF8tr3OM0', text: '以為12/12要輸了結果直接34連擊翻盤 🔥 看完覺得超紓壓還是超緊張？' },
  { market: 'TW', channelId: 'UC5BC0fcETEN91QJ-6ot-eYQ', tokenFile: 'tokens_market_TW.json', code: 'TW03', videoId: '0xqhq2DRhbg', text: '終於把錦鯉養到LV.5 MAX了 ✨ 你喜歡這種療癒養成玩法嗎？' },
  { market: 'TW', channelId: 'UC5BC0fcETEN91QJ-6ot-eYQ', tokenFile: 'tokens_market_TW.json', code: 'TW04', videoId: 'XN-VlPFRbAc', text: '4種魚池主題你最喜歡哪一個？經典／萬聖節／聖誕節／農曆新年 👇' },

  // US (@koi-flow) — remaining Level 1–20 gameplay videos (Lv7 already has 1 comment)
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV01', videoId: 'FfiWt_XHf3U', text: 'Welcome to Level 1 of Koi Flow! Tap matching koi into the pond loop — how does the water vibe feel? 🐟✨' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV02', videoId: '0Mkn8GUXFzc', text: 'Level 2 keeps it super chill! Would you play this to unwind after work? 💧' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV03', videoId: 'TdEhq-9LN94', text: 'Level 3 clear! How do you like the pacing so far — too easy or just right? 🐟' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV04', videoId: 'P7qydcYVvDE', text: 'Clean Level 4 pond clear! Wait until the tougher traps start showing up later 👀' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV05', videoId: '9TedJOiKJPk', text: 'Turn sound ON for Level 5 🔊 Do the water ripples and koi tap SFX feel satisfying?' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV06', videoId: 'GAHw1QpEcWY', text: 'Level 6 flowing smoothly! What color koi stands out best to you? 🐠' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV08', videoId: 'CL-oYtxrMvA', text: 'Level 8 starting to pick up speed — relaxing puzzle or brain teaser? 🤔' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV09', videoId: 'EKLUaNmuM5I', text: 'Level 9 warm-up right before the Super Hard Level 10 boss! Ready for the jump in difficulty? 🔥' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV10', videoId: 'D6-zkaqDTOo', text: 'Level 10 Super Hard full clear! That pond gets tight fast — how many tries would this take you? 🐟🔥' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV11', videoId: 'xD1UTrgh6f4', text: 'A breather on Level 11 after surviving Level 10! Loving the combo flow here ✨' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV12', videoId: 'kdJTYMCNjLI', text: 'Level 12 clear! Which mechanic would you want to see added next in Koi Flow? 👇' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV13', videoId: '-yfPKR_GNCk', text: 'Level 13 (Hard) really tests your lane order! Did you spot the cleanest way out? 🧠🐟' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV14', videoId: '0d9gO5x6dXI', text: 'Level 14 (Hard) gets super close to filling the pond — intense or satisfying? 🔥' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV15', videoId: '-PLW5Ah_Kws', text: 'Sound ON for Level 15 🔊 Pure cozy pond loop vibes!' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV16', videoId: 'BW3jeE2dg7g', text: 'Level 16 smooth sweep! How fast can you read the lanes? 🐠✨' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV17', videoId: '0nE20rRyHEM', text: 'Level 17 flowing cleanly right before the late Hard stages — rate the visuals 1–10! 🎨' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV18', videoId: 'pBKw5JInmP0', text: 'Level 18 (Hard) is no joke! One wrong tap jams the whole pond — could you one-shot it? 😅' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV19', videoId: 'X4Fd37dH_BM', text: 'Level 19 (Hard) cleared! Only one stage left before the Level 20 Super Hard finale 🔥' },
  { market: 'US', channelId: 'UCFF2LZVTo2Xnb14DbfhKjZw', tokenFile: 'tokens.json', code: 'LV20', videoId: 'RMW6ueFH0Lc', text: 'Level 20 SUPER HARD finale! 🏆 Would you keep playing past Level 20 on iOS / Android?' },
];

async function main() {
  const ytClients = {};
  const getYt = (tf) => (ytClients[tf] ||= makeYoutube(tf));

  const posted = [];
  const skipped = [];
  const failed = [];
  let quotaHit = false;

  for (const job of JOBS) {
    if (quotaHit) {
      skipped.push({ market: job.market, code: job.code, videoId: job.videoId, reason: 'quota_paused' });
      continue;
    }
    const yt = getYt(job.tokenFile);
    try {
      const existing = await yt.commentThreads.list({ part: ['snippet'], videoId: job.videoId, maxResults: 20 });
      const already = (existing.data.items || []).some(
        (it) => it.snippet?.topLevelComment?.snippet?.authorChannelId?.value === job.channelId
      );
      if (already) {
        console.log(`SKIP ${job.market} ${job.code} (${job.videoId}) — already commented`);
        skipped.push({ market: job.market, code: job.code, videoId: job.videoId, reason: 'already_commented' });
        continue;
      }

      const ins = await yt.commentThreads.insert({
        part: ['snippet'],
        requestBody: {
          snippet: {
            videoId: job.videoId,
            topLevelComment: { snippet: { textOriginal: job.text } }
          }
        }
      });
      const commentId = ins.data.id;
      console.log(`OK   ${job.market} ${job.code} (${job.videoId}) -> comment ${commentId}`);
      posted.push({ market: job.market, code: job.code, videoId: job.videoId, commentId });
      await sleep(1200);
    } catch (err) {
      const msg = String(err?.message || '');
      const reasons = (err?.errors || err?.response?.data?.error?.errors || []).map((e) => e.reason);
      console.log(`FAIL ${job.market} ${job.code} (${job.videoId}) -> ${msg}`);
      if (reasons.includes('quotaExceeded') || msg.toLowerCase().includes('quotaexceeded')) {
        quotaHit = true;
        failed.push({ market: job.market, code: job.code, videoId: job.videoId, error: msg, quota: true });
      } else {
        failed.push({ market: job.market, code: job.code, videoId: job.videoId, error: msg });
      }
    }
  }

  const syncResults = {};
  for (const m of ['JP', 'KR', 'TW']) {
    try {
      const r = await syncMarketChannel(db, m, { days: 28 });
      syncResults[m] = { ok: true, views: r.channel?.view_count, comments: r.channel?.comments_count };
    } catch (e) {
      syncResults[m] = { ok: false, error: e.message };
    }
  }
  try {
    const r = await syncLiveData(db, { days: 28 });
    syncResults.US = { ok: true, videosCount: r.videosCount };
  } catch (e) {
    syncResults.US = { ok: false, error: e.message };
  }

  console.log('=== SUMMARY ===');
  console.log(JSON.stringify({ quotaHit, postedCount: posted.length, skippedCount: skipped.length, failedCount: failed.length, posted, skipped, failed, syncResults }, null, 2));
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
