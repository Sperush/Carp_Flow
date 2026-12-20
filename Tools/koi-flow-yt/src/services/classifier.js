/**
 * Rule-based EN + VI comment classifier and US Market Fit scorer
 * tailored for YouTube Shorts testing of Carp Flow.
 */

const SENTIMENT_RULES = {
  question: [
    /\?/,
    /\b(what game|game name|is this on|app store|google play|play store|ios|android|download|link|beta|release|offline|when is|how to)\b/i,
    /\b(tên game|tải ở đâu|link tải|khi nào ra|chơi trên|có trên)\b/i
  ],
  negative: [
    /\b(bug|glitch|clip|clipped|lag|laggy|freeze|crash|broken|unplayable|annoying|boring|hate|bad|awful|terrible|forced ad|spam ad|too many ads|pay to win|p2w|rip off|ripoff)\b/i,
    /\b(lỗi|giật|lag|chán|quảng cáo nhiều|tệ|xấu|đơ)\b/i
  ],
  suggestion: [
    /\b(should|could|would be cool|maybe add|please add|suggest|prefer|need a|hard to tell|wish|better if|try adding|zen mode|chill mode|colorblind)\b/i,
    /\b(nên thêm|góp ý|giá như|cần cải thiện|nên làm|thêm chế độ)\b/i
  ],
  positive: [
    /\b(love|clean|satisfying|oddly satisfying|amazing|awesome|gorgeous|pretty|prettier|cozy|addicting|addictive|asmr|10\/10|fire|so good|super clean|smooth|relaxing|cute|fun|great|nice|best)\b/i,
    /\b(đẹp|mượt|hay|đã tai|cuốn|thư giãn|tuyệt|thích|xuất sắc|xịn)\b/i,
    /[🔥❤️😍👏✨💯]/u
  ]
};

const TOPIC_RULES = [
  {
    tag: 'download',
    patterns: [
      /\b(app store|google play|play store|ios|android|download|beta|link|release|name of the game|what game|what is the game|offline)\b/i,
      /\b(tải ở đâu|link tải|tên game|chơi thử|bản thử nghiệm)\b/i
    ]
  },
  {
    tag: 'bug',
    patterns: [
      /\b(bug|glitch|clip|clipped|overlap|stuck|freeze|crash|hitbox|collider|lag)\b/i,
      /\b(lỗi|kẹt|xuyên|giật|đơ)\b/i
    ]
  },
  {
    tag: 'sound',
    patterns: [
      /\b(sound|sfx|audio|asmr|splash|marimba|music|volume|click sound)\b/i,
      /\b(âm thanh|tiếng nước|nhạc|đã tai)\b/i
    ]
  },
  {
    tag: 'visuals',
    patterns: [
      /\b(visual|art|shader|water|ripple|lighting|pretty|prettier|gorgeous|cozy|color|colour|zoom|camera|reflection|lilypad|petal|animation)\b/i,
      /\b(đồ họa|màu sắc|nước|ánh sáng|góc quay|cá đẹp)\b/i
    ]
  },
  {
    tag: 'difficulty',
    patterns: [
      /\b(hard|impossible|easy|timer|stress|brain|iq|difficulty|level \d+|chill mode|zen mode)\b/i,
      /\b(khó|dễ|não|thời gian|căng)\b/i
    ]
  },
  {
    tag: 'gameplay',
    patterns: [
      /\b(gameplay|tap|move|order|puzzle|jam|mechanic|ads|ad |booster|power-up|powerup|flow|combo|play)\b/i,
      /\b(lối chơi|cơ chế|quảng cáo|màn chơi)\b/i
    ]
  },
  {
    tag: 'praise',
    patterns: [
      /\b(cleanest|10\/10|awesome|amazing|love this|best|great job|so good)\b/i,
      /\b(quá đỉnh|tuyệt vời|xuất sắc)\b/i
    ]
  }
];

export function classifyComment(text) {
  const content = String(text || '').trim();
  if (!content) {
    return { sentiment: 'neutral', topic_tag: 'other' };
  }

  let sentiment = 'neutral';
  if (SENTIMENT_RULES.negative.some((re) => re.test(content))) {
    sentiment = 'negative';
  } else if (SENTIMENT_RULES.suggestion.some((re) => re.test(content))) {
    sentiment = 'suggestion';
  } else if (SENTIMENT_RULES.question.some((re) => re.test(content))) {
    sentiment = 'question';
  } else if (SENTIMENT_RULES.positive.some((re) => re.test(content))) {
    sentiment = 'positive';
  }

  let topic_tag = 'other';
  for (const rule of TOPIC_RULES) {
    if (rule.patterns.some((re) => re.test(content))) {
      topic_tag = rule.tag;
      break;
    }
  }

  return { sentiment, topic_tag };
}

/**
 * Compute US Market Fit Score (0 - 100) for Shorts gameplay tests.
 * Benchmarks for mobile puzzle Shorts targeting US:
 * - US Share >= 35% -> strong organic US feed pull
 * - US Avg View % >= 85% -> strong Shorts retention/replayability
 * - Engagement Rate >= 6% -> strong curiosity/interaction
 * - Positive + Question(download) ratio >= 65% -> strong product appeal
 */
export function computeUsFitScore({
  totalViews = 0,
  usViews = 0,
  usAvgViewPct = 0,
  engagementRatePct = 0,
  commentStats = {}
}) {
  const usSharePct = totalViews > 0 ? (usViews / totalViews) * 100 : 0;

  // Sub-scores out of 100
  const shareScore = Math.min(100, Math.round((usSharePct / 45) * 100));
  const retentionScore = Math.min(100, Math.round((usAvgViewPct / 100) * 100));
  const engagementScore = Math.min(100, Math.round((engagementRatePct / 7.5) * 100));

  const totalComments = Number(commentStats.total || 0);
  const positiveOrIntent = Number(commentStats.positive || 0) + Number(commentStats.question || 0);
  const positiveRatioPct = totalComments > 0 ? (positiveOrIntent / totalComments) * 100 : 70;
  const sentimentScore = Math.min(100, Math.round((positiveRatioPct / 80) * 100));

  const score = Math.round(
    shareScore * 0.30 +
    retentionScore * 0.35 +
    engagementScore * 0.20 +
    sentimentScore * 0.15
  );

  let tier = 'needs_tuning';
  let verdict = 'Chưa đủ tín hiệu US — cần chỉnh lại Hook 3 giây đầu và thời gian đăng giờ vàng US.';
  if (totalViews < 500) {
    tier = 'early';
    verdict = 'Dữ liệu còn sớm (< 500 views). Tiếp tục đăng đều 5–10 Shorts vào khung giờ US trước khi kết luận.';
  } else if (score >= 80) {
    tier = 'strong_fit';
    verdict = 'Tín hiệu RẤT TỐT tại thị trường US! Tỷ lệ giữ chân & tương tác cho thấy concept Carp Flow hợp gu người chơi US.';
  } else if (score >= 60) {
    tier = 'promising';
    verdict = 'Khả quan tại US. Concept đã thu hút được người xem US, hãy tối ưu thêm hook 3s đầu và giảm nhịp chết giữa video.';
  }

  const recommendations = [];
  if (usSharePct < 30) {
    recommendations.push('Tỷ lệ view từ US đang dưới 30%: dùng tiêu đề/text overlay hoàn toàn bằng tiếng Anh tự nhiên, chọn #shorts #puzzlegame, và đăng lúc 05:00–09:00 sáng giờ VN (17:00–21:00 EST).');
  } else {
    recommendations.push(`Tỷ lệ traffic US đạt ${usSharePct.toFixed(1)}% (đạt ngưỡng tốt >= 30%). Tiếp tục giữ ngôn ngữ & hashtag chuẩn US.`);
  }

  if (usAvgViewPct < 80) {
    recommendations.push(`Tỷ lệ xem trung bình tại US đang ${usAvgViewPct.toFixed(1)}% (< 80%): thử cắt video xuống 22–28 giây, zoom cận bàn chơi và thêm câu hỏi thử thách ở 2 giây đầu.`);
  } else {
    recommendations.push(`Tỷ lệ giữ chân US đạt ${usAvgViewPct.toFixed(1)}% (>= 80%): người xem US xem hết hoặc xem lặp lại tốt.`);
  }

  if (engagementRatePct < 5) {
    recommendations.push('Tỷ lệ tương tác (Like/Comment/Share) dưới 5%: thử tạo 1 tình huống "chọn sai con cá" hoặc hỏi người chơi "Which Koi moves first?" để kích thích bình luận.');
  } else {
    recommendations.push(`Tỷ lệ tương tác đạt ${engagementRatePct.toFixed(2)}% — thuật toán Shorts US dễ đẩy tiếp.`);
  }

  return {
    score,
    tier,
    verdict,
    recommendations,
    breakdown: {
      usSharePct: Number(usSharePct.toFixed(1)),
      shareScore,
      usAvgViewPct: Number(usAvgViewPct.toFixed(1)),
      retentionScore,
      engagementRatePct: Number(engagementRatePct.toFixed(2)),
      engagementScore,
      positiveRatioPct: Number(positiveRatioPct.toFixed(1)),
      sentimentScore
    }
  };
}

export function generateMarkdownReport({ mode, channel, playlistTitle, overview, usFit, comments }) {
  const { totals, countries, traffic, topVideos, commentStats } = overview;
  const nowStr = new Date().toISOString().slice(0, 16).replace('T', ' ');

  const lines = [
    `# Báo cáo Khảo sát Thị trường US — Koi Flow: Fish Loop Puzzle (${channel?.handle || '@Koi-Flow'})`,
    ``,
    `- **Ngày xuất:** ${nowStr} UTC`,
    `- **Chế độ dữ liệu:** ${mode === 'live' ? 'Live YouTube Data' : 'Demo Data (Mô phỏng)'}`,
    `- **Playlist lọc:** ${playlistTitle || 'Tất cả video'}`,
    `- **Điểm phù hợp thị trường US (US Fit Score):** **${usFit.score}/100**`,
    ``,
    `> **Kết luận nhanh:** ${usFit.verdict}`,
    ``,
    `## 1. Chỉ số Tổng quan (US vs Global)`,
    ``,
    `| Chỉ số | Toàn cầu (Global) | Mỹ (US) | Ghi chú |`,
    `|---|---:|---:|---|`,
    `| Tổng lượt xem (Views) | ${totals.views.toLocaleString('en-US')} | ${totals.us_views.toLocaleString('en-US')} | US chiếm **${totals.us_share_pct}%** |`,
    `| Thời gian xem (phút) | ${totals.global_watch_time_min.toLocaleString('en-US')} | ${totals.us_watch_time_min.toLocaleString('en-US')} | - |`,
    `| Giữ chân TB (% xem hết) | ${totals.global_avg_view_pct}% | ${totals.us_avg_view_pct}% | Shorts tốt thường >= 85% |`,
    `| Thời lượng xem TB (giây) | ${totals.global_avg_view_duration_sec}s | ${totals.us_avg_view_duration_sec}s | - |`,
    `| Lượt thích / Bình luận / Chia sẻ | ${totals.likes} / ${totals.comments_count} / ${totals.shares} | - | Tỷ lệ tương tác: **${totals.engagement_rate_pct}%** |`,
    `| Subscriber mới | +${totals.subscribers_gained} | +${totals.us_subscribers_gained} | - |`,
    ``,
    `## 2. Phân bổ theo Quốc gia (Top Countries)`,
    ``,
    `| Quốc gia | Views | % Tổng Views | Giữ chân TB | Watch time (phút) |`,
    `|---|---:|---:|---:|---:|`
  ];

  for (const c of countries.slice(0, 10)) {
    const share = totals.views > 0 ? ((c.views / totals.views) * 100).toFixed(1) : '0.0';
    lines.push(`| ${c.country_code} | ${Number(c.views).toLocaleString('en-US')} | ${share}% | ${c.avg_view_pct}% | ${c.watch_time_min} |`);
  }

  lines.push(
    ``,
    `## 3. Nguồn Traffic`,
    ``,
    `| Nguồn | Views | Watch time (phút) |`,
    `|---|---:|---:|`
  );
  for (const t of traffic) {
    lines.push(`| ${t.traffic_source} | ${Number(t.views).toLocaleString('en-US')} | ${t.watch_time_min} |`);
  }

  lines.push(
    ``,
    `## 4. Top Shorts Hiệu quả nhất tại US`,
    ``,
    `| Tiêu đề | US Views | US % | Giữ chân US | Ghi chú Hook |`,
    `|---|---:|---:|---:|---|`
  );
  for (const v of topVideos) {
    const vUsShare = v.views > 0 ? ((v.us_views / v.views) * 100).toFixed(1) : '0.0';
    lines.push(`| ${v.title.replace(/\|/g, '/')} | ${Number(v.us_views).toLocaleString('en-US')} | ${vUsShare}% | ${v.us_avg_view_pct}% | ${(v.hook_note || '-').replace(/\|/g, '/')} |`);
  }

  lines.push(
    ``,
    `## 5. Tổng hợp Ý kiến Cộng đồng (${commentStats.total || 0} bình luận)`,
    ``,
    `- Tích cực (Positive): **${commentStats.positive || 0}**`,
    `- Hỏi tải game / Link (Question): **${commentStats.question || 0}**`,
    `- Góp ý cải thiện (Suggestion): **${commentStats.suggestion || 0}**`,
    `- Phàn nàn / Báo lỗi (Negative): **${commentStats.negative || 0}**`,
    `- Trung lập (Neutral): **${commentStats.neutral || 0}**`,
    ``
  );

  const highlightComments = (comments || []).slice(0, 12);
  if (highlightComments.length > 0) {
    lines.push(`### Bình luận tiêu biểu`, ``);
    for (const c of highlightComments) {
      const note = c.user_note ? ` _(Ghi chú dev: ${c.user_note})_` : '';
      lines.push(`- **[${c.sentiment}/${c.topic_tag}]** ${c.author_name} (${c.like_count} likes): "${c.text}"${note}`);
    }
    lines.push(``);
  }

  lines.push(
    `## 6. Đề xuất Hành động Tiếp theo`,
    ``
  );
  for (const rec of usFit.recommendations) {
    lines.push(`- ${rec}`);
  }

  return lines.join('\n');
}
