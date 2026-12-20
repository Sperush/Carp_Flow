import { seedDefaultInstagramReels, seedSeriesBlueprints, setSetting } from './database.js';

function isoDaysAgo(daysAgo, hour = 21) {
  const d = new Date();
  d.setUTCDate(d.getUTCDate() - daysAgo);
  d.setUTCHours(hour, 15, 0, 0);
  return d.toISOString();
}

function dateOnlyDaysAgo(daysAgo) {
  const d = new Date();
  d.setUTCDate(d.getUTCDate() - daysAgo);
  return d.toISOString().slice(0, 10);
}

function makeThumbSvgDataUri(title, accent = '#ff6b35') {
  const safe = String(title).replace(/[<>&"]/g, '').slice(0, 26);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="360" height="640" viewBox="0 0 360 640">
    <defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stop-color="#0d1b2a"/><stop offset="100%" stop-color="#1b3a4b"/></linearGradient></defs>
    <rect width="360" height="640" fill="url(#g)"/>
    <circle cx="180" cy="280" r="110" fill="${accent}" opacity="0.22"/>
    <circle cx="180" cy="280" r="70" fill="#2dd4bf" opacity="0.3"/>
    <text x="24" y="540" fill="#ffffff" font-family="Segoe UI, sans-serif" font-size="22" font-weight="700">${safe}</text>
    <text x="24" y="576" fill="${accent}" font-family="Segoe UI, sans-serif" font-size="14" font-weight="600">@Koi-Flow • Fish Loop Puzzle</text>
  </svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

export function seedDemoIfEmpty(db) {
  const countRow = db.prepare("SELECT COUNT(*) AS cnt FROM videos WHERE mode = 'demo'").get();
  if (countRow && countRow.cnt > 0) return;
  resetDemoData(db);
}

export function resetDemoData(db) {
  const tables = [
    'playlists',
    'videos',
    'video_country_metrics',
    'video_traffic_metrics',
    'daily_snapshots',
    'comments',
    'upload_queue',
    'instagram_reels'
  ];

  for (const t of tables) {
    db.prepare(`DELETE FROM ${t} WHERE mode = 'demo'`).run();
  }

  setSetting(db, 'demo_channel', {
    id: 'UC_KOI_FLOW_DEMO',
    title: 'Koi-Flow',
    handle: '@Koi-Flow',
    url: 'https://www.youtube.com/@Koi-Flow',
    subscriberCount: 1240,
    viewCount: 68420,
    videoCount: 10
  });
  setSetting(db, 'demo_last_sync_at', new Date().toISOString());

  const insertPlaylist = db.prepare(`
    INSERT INTO playlists (id, mode, title, description, item_count, thumbnail_url, published_at, is_tracked)
    VALUES (?, 'demo', ?, ?, ?, ?, ?, ?)
  `);

  insertPlaylist.run(
    'PL_CARP_US_TEST',
    'Koi Flow — Can You Solve This?',
    'Brain-teaser Shorts & puzzle hooks for Koi Flow: Fish Loop Puzzle (US test).',
    8,
    makeThumbSvgDataUri('Can You Solve This?', '#ff6b35'),
    isoDaysAgo(16),
    1
  );
  insertPlaylist.run(
    'PL_KOI_SATISFYING',
    'Koi Flow — Oddly Satisfying Gameplay',
    'Cozy ASMR water ripples, crisp tap SFX, and clean koi pond clear combos.',
    3,
    makeThumbSvgDataUri('Oddly Satisfying', '#2dd4bf'),
    isoDaysAgo(17),
    1
  );
  insertPlaylist.run(
    'PL_CARP_DEVLOG',
    'Koi Flow — Devlog & Feedback',
    'Community polls, difficulty feedback, and visual polish comparisons.',
    2,
    makeThumbSvgDataUri('Devlog & Feedback', '#60a5fa'),
    isoDaysAgo(18),
    0
  );

  const demoVideos = [
    {
      id: 'KF_SH_001',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Can You Untangle These Koi Before Time Runs Out? #shorts #puzzle',
      description: 'Level 18 gets crazy fast! Tap the koi in the right order to clear the pond. #shorts #carpflow #puzzlegame #mobilegame',
      tags: ['shorts', 'carp flow', 'puzzle game', 'mobile game', 'satisfying'],
      published_at: isoDaysAgo(13, 23),
      duration_sec: 28,
      views: 18450,
      likes: 1120,
      comments_count: 64,
      shares: 195,
      subscribers_gained: 142,
      us_views: 10885,
      us_avg_view_pct: 104.2,
      global_avg_view_pct: 89.4,
      us_subscribers_gained: 94,
      hook_note: 'Hook 3s đầu: chữ "98% fail level 18" + cú tap combo liên hoàn'
    },
    {
      id: 'KF_SH_002',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Oddly Satisfying Koi Pond Puzzle Combo! #shorts #satisfying',
      description: 'Wait for the golden koi chain reaction at 0:16! Built in Unity 3D. #shorts #oddlysatisfying #indiegame',
      tags: ['shorts', 'satisfying', 'koi', 'indie game', 'puzzle'],
      published_at: isoDaysAgo(11, 22),
      duration_sec: 24,
      views: 14920,
      likes: 980,
      comments_count: 48,
      shares: 162,
      subscribers_gained: 118,
      us_views: 8355,
      us_avg_view_pct: 108.5,
      global_avg_view_pct: 93.1,
      us_subscribers_gained: 76,
      hook_note: 'ASMR tiếng nước + không chèn nhạc nền ồn, loop mượt đầu-cuối'
    },
    {
      id: 'KF_SH_003',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Level 24 Nearly Broke My Brain (No Boosters!) #shorts',
      description: 'Testing Carp Flow hard mode with zero power-ups. Would you play this? #shorts #gaming #brainteaser',
      tags: ['shorts', 'brain teaser', 'carp flow', 'hard level', 'ios game'],
      published_at: isoDaysAgo(9, 23),
      duration_sec: 39,
      views: 9640,
      likes: 512,
      comments_count: 37,
      shares: 74,
      subscribers_gained: 61,
      us_views: 4916,
      us_avg_view_pct: 84.7,
      global_avg_view_pct: 76.2,
      us_subscribers_gained: 36,
      hook_note: 'Gameplay hơi dài (39s), nhịp giữa bị chững ở giây 18-26'
    },
    {
      id: 'KF_SH_004',
      playlist_id: 'PL_CARP_US_TEST',
      title: '1 Mistake = Instant Jam! Koi Traffic Puzzle #shorts',
      description: 'One wrong tap blocks the whole river! Try spotting the exit path first. #shorts #carpflow #puzzlegame',
      tags: ['shorts', 'traffic puzzle', 'carp flow', 'mobile puzzle'],
      published_at: isoDaysAgo(7, 23),
      duration_sec: 26,
      views: 11280,
      likes: 690,
      comments_count: 41,
      shares: 112,
      subscribers_gained: 84,
      us_views: 6430,
      us_avg_view_pct: 96.4,
      global_avg_view_pct: 85.0,
      us_subscribers_gained: 52,
      hook_note: 'Fail có chủ đích ở giây thứ 4 gây tò mò cho người xem US comment chỉ cách giải'
    },
    {
      id: 'KF_SH_005',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'New Water Ripple FX in Carp Flow — Cozy Mode #shorts #indiedev',
      description: 'Added soft lilypad reflections and splash physics. Thoughts? #shorts #cozygame #unity3d',
      tags: ['shorts', 'cozy game', 'indie dev', 'unity3d', 'carp flow'],
      published_at: isoDaysAgo(5, 22),
      duration_sec: 22,
      views: 5410,
      likes: 340,
      comments_count: 26,
      shares: 45,
      subscribers_gained: 39,
      us_views: 2597,
      us_avg_view_pct: 88.1,
      global_avg_view_pct: 81.3,
      us_subscribers_gained: 21,
      hook_note: 'Visual đẹp nhưng thiếu câu hỏi/thử thách ở 2 giây đầu'
    },
    {
      id: 'KF_SH_006',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Why Is Level 31 So Addicting?! Watch Till End #shorts',
      description: 'Clear 42 koi in 25 seconds! Drop a comment if you want early Android/iOS beta access. #shorts #carpflow',
      tags: ['shorts', 'addicting game', 'carp flow', 'mobile gaming'],
      published_at: isoDaysAgo(3, 23),
      duration_sec: 31,
      views: 6890,
      likes: 438,
      comments_count: 34,
      shares: 68,
      subscribers_gained: 55,
      us_views: 3996,
      us_avg_view_pct: 92.8,
      global_avg_view_pct: 83.4,
      us_subscribers_gained: 35,
      hook_note: 'CTA xin beta tester ở cuối video kéo được khá nhiều comment hỏi link tải'
    },
    {
      id: 'KF_SH_007',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Speedrun Clearing a Giant Koi Tangled Knot! #shorts #gaming',
      description: 'Pure flow state gameplay — zero ads, clean taps. #shorts #speedrun #puzzle',
      tags: ['shorts', 'speedrun', 'puzzle', 'carp flow'],
      published_at: isoDaysAgo(2, 23),
      duration_sec: 27,
      views: 4120,
      likes: 274,
      comments_count: 19,
      shares: 41,
      subscribers_gained: 31,
      us_views: 2472,
      us_avg_view_pct: 94.5,
      global_avg_view_pct: 86.1,
      us_subscribers_gained: 20,
      hook_note: 'Góc camera zoom cận hơn giúp nhìn rõ trên màn hình điện thoại'
    },
    {
      id: 'KF_SH_008',
      playlist_id: 'PL_CARP_US_TEST',
      title: 'Which Koi Moves First? Test Your IQ! #shorts #puzzle',
      description: '90% tap the red koi first — big mistake! Wait for the solution at 0:18. #shorts #iqtest #carpflow',
      tags: ['shorts', 'iq test', 'puzzle', 'carp flow', 'shortsgaming'],
      published_at: isoDaysAgo(1, 23),
      duration_sec: 25,
      views: 3150,
      likes: 215,
      comments_count: 22,
      shares: 34,
      subscribers_gained: 26,
      us_views: 1953,
      us_avg_view_pct: 99.1,
      global_avg_view_pct: 90.2,
      us_subscribers_gained: 18,
      hook_note: 'Thumbnail/chữ "Which Koi Moves First?" giữ chân 3s đầu rất tốt'
    },
    {
      id: 'KF_DV_001',
      playlist_id: 'PL_CARP_DEVLOG',
      title: 'Before vs After: Carp Flow Pond Lighting Upgrade #shorts #gamedev',
      description: 'Comparing old flat lighting vs new stylized water shader in Carp Flow.',
      tags: ['gamedev', 'unity', 'shader', 'shorts'],
      published_at: isoDaysAgo(15, 20),
      duration_sec: 34,
      views: 2450,
      likes: 162,
      comments_count: 14,
      shares: 19,
      subscribers_gained: 15,
      us_views: 833,
      us_avg_view_pct: 73.2,
      global_avg_view_pct: 70.4,
      us_subscribers_gained: 6,
      hook_note: 'Khán giả devlog đa số là dev (tỷ lệ US thấp hơn nhóm puzzle gamer)'
    },
    {
      id: 'KF_DV_002',
      playlist_id: 'PL_CARP_DEVLOG',
      title: 'How I Designed the Splash SFX for Carp Flow #shorts #sounddesign',
      description: 'Layering water drops and wooden marimba clicks for crisp tap feedback.',
      tags: ['sounddesign', 'indiedev', 'shorts'],
      published_at: isoDaysAgo(12, 20),
      duration_sec: 29,
      views: 1890,
      likes: 138,
      comments_count: 11,
      shares: 15,
      subscribers_gained: 12,
      us_views: 680,
      us_avg_view_pct: 78.5,
      global_avg_view_pct: 74.0,
      us_subscribers_gained: 5,
      hook_note: 'Âm thanh marimba được khen nhiều'
    }
  ];

  const insertVideo = db.prepare(`
    INSERT INTO videos (
      id, mode, playlist_id, title, description, tags, published_at, privacy_status,
      duration_sec, is_short, thumbnail_url, views, likes, comments_count, shares,
      subscribers_gained, us_views, us_watch_time_min, us_avg_view_duration_sec,
      us_avg_view_pct, global_watch_time_min, global_avg_view_duration_sec,
      global_avg_view_pct, us_subscribers_gained, hook_note, updated_at
    ) VALUES (?, 'demo', ?, ?, ?, ?, ?, 'public', ?, 1, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `);

  const insertCountry = db.prepare(`
    INSERT INTO video_country_metrics (
      mode, video_id, country_code, views, watch_time_min,
      avg_view_duration_sec, avg_view_pct, likes, shares, subscribers_gained
    ) VALUES ('demo', ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `);

  const insertTraffic = db.prepare(`
    INSERT INTO video_traffic_metrics (mode, video_id, traffic_source, views, watch_time_min)
    VALUES ('demo', ?, ?, ?, ?)
  `);

  const otherCountries = [
    { code: 'GB', share: 0.095, pctMult: 0.94 },
    { code: 'CA', share: 0.075, pctMult: 0.96 },
    { code: 'AU', share: 0.055, pctMult: 0.93 },
    { code: 'DE', share: 0.048, pctMult: 0.89 },
    { code: 'BR', share: 0.042, pctMult: 0.82 },
    { code: 'PH', share: 0.036, pctMult: 0.80 },
    { code: 'JP', share: 0.031, pctMult: 0.91 },
    { code: 'VN', share: 0.028, pctMult: 0.78 },
    { code: 'FR', share: 0.024, pctMult: 0.86 }
  ];

  const nowIso = new Date().toISOString();

  for (const v of demoVideos) {
    const usDur = Number(((v.duration_sec * v.us_avg_view_pct) / 100).toFixed(1));
    const globalDur = Number(((v.duration_sec * v.global_avg_view_pct) / 100).toFixed(1));
    const usWt = Number(((v.us_views * usDur) / 60).toFixed(1));
    const globalWt = Number(((v.views * globalDur) / 60).toFixed(1));

    insertVideo.run(
      v.id,
      v.playlist_id,
      v.title,
      v.description,
      JSON.stringify(v.tags),
      v.published_at,
      v.duration_sec,
      makeThumbSvgDataUri(v.title, v.playlist_id === 'PL_CARP_US_TEST' ? '#ff6b35' : '#2dd4bf'),
      v.views,
      v.likes,
      v.comments_count,
      v.shares,
      v.subscribers_gained,
      v.us_views,
      usWt,
      usDur,
      v.us_avg_view_pct,
      globalWt,
      globalDur,
      v.global_avg_view_pct,
      v.us_subscribers_gained,
      v.hook_note,
      nowIso
    );

    // US country row
    insertCountry.run(
      v.id,
      'US',
      v.us_views,
      usWt,
      usDur,
      v.us_avg_view_pct,
      Math.round(v.likes * (v.us_views / v.views) * 1.05),
      Math.round(v.shares * (v.us_views / v.views)),
      v.us_subscribers_gained
    );

    // Remaining non-US views distributed proportionally
    const remainingViews = Math.max(0, v.views - v.us_views);
    const totalOtherWeight = otherCountries.reduce((acc, c) => acc + c.share, 0);
    for (const c of otherCountries) {
      const cViews = Math.round(remainingViews * (c.share / totalOtherWeight));
      const cPct = Number((v.global_avg_view_pct * c.pctMult).toFixed(1));
      const cDur = Number(((v.duration_sec * cPct) / 100).toFixed(1));
      const cWt = Number(((cViews * cDur) / 60).toFixed(1));
      insertCountry.run(
        v.id,
        c.code,
        cViews,
        cWt,
        cDur,
        cPct,
        Math.round(v.likes * (cViews / v.views)),
        Math.round(v.shares * (cViews / v.views)),
        Math.round(v.subscribers_gained * (cViews / v.views))
      );
    }

    // Traffic sources
    const trafficSplit = [
      { src: 'SHORTS', ratio: 0.78 },
      { src: 'BROWSE', ratio: 0.09 },
      { src: 'YT_SEARCH', ratio: 0.05 },
      { src: 'SUGGESTED', ratio: 0.04 },
      { src: 'CHANNEL', ratio: 0.025 },
      { src: 'EXT_URL', ratio: 0.015 }
    ];
    for (const ts of trafficSplit) {
      insertTraffic.run(
        v.id,
        ts.src,
        Math.round(v.views * ts.ratio),
        Number((globalWt * ts.ratio).toFixed(1))
      );
    }
  }

  // 14 days of daily snapshots
  const insertDaily = db.prepare(`
    INSERT INTO daily_snapshots (
      mode, date, views, us_views, watch_time_min, us_watch_time_min,
      avg_view_pct, us_avg_view_pct, subscribers_gained
    ) VALUES ('demo', ?, ?, ?, ?, ?, ?, ?, ?)
  `);

  const dailyCurve = [
    [13, 1850, 740, 81.2, 88.4, 14],
    [12, 2410, 1080, 83.0, 91.2, 19],
    [11, 4620, 2380, 86.5, 96.8, 38],
    [10, 5890, 3190, 88.1, 101.4, 49],
    [9, 5120, 2760, 84.4, 94.0, 41],
    [8, 6340, 3490, 85.2, 95.3, 52],
    [7, 7480, 4260, 87.3, 97.6, 63],
    [6, 6910, 3940, 86.0, 95.8, 56],
    [5, 5830, 3210, 84.9, 93.4, 44],
    [4, 6420, 3660, 87.1, 96.2, 51],
    [3, 7250, 4210, 88.6, 98.5, 62],
    [2, 7910, 4670, 89.2, 99.7, 68],
    [1, 8640, 5180, 90.4, 101.1, 74],
    [0, 5490, 3350, 91.0, 102.3, 48]
  ];

  for (const [daysAgo, views, usViews, gPct, usPct, subs] of dailyCurve) {
    const wt = Number(((views * 24.5) / 60).toFixed(1));
    const usWt = Number(((usViews * 26.8) / 60).toFixed(1));
    insertDaily.run(dateOnlyDaysAgo(daysAgo), views, usViews, wt, usWt, gPct, usPct, subs);
  }

  // Realistic comments
  const demoComments = [
    ['CM_01', 'KF_SH_001', '@TylerPlaysUS', 'Wait this actually looks super clean! What is the game called on App Store?', 42, isoDaysAgo(12), 'question', 'download', 'Rất nhiều user US hỏi tên game trên App Store — cần ghim comment link/tên game', 0],
    ['CM_02', 'KF_SH_001', '@MadiKoi', 'The water splash + marimba click sound is 10/10 ASMR, please keep ads minimal!', 31, isoDaysAgo(12), 'positive', 'sound', 'User US đánh giá cao âm thanh tối giản & ghét spam ads', 1],
    ['CM_03', 'KF_SH_001', '@BrandonG_99', 'Level 18 looks impossible until you move the orange koi first lol', 19, isoDaysAgo(11), 'positive', 'gameplay', '', 1],
    ['CM_04', 'KF_SH_002', '@cozy_gamer_la', 'This is way prettier than those generic bus/arrow jam games. Love the koi theme!', 54, isoDaysAgo(10), 'positive', 'visuals', 'Điểm khác biệt ăn tiền ở thị trường US: art hồ cá Koi cozy hơn game arrow jam thường', 1],
    ['CM_05', 'KF_SH_002', '@KevInSeattle', 'Is this playable offline on flights? Would definitely download.', 27, isoDaysAgo(10), 'question', 'download', 'Nhắc tính năng chơi offline trong mô tả store', 0],
    ['CM_06', 'KF_SH_003', '@SarahM_Games', 'A bit too hard when two blue fish overlap, hard to tell which direction they face.', 15, isoDaysAgo(8), 'suggestion', 'visuals', 'Góp ý UX quan trọng: phân biệt hướng đầu cá khi 2 con trùng màu xếp sát nhau', 0],
    ['CM_07', 'KF_SH_003', '@Jake_NYC', '30 seconds into the clip and the timer stresses me out haha, prefer a chill mode too.', 11, isoDaysAgo(8), 'suggestion', 'difficulty', 'Cân nhắc thêm Zen/Chill mode không tính giờ cho tệp cozy US', 0],
    ['CM_08', 'KF_SH_004', '@NoahTaps', 'Bro tapped the blocked one on purpose and it worked for engagement 😂', 24, isoDaysAgo(6), 'neutral', 'gameplay', '', 1],
    ['CM_09', 'KF_SH_004', '@emily.puzzles', 'Please tell me there is an Android beta link! Looks so satisfying.', 33, isoDaysAgo(6), 'question', 'download', '', 0],
    ['CM_10', 'KF_SH_004', '@CrispFrame', 'Notice at 0:11 the tail clipped slightly through the rock border.', 8, isoDaysAgo(5), 'negative', 'bug', 'Kiểm tra collider/spline ở góc bo đá trong level giao thông hẹp', 0],
    ['CM_11', 'KF_SH_005', '@LilyPadVibes', 'The ripples are gorgeous! Maybe add tiny cherry blossom petals floating on top?', 22, isoDaysAgo(4), 'suggestion', 'visuals', 'Ý tưởng visual hay cho bản seasonal/theme', 0],
    ['CM_12', 'KF_SH_006', '@AustinDevFan', 'I want early Android beta access! Cleanest UI I have seen in a puzzle game this month.', 29, isoDaysAgo(3), 'positive', 'praise', '', 1],
    ['CM_13', 'KF_SH_006', '@Mason_TX', 'Hopefully no forced 30s ad after every single level like other mobile games.', 38, isoDaysAgo(2), 'negative', 'gameplay', 'Pain point lớn nhất của gamer US với hyper-casual/hybrid puzzle', 0],
    ['CM_14', 'KF_SH_007', '@ChloeStreams', 'Zoomed-in angle makes it SO much easier to watch on phone!', 17, isoDaysAgo(2), 'positive', 'visuals', 'Xác nhận góc quay zoom gần hiệu quả trên Shorts', 1],
    ['CM_15', 'KF_SH_008', '@EthanLogic', 'Yellow -> Green -> Red! Solved before the reveal 🔥', 26, isoDaysAgo(1), 'positive', 'gameplay', '', 1],
    ['CM_16', 'KF_SH_008', '@MinhKoiVN', 'Nhìn mượt thật sự, âm thanh chạm cá nghe rất đã tai!', 9, isoDaysAgo(1), 'positive', 'sound', '', 1],
    ['CM_17', 'KF_DV_001', '@UnityShaderGuy', 'Huge improvement on the specular water reflections.', 14, isoDaysAgo(14), 'positive', 'visuals', '', 1],
    ['CM_18', 'KF_DV_002', '@AudioNerd_UK', 'Marimba + water transient combo fits the koi aesthetic perfectly.', 12, isoDaysAgo(11), 'positive', 'sound', '', 1]
  ];

  const insertComment = db.prepare(`
    INSERT INTO comments (
      id, mode, video_id, author_name, text, like_count, published_at,
      sentiment, topic_tag, user_note, is_reviewed
    ) VALUES (?, 'demo', ?, ?, ?, ?, ?, ?, ?, ?, ?)
  `);

  for (const c of demoComments) {
    insertComment.run(...c);
  }

  // Pre-seed the 10-episode US test production series
  seedSeriesBlueprints(db, 'demo');
  seedDefaultInstagramReels(db, 'demo', { forceAddMissing: true });
}
