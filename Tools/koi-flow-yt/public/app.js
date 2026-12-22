const state = {
  status: null,
  playlists: [],
  overview: null,
  videos: [],
  comments: [],
  uploads: [],
  selectedPlaylistId: 'all',
  selectedDays: 28,
  activeTab: 'overview',
  charts: {
    daily: null,
    countries: null,
    traffic: null,
    igCompareViews: null,
    igCompareEngage: null,
    marketsCompare: null
  },
  queueFilter: 'all',
  queuePlaylistFilter: 'all',
  uploadPollTimer: null,
  igFilter: 'all',
  igStatus: null,
  igReels: [],
  igSummary: null,
  igYoutubeComp: null,
  igLocalOutputs: [],
  igPollTimer: null,
  marketFilter: 'all',
  marketsData: null,
  marketPollTimer: null
};

const IG_PRESETS = {
  failbait: {
    title: '99% Fail Level 10! Can YOU Beat This Pond?',
    caption: '99% of players panic when the pond hits 12/12 on Level 10 😱🐟\nTap the right koi before the pond overflows — can you beat it?\n\nComment "PLAY" if you want early access to Koi Flow! 👇',
    hashtags: '#reels #puzzlegame #mobilegame #koiflow #braingame #indiegame #satisfying #gaming',
    hook_note: 'Fail-bait Lv10 Super Hard + Mascot ôm đầu cảnh báo tràn hồ'
  },
  satisfying: {
    title: "Don't Fill the Pond! 12/12 Panic → COMBO x34!",
    caption: "12/12 FULL pond... wait for that insane COMBO x34 comeback! 🐉🔥\nWould you have survived this clutch?\n\nFollow @koiflow for daily satisfying fish puzzles!",
    hashtags: '#reels #oddlysatisfying #puzzlegame #mobilegaming #koiflow #dragonkoi #indiegamedev',
    hook_note: 'Clutch comeback 12/12 → COMBO x34 + MascotDragon hoảng sợ'
  },
  mythic: {
    title: 'Feed Your Koi & Unlock Mythic Fish! (LV.5 MAX)',
    caption: 'Feed your koi, level up to LV.5 MAX, and unlock mythic fish for your pond! ✨🐟\nWhich koi design is your favorite? Drop a comment! 👇',
    hashtags: '#reels #cozygame #koifish #mobilegame #indiegame #koiflow #relaxinggames',
    hook_note: 'Home → Feed → chuyển cảnh ánh sáng → Collection LV.5 MAX'
  }
};

async function copyTextToClipboard(text) {
  const value = String(text || '');
  if (navigator.clipboard?.writeText) {
    try {
      await navigator.clipboard.writeText(value);
      return;
    } catch {
      // fall through to textarea fallback
    }
  }
  const ta = document.createElement('textarea');
  ta.value = value;
  ta.style.position = 'fixed';
  ta.style.opacity = '0';
  document.body.appendChild(ta);
  ta.select();
  document.execCommand('copy');
  ta.remove();
}

const PRESETS = {
  challenge: {
    title: "Don't Fill the Pond! Can You Clear This? #shorts #puzzle",
    description: 'Every koi you release swims into the circular Donut Pond! Fill the pond with non-matching colors and it overflows. Spot the right lane order? Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #fishloop #puzzlegame #mobilegaming',
    tags: 'shorts, koi flow, fish loop puzzle, puzzle game, pond puzzle, mobile game, brain teaser',
    hook_note: 'Hook 3s đầu: cảnh hồ Donut Pond gần đầy + bấm đúng làn giải cứu vào Cổng Đền'
  },
  satisfying: {
    title: 'Oddly Satisfying Koi Loop & Temple Gate (ASMR) #shorts',
    description: 'Turn sound ON 🔊 Watch koi glide around the Donut Pond and slip smoothly into the Temple Gate in Koi Flow: Fish Loop Puzzle! #shorts #oddlysatisfying #cozygame #koiflow #asmr',
    tags: 'shorts, oddly satisfying, cozy game, asmr, koi flow, fish loop puzzle, temple gate',
    hook_note: 'Tắt BGM hoàn toàn, giữ tiếng nước + tiếng cá chui vào Cổng Đền'
  },
  beta: {
    title: 'Would You Play Koi Flow on iOS / Android? #shorts #indiegame',
    description: 'Early look at Koi Flow: Fish Loop Puzzle! Release koi into the loop, unlock Bamboo gates & rescue full ponds with Dragon Storm. Comment "KOI" for iOS/Android beta! #shorts #koiflow #indiedev #mobilegame',
    tags: 'shorts, indie game, beta test, koi flow, fish loop puzzle, mobile puzzle, ios game',
    hook_note: 'Tổng hợp Donut Pond + Bamboo Lock + Dragon Storm + CTA comment "KOI"'
  }
};

function esc(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function fmtNum(n) {
  return Number(n || 0).toLocaleString('en-US');
}

function fmtSec(sec) {
  const s = Math.round(Number(sec || 0));
  const m = Math.floor(s / 60);
  const rem = s % 60;
  return m > 0 ? `${m}m ${rem}s` : `${rem}s`;
}

function fmtBytes(bytes) {
  const b = Number(bytes || 0);
  if (b <= 0) return '0 MB';
  return `${(b / (1024 * 1024)).toFixed(1)} MB`;
}

function showToast(msg, isError = false) {
  const el = document.createElement('div');
  el.className = `toast ${isError ? 'error' : ''}`;
  el.textContent = msg;
  document.getElementById('toastContainer').appendChild(el);
  setTimeout(() => el.remove(), 4200);
}

async function api(url, options = {}) {
  const res = await fetch(url, options);
  const contentType = res.headers.get('content-type') || '';
  const data = contentType.includes('application/json') ? await res.json() : await res.text();
  if (!res.ok) {
    throw new Error(data?.error || `HTTP ${res.status}`);
  }
  return data;
}

function switchTab(tabName) {
  state.activeTab = tabName;
  document.querySelectorAll('.nav-tab').forEach((btn) => {
    btn.classList.toggle('active', btn.dataset.tab === tabName);
  });
  document.querySelectorAll('.tab-panel').forEach((panel) => {
    panel.classList.toggle('active', panel.id === `tab-${tabName}`);
  });
  if (tabName === 'report') {
    loadReportPreview();
  }
  if (tabName === 'instagram') {
    loadInstagramTab();
  }
  if (tabName === 'markets') {
    loadMarketsTab();
  }
}

async function refreshAll() {
  await loadStatus();
  await loadPlaylists();
  await Promise.all([
    loadOverview(),
    loadVideos(),
    loadComments(),
    loadUploads(),
    loadInstagramTab(),
    loadMarketsTab()
  ]);
  if (state.activeTab === 'report') {
    await loadReportPreview();
  }
}

async function loadStatus() {
  const status = await api('/api/status');
  state.status = status;

  const isLive = status.mode === 'live';
  document.getElementById('btnModeDemo').classList.toggle('active', !isLive);
  document.getElementById('btnModeLive').classList.toggle('active', isLive);

  const banner = document.getElementById('modeBanner');
  banner.className = `mode-banner ${isLive ? 'live' : 'demo'}`;
  document.getElementById('modeBannerText').innerHTML = isLive
    ? (status.auth.isConnected
      ? `Đang dùng <strong>Live Mode</strong> — đã kết nối kênh <strong>${esc(status.channel?.handle || '@Koi-Flow')}</strong>.`
      : `Đang ở <strong>Live Mode</strong> nhưng chưa đăng nhập Google OAuth. Vào tab <strong>6. Cài đặt & Kết nối</strong> để kết nối kênh thật.`)
    : `Đang xem dữ liệu mô phỏng (<strong>Demo Mode</strong>) cho @Koi-Flow. Bạn có thể thử toàn bộ giao diện hoặc chuyển sang Live Mode ở tab Cài đặt.`;

  const link = document.getElementById('channelLink');
  link.href = status.channel?.url || 'https://www.youtube.com/@Koi-Flow';
  link.textContent = status.channel?.handle || '@Koi-Flow';

  const subs = fmtNum(status.channel?.subscriberCount || 0);
  const views = fmtNum(status.channel?.viewCount || 0);
  document.getElementById('channelStats').textContent = `• ${subs} subs • ${views} views kênh`;

  document.getElementById('lastSyncText').textContent = status.lastSyncAt
    ? `Đồng bộ gần nhất: ${new Date(status.lastSyncAt).toLocaleString('vi-VN')}`
    : 'Chưa đồng bộ lần nào';

  renderAuthSettings(status);
}

async function loadPlaylists() {
  const data = await api('/api/playlists');
  state.playlists = data.items || [];

  const filterSelect = document.getElementById('globalPlaylistFilter');
  const upPlaylistSelect = document.getElementById('upPlaylist');

  const prevGlobal = state.selectedPlaylistId;
  filterSelect.innerHTML = `<option value="all">Tất cả Playlist (${state.playlists.length})</option>` +
    state.playlists.map((p) => `<option value="${esc(p.id)}">${esc(p.title)}</option>`).join('');
  filterSelect.value = state.playlists.some((p) => p.id === prevGlobal) ? prevGlobal : 'all';
  state.selectedPlaylistId = filterSelect.value;

  const prevUp = upPlaylistSelect.value;
  upPlaylistSelect.innerHTML = `<option value="">-- Không gắn Playlist --</option>` +
    state.playlists.map((p) => `<option value="${esc(p.id)}">${esc(p.title)}</option>`).join('');
  if (state.playlists.some((p) => p.id === prevUp)) {
    upPlaylistSelect.value = prevUp;
  } else if (state.playlists.length > 0) {
    upPlaylistSelect.value = state.playlists[0].id;
  }

  renderPlaylistStrip();
}

function renderPlaylistStrip() {
  const strip = document.getElementById('playlistStrip');
  if (!state.playlists.length) {
    strip.innerHTML = `<div class="muted">Chưa có Playlist nào. Hãy bấm "+ Tạo Playlist mới" hoặc Đồng bộ từ YouTube.</div>`;
    return;
  }
  strip.innerHTML = state.playlists.map((p) => `
    <div class="playlist-card ${state.selectedPlaylistId === p.id ? 'active' : ''}" data-pl-id="${esc(p.id)}">
      <div class="playlist-title">${esc(p.title)}</div>
      <div class="playlist-stats">
        <span>🎬 ${Number(p.synced_videos ?? p.item_count ?? 0)} videos</span>
        <span>🇺🇸 ${fmtNum(p.us_views || 0)} US views</span>
        <span>🌍 ${fmtNum(p.total_views || 0)} tổng</span>
      </div>
      <div class="playlist-stats" style="margin-top:6px;justify-content:space-between;align-items:center;">
        <span>📋 Tiến trình: ${p.queue_uploaded || 0}/${p.queue_total || 0} đã đăng</span>
        <div style="display:flex;gap:6px;align-items:center;">
          <button type="button" class="btn btn-xs btn-open-pl-pipeline" data-pl-pipeline="${esc(p.id)}">Mở tiến trình →</button>
          <button type="button" class="btn btn-danger btn-xs btn-del-pl" data-pl-del="${esc(p.id)}" data-pl-title="${esc(p.title)}">Xóa</button>
        </div>
      </div>
    </div>
  `).join('');

  strip.querySelectorAll('.btn-open-pl-pipeline').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      e.stopPropagation();
      state.queuePlaylistFilter = btn.dataset.plPipeline;
      switchTab('upload');
      loadUploads();
    });
  });

  strip.querySelectorAll('.btn-del-pl').forEach((btn) => {
    btn.addEventListener('click', async (e) => {
      e.stopPropagation();
      const id = btn.dataset.plDel;
      const title = btn.dataset.plTitle || id;
      const isLive = state.status?.mode === 'live';
      const ok = window.confirm(
        isLive
          ? `Xóa Playlist "${title}"?\n\nLưu ý: Playlist sẽ bị xóa cả trên YouTube @Koi-Flow lẫn trên web local (các video bên trong KHÔNG bị xóa).`
          : `Xóa Playlist "${title}" khỏi dữ liệu Demo?`
      );
      if (!ok) return;

      btn.disabled = true;
      try {
        const res = await api(`/api/playlists/${encodeURIComponent(id)}`, { method: 'DELETE' });
        if (state.selectedPlaylistId === id) {
          state.selectedPlaylistId = 'all';
        }
        if (state.queuePlaylistFilter === id) {
          state.queuePlaylistFilter = 'all';
        }
        await loadPlaylists();
        await Promise.all([loadOverview(), loadVideos(), loadUploads()]);
        showToast(
          res.alreadyDeletedOnYoutube
            ? 'Playlist đã bị xóa trên YouTube — đã đồng bộ gỡ khỏi web local.'
            : 'Đã xóa Playlist thành công!'
        );
      } catch (err) {
        showToast(`Lỗi xóa Playlist: ${err.message}`, true);
      } finally {
        btn.disabled = false;
      }
    });
  });

  strip.querySelectorAll('.playlist-card').forEach((card) => {
    card.addEventListener('click', () => {
      const id = card.dataset.plId;
      state.selectedPlaylistId = state.selectedPlaylistId === id ? 'all' : id;
      document.getElementById('globalPlaylistFilter').value = state.selectedPlaylistId;
      loadOverview();
      loadVideos();
      renderPlaylistStrip();
    });
  });
}

async function loadOverview() {
  const q = new URLSearchParams({
    playlistId: state.selectedPlaylistId,
    days: String(state.selectedDays)
  });
  const data = await api(`/api/overview?${q}`);
  state.overview = data;
  const { totals, usFit, countries, traffic, daily, topVideos } = data;

  document.getElementById('kpiTotalViews').textContent = fmtNum(totals.views);
  document.getElementById('kpiVideoCount').textContent = `${totals.short_count} Shorts / ${totals.video_count} Videos`;
  document.getElementById('kpiUsViews').textContent = fmtNum(totals.us_views);
  document.getElementById('kpiUsShare').textContent = `Chiếm ${totals.us_share_pct}% tổng traffic`;
  document.getElementById('kpiUsRetention').textContent = `${totals.us_avg_view_pct}%`;
  document.getElementById('kpiGlobalRetention').textContent = `Global: ${totals.global_avg_view_pct}% (${fmtSec(totals.us_avg_view_duration_sec)})`;
  document.getElementById('kpiEngagement').textContent = `${totals.engagement_rate_pct}%`;
  document.getElementById('kpiEngagementSub').textContent = `${fmtNum(totals.likes)} likes • ${fmtNum(totals.comments_count)} cmt • ${fmtNum(totals.shares)} shares`;
  document.getElementById('kpiUsScore').textContent = `${usFit.score}/100`;

  const tierMap = {
    strong_fit: 'Rất phù hợp US',
    promising: 'Khả quan tại US',
    needs_tuning: 'Cần tối ưu Hook',
    early: 'Dữ liệu còn mới'
  };
  document.getElementById('kpiUsTier').textContent = tierMap[usFit.tier] || '';
  document.getElementById('verdictText').textContent = usFit.verdict;

  renderOverviewCharts(daily, countries, traffic);
  renderTopVideosTable(topVideos);
  renderBenchmarks(usFit);
}

function renderOverviewCharts(daily, countries, traffic) {
  if (typeof Chart === 'undefined') return;
  Chart.defaults.color = '#9fb0c7';
  Chart.defaults.borderColor = 'rgba(255,255,255,0.08)';

  // Daily Trend
  if (state.charts.daily) state.charts.daily.destroy();
  const ctxDaily = document.getElementById('chartDailyTrend').getContext('2d');
  state.charts.daily = new Chart(ctxDaily, {
    type: 'line',
    data: {
      labels: daily.map((d) => d.date.slice(5)),
      datasets: [
        {
          label: 'Global Views',
          data: daily.map((d) => d.views),
          borderColor: '#60a5fa',
          backgroundColor: 'rgba(96, 165, 250, 0.12)',
          fill: true,
          tension: 0.35
        },
        {
          label: 'US Views',
          data: daily.map((d) => d.us_views),
          borderColor: '#ff6b35',
          backgroundColor: 'rgba(255, 107, 53, 0.18)',
          fill: true,
          tension: 0.35
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', intersect: false }
    }
  });

  // Countries
  if (state.charts.countries) state.charts.countries.destroy();
  const topCountries = countries.slice(0, 8);
  const ctxC = document.getElementById('chartCountries').getContext('2d');
  state.charts.countries = new Chart(ctxC, {
    type: 'bar',
    data: {
      labels: topCountries.map((c) => c.country_code),
      datasets: [
        {
          label: 'Views',
          data: topCountries.map((c) => c.views),
          backgroundColor: topCountries.map((c) => (c.country_code === 'US' ? '#ff6b35' : '#2dd4bf'))
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false } }
    }
  });

  // Traffic
  if (state.charts.traffic) state.charts.traffic.destroy();
  const ctxT = document.getElementById('chartTraffic').getContext('2d');
  state.charts.traffic = new Chart(ctxT, {
    type: 'doughnut',
    data: {
      labels: traffic.map((t) => t.traffic_source),
      datasets: [
        {
          data: traffic.map((t) => t.views),
          backgroundColor: ['#ff6b35', '#2dd4bf', '#60a5fa', '#fbbf24', '#a78bfa', '#f472b6']
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false
    }
  });
}

function renderTopVideosTable(topVideos) {
  const tbody = document.getElementById('topVideosBody');
  if (!topVideos.length) {
    tbody.innerHTML = `<tr><td colspan="7" class="muted">Chưa có video nào trong bộ lọc hiện tại.</td></tr>`;
    return;
  }
  tbody.innerHTML = topVideos.map((v) => {
    const share = v.views > 0 ? ((v.us_views / v.views) * 100).toFixed(1) : '0.0';
    return `
      <tr>
        <td>
          <div class="video-cell">
            ${v.thumbnail_url ? `<img class="video-thumb-sm" src="${esc(v.thumbnail_url)}" alt="" />` : ''}
            <button class="video-link-btn" data-video-id="${esc(v.id)}">${esc(v.title)}</button>
          </div>
        </td>
        <td class="num">${fmtNum(v.views)}</td>
        <td class="num"><strong>${fmtNum(v.us_views)}</strong></td>
        <td class="num">${share}%</td>
        <td class="num"><span class="pill ${v.us_avg_view_pct >= 85 ? 'pill-teal' : 'pill-yellow'}">${v.us_avg_view_pct}%</span></td>
        <td class="num">${v.global_avg_view_pct}%</td>
        <td class="muted">${esc(v.hook_note || '—')}</td>
      </tr>
    `;
  }).join('');

  tbody.querySelectorAll('[data-video-id]').forEach((btn) => {
    btn.addEventListener('click', () => openVideoModal(btn.dataset.videoId));
  });
}

async function loadVideos() {
  const q = new URLSearchParams({
    playlistId: state.selectedPlaylistId,
    search: document.getElementById('videoSearch').value,
    sort: document.getElementById('videoSort').value
  });
  const data = await api(`/api/videos?${q}`);
  state.videos = data.items || [];

  const tbody = document.getElementById('videosTableBody');
  if (!state.videos.length) {
    tbody.innerHTML = `<tr><td colspan="10" class="muted">Không tìm thấy video nào.</td></tr>`;
  } else {
    tbody.innerHTML = state.videos.map((v) => {
      const share = v.views > 0 ? ((v.us_views / v.views) * 100).toFixed(1) : '0.0';
      return `
        <tr>
          <td>
            <div class="video-cell">
              ${v.thumbnail_url ? `<img class="video-thumb-sm" src="${esc(v.thumbnail_url)}" alt="" />` : ''}
              <div>
                <button class="video-link-btn" data-video-id="${esc(v.id)}">${esc(v.title)}</button>
                <div class="muted" style="font-size:0.75rem">${v.is_short ? 'Short' : 'Video'} • ${esc(v.privacy_status)}</div>
              </div>
            </div>
          </td>
          <td class="muted">${esc(v.playlist_title || '—')}</td>
          <td class="num">${fmtSec(v.duration_sec)}</td>
          <td class="num">${fmtNum(v.views)}</td>
          <td class="num"><strong>${fmtNum(v.us_views)}</strong></td>
          <td class="num">${share}%</td>
          <td class="num">${v.us_avg_view_pct}%</td>
          <td class="num">${fmtNum(v.likes)} / ${fmtNum(v.comments_count)}</td>
          <td>
            <button class="hook-inline-btn" data-edit-hook="${esc(v.id)}" title="Bấm để sửa ghi chú hook">
              ${esc(v.hook_note || '+ Thêm ghi chú hook...')}
            </button>
          </td>
          <td>
            <button type="button" class="btn btn-danger btn-xs btn-del-vid" data-del-vid="${esc(v.id)}" data-del-title="${esc(v.title)}">Xóa</button>
          </td>
        </tr>
      `;
    }).join('');

    tbody.querySelectorAll('[data-video-id]').forEach((btn) => {
      btn.addEventListener('click', () => openVideoModal(btn.dataset.videoId));
    });
    tbody.querySelectorAll('[data-edit-hook]').forEach((btn) => {
      btn.addEventListener('click', async () => {
        const id = btn.dataset.editHook;
        const vid = state.videos.find((x) => x.id === id);
        const nextNote = window.prompt('Ghi chú thử nghiệm Hook / Gameplay cho video này:', vid?.hook_note || '');
        if (nextNote === null) return;
        await api(`/api/videos/${encodeURIComponent(id)}`, {
          method: 'PATCH',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ hook_note: nextNote })
        });
        showToast('Đã lưu ghi chú hook.');
        await loadVideos();
        await loadOverview();
      });
    });
    tbody.querySelectorAll('.btn-del-vid').forEach((btn) => {
      btn.addEventListener('click', async () => {
        const id = btn.dataset.delVid;
        const title = btn.dataset.delTitle || id;
        const isLive = state.status?.mode === 'live';
        const ok = window.confirm(
          isLive
            ? `Xóa vĩnh viễn video "${title}"?\n\nLưu ý: Video sẽ bị xóa cả trên YouTube @Koi-Flow lẫn trên web local (hành động trên YouTube không thể hoàn tác).`
            : `Xóa video "${title}" khỏi dữ liệu Demo?`
        );
        if (!ok) return;

        btn.disabled = true;
        try {
          const res = await api(`/api/videos/${encodeURIComponent(id)}`, { method: 'DELETE' });
          await loadPlaylists();
          await Promise.all([loadOverview(), loadVideos(), loadComments(), loadUploads()]);
          showToast(
            res.alreadyDeletedOnYoutube
              ? 'Video đã bị xóa trên YouTube — đã đồng bộ gỡ khỏi web local.'
              : 'Đã xóa video thành công!'
          );
        } catch (err) {
          showToast(`Lỗi xóa video: ${err.message}`, true);
        } finally {
          btn.disabled = false;
        }
      });
    });
  }

  // Update comment video filter dropdown
  const cmtSelect = document.getElementById('cmtVideoFilter');
  const prevCmt = cmtSelect.value;
  cmtSelect.innerHTML = `<option value="all">Tất cả Video (${state.videos.length})</option>` +
    state.videos.map((v) => `<option value="${esc(v.id)}">${esc(v.title.slice(0, 60))}</option>`).join('');
  if (state.videos.some((v) => v.id === prevCmt)) cmtSelect.value = prevCmt;
}

async function openVideoModal(videoId) {
  const v = await api(`/api/videos/${encodeURIComponent(videoId)}`);
  document.getElementById('videoModalTitle').textContent = v.title;
  const ytUrl = v.id.startsWith('KF_')
    ? 'https://www.youtube.com/@Koi-Flow'
    : `https://www.youtube.com/watch?v=${encodeURIComponent(v.id)}`;

  const countriesHtml = (v.countries || []).slice(0, 8).map((c) => `
    <tr>
      <td>${esc(c.country_code)}</td>
      <td class="num">${fmtNum(c.views)}</td>
      <td class="num">${c.avg_view_pct}%</td>
      <td class="num">${fmtSec(c.avg_view_duration_sec)}</td>
      <td class="num">${c.watch_time_min}m</td>
    </tr>
  `).join('') || '<tr><td colspan="5" class="muted">Chưa có dữ liệu quốc gia (cần 24-48h sau khi đăng).</td></tr>';

  const commentsHtml = (v.comments || []).map((c) => `
    <div class="comment-card">
      <div class="comment-top">
        <strong>${esc(c.author_name)}</strong>
        <span><span class="pill">${esc(c.sentiment)}</span> <span class="pill">${esc(c.topic_tag)}</span> • 👍 ${c.like_count}</span>
      </div>
      <div>${esc(c.text)}</div>
    </div>
  `).join('') || '<div class="muted">Chưa có bình luận nào.</div>';

  document.getElementById('videoModalBody').innerHTML = `
    <div class="toolbar" style="margin-bottom: 12px; justify-content: space-between;">
      <span class="muted">Thời lượng: ${fmtSec(v.duration_sec)} • Global: ${fmtNum(v.views)} views • US: ${fmtNum(v.us_views)} views</span>
      <a class="btn btn-sm" href="${ytUrl}" target="_blank" rel="noreferrer">Mở trên YouTube ↗</a>
    </div>
    <p class="muted" style="margin-top:0">${esc(v.description)}</p>
    <h4>Phân bổ theo Quốc gia</h4>
    <table class="data-table">
      <thead><tr><th>Quốc gia</th><th class="num">Views</th><th class="num">Giữ chân</th><th class="num">TB Xem</th><th class="num">Watch time</th></tr></thead>
      <tbody>${countriesHtml}</tbody>
    </table>
    <h4 style="margin-top:16px">Bình luận nổi bật (${v.comments?.length || 0})</h4>
    <div class="comments-list">${commentsHtml}</div>
  `;

  document.getElementById('videoModal').classList.remove('hidden');
}

async function loadComments() {
  const q = new URLSearchParams({
    videoId: document.getElementById('cmtVideoFilter').value,
    sentiment: document.getElementById('cmtSentimentFilter').value,
    topic: document.getElementById('cmtTopicFilter').value,
    search: document.getElementById('cmtSearch').value,
    onlyUnreviewed: document.getElementById('cmtOnlyUnreviewed').checked ? '1' : '0'
  });
  const data = await api(`/api/comments?${q}`);
  state.comments = data.items || [];

  const counts = { positive: 0, question: 0, suggestion: 0, negative: 0, neutral: 0 };
  for (const c of state.comments) {
    counts[c.sentiment] = (counts[c.sentiment] || 0) + 1;
  }

  document.getElementById('commentSummaryPills').innerHTML = `
    <span class="pill">Tổng: ${state.comments.length}</span>
    <span class="pill pill-green">Tích cực: ${counts.positive}</span>
    <span class="pill pill-blue">Hỏi tải / Link: ${counts.question}</span>
    <span class="pill pill-yellow">Góp ý: ${counts.suggestion}</span>
    <span class="pill pill-red">Lỗi / Phàn nàn: ${counts.negative}</span>
  `;

  const list = document.getElementById('commentsList');
  if (!state.comments.length) {
    list.innerHTML = `<div class="muted">Không có bình luận nào khớp bộ lọc.</div>`;
    return;
  }

  list.innerHTML = state.comments.map((c) => `
    <div class="comment-card" data-cid="${esc(c.id)}">
      <div class="comment-top">
        <div>
          <strong>${esc(c.author_name)}</strong>
          <span class="muted">• trên video <em>${esc((c.video_title || c.video_id).slice(0, 55))}</em></span>
        </div>
        <span class="muted">👍 ${c.like_count} • ${c.published_at ? new Date(c.published_at).toLocaleDateString('vi-VN') : ''}</span>
      </div>
      <div class="comment-text">${esc(c.text)}</div>
      <div class="comment-controls">
        <select class="select-input cmt-sent">
          ${['positive', 'question', 'suggestion', 'negative', 'neutral'].map((s) =>
            `<option value="${s}" ${c.sentiment === s ? 'selected' : ''}>${s}</option>`
          ).join('')}
        </select>
        <select class="select-input cmt-topic">
          ${['download', 'gameplay', 'visuals', 'sound', 'difficulty', 'bug', 'praise', 'other'].map((t) =>
            `<option value="${t}" ${c.topic_tag === t ? 'selected' : ''}>${t}</option>`
          ).join('')}
        </select>
        <input type="text" class="cmt-note" value="${esc(c.user_note || '')}" placeholder="Ghi chú cho team dev..." />
        <label class="checkbox-inline">
          <input type="checkbox" class="cmt-rev" ${c.is_reviewed ? 'checked' : ''} /> Đã duyệt
        </label>
        <button class="btn btn-xs btn-save-cmt">Lưu</button>
      </div>
    </div>
  `).join('');

  list.querySelectorAll('.comment-card').forEach((card) => {
    const cid = card.dataset.cid;
    const saveFn = async () => {
      await api(`/api/comments/${encodeURIComponent(cid)}`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          sentiment: card.querySelector('.cmt-sent').value,
          topic_tag: card.querySelector('.cmt-topic').value,
          user_note: card.querySelector('.cmt-note').value,
          is_reviewed: card.querySelector('.cmt-rev').checked
        })
      });
      showToast('Đã cập nhật phân loại bình luận.');
    };
    card.querySelector('.btn-save-cmt').addEventListener('click', saveFn);
    card.querySelector('.cmt-rev').addEventListener('change', saveFn);
  });
}

function renderPlaylistPipelineBoard() {
  const board = document.getElementById('playlistPipelineBoard');
  if (!board) return;

  const totalCount = state.uploads.length;
  const totalUploaded = state.uploads.filter((u) => u.status === 'uploaded').length;
  const totalWithFile = state.uploads.filter((u) => Boolean(u.video_filename || u.video_original_name)).length;
  const allPct = totalCount > 0 ? Math.round((totalUploaded / totalCount) * 100) : 0;

  const cards = [
    `
      <button type="button" class="pipeline-card ${state.queuePlaylistFilter === 'all' ? 'active' : ''}" data-qpl="all">
        <div class="pipeline-card-title">🗂️ Tất cả (${state.playlists.length} Playlist)</div>
        <div class="pipeline-card-meta">
          <span>Đã đăng: ${totalUploaded}/${totalCount}</span>
          <span>Có file: ${totalWithFile}/${totalCount}</span>
        </div>
        <div class="progress-track"><div class="progress-fill" style="width:${allPct}%"></div></div>
      </button>
    `
  ];

  for (const p of state.playlists) {
    const items = state.uploads.filter((u) => u.playlist_id === p.id);
    const up = items.filter((u) => u.status === 'uploaded').length;
    const ready = items.filter((u) => Boolean(u.video_filename || u.video_original_name)).length;
    const pct = items.length > 0 ? Math.round((up / items.length) * 100) : 0;

    cards.push(`
      <button type="button" class="pipeline-card ${state.queuePlaylistFilter === p.id ? 'active' : ''}" data-qpl="${esc(p.id)}">
        <div class="pipeline-card-title">${esc(p.title)}</div>
        <div class="pipeline-card-meta">
          <span>Đã đăng: ${up}/${items.length}</span>
          <span>Có file: ${ready}/${items.length}</span>
        </div>
        <div class="progress-track"><div class="progress-fill" style="width:${pct}%"></div></div>
      </button>
    `);
  }

  board.innerHTML = cards.join('');
  board.querySelectorAll('[data-qpl]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.queuePlaylistFilter = btn.dataset.qpl;
      loadUploads();
    });
  });
}

function renderQueueItemCard(item) {
  const hasVideoFile = Boolean(item.video_filename || item.video_original_name);
  const isLiveMode = state.status?.mode === 'live';

  const statusPill = {
    draft: hasVideoFile
      ? '<span class="pill pill-teal">Sẵn sàng Upload</span>'
      : '<span class="pill pill-yellow">Chưa chèn video</span>',
    uploading: `<span class="pill pill-orange">Đang upload ${item.upload_progress}%</span>`,
    uploaded: '<span class="pill pill-green">Đã lên YouTube</span>',
    failed: '<span class="pill pill-red">Lỗi upload</span>'
  }[item.status] || `<span class="pill">${esc(item.status)}</span>`;

  const studioUrl = item.youtube_video_id && !item.youtube_video_id.startsWith('KF_')
    ? `https://studio.youtube.com/video/${encodeURIComponent(item.youtube_video_id)}/edit`
    : 'https://studio.youtube.com/';

  const playlistOptions = `<option value="">-- Chọn Playlist --</option>` +
    state.playlists.map((p) =>
      `<option value="${esc(p.id)}" ${p.id === item.playlist_id ? 'selected' : ''}>${esc(p.title)}</option>`
    ).join('');

  const hasGuide = Boolean(item.recording_guide || item.ai_edit_prompt);

  return `
    <div class="queue-item" data-qid="${item.id}">
      <div class="queue-head">
        <div>
          <div class="queue-badges">
            ${item.episode_code ? `<span class="pill pill-orange">${esc(item.episode_code)}</span>` : ''}
            ${item.strategy_tag ? `<span class="pill pill-blue">${esc(item.strategy_tag)}</span>` : ''}
            ${item.schedule_hint ? `<span class="muted" style="font-size:0.75rem">⏰ ${esc(item.schedule_hint)}</span>` : ''}
          </div>
          <div class="queue-title">${esc(item.title)}</div>
        </div>
        ${statusPill}
      </div>

      <div class="queue-inline-row">
        <span>
          ${hasVideoFile
            ? `✅ <strong>${esc(item.video_original_name || item.video_filename)}</strong> (${fmtBytes(item.video_size_bytes)})`
            : `⚠️ <span class="muted">Chưa gắn file .mp4/.mov</span>`}
          ${item.thumbnail_filename ? ' • 🖼️ Đã có Thumbnail' : ''}
        </span>
      </div>

      <div class="queue-inline-row">
        <span class="muted">Playlist:</span>
        <select class="select-input q-playlist-select">${playlistOptions}</select>
        <span class="muted">• ${esc(item.privacy_status)} • ${esc(item.default_language || 'en')}</span>
      </div>

      ${item.status === 'uploading' || item.status === 'uploaded' ? `
        <div class="progress-track">
          <div class="progress-fill" style="width:${item.upload_progress}%"></div>
        </div>
      ` : ''}
      ${item.error_message ? `<div style="color:var(--yellow);font-size:0.8rem">${esc(item.error_message)}</div>` : ''}

      <div class="toolbar">
        <input type="file" class="q-video-input" accept="video/mp4,video/quicktime,video/webm,video/*" hidden />
        <input type="file" class="q-thumb-input" accept="image/png,image/jpeg,image/webp" hidden />
        ${item.status !== 'uploaded' ? `
          <button type="button" class="btn btn-secondary btn-xs btn-attach-vid">📁 ${hasVideoFile ? 'Đổi Video' : 'Chèn Video'}</button>
          <button type="button" class="btn btn-secondary btn-xs btn-attach-thumb">🖼️ Thumbnail</button>
        ` : ''}
        ${item.status === 'draft' || item.status === 'failed'
          ? `<button type="button" class="btn btn-primary btn-xs btn-pub-q" ${isLiveMode && !item.video_filename ? 'title="Hãy chèn file video trước khi upload"' : ''}>🚀 Upload lên YouTube</button>`
          : ''}
        ${item.status === 'uploaded'
          ? `<a class="btn btn-xs" href="${studioUrl}" target="_blank" rel="noreferrer">Mở YouTube Studio ↗</a>` : ''}
        <button type="button" class="btn btn-danger btn-xs btn-del-q">Xóa</button>
      </div>

      ${hasGuide ? `
        <details class="guide-drawer">
          <summary>🎬 Cách quay &amp; 🤖 Prompt AI Edit (Bấm để mở)</summary>
          ${item.recording_guide ? `
            <div class="guide-section">
              <div class="guide-section-head"><span>1. Cách quay trong Unity / Điện thoại</span></div>
              <pre class="guide-pre">${esc(item.recording_guide)}</pre>
            </div>
          ` : ''}
          ${item.ai_edit_prompt ? `
            <div class="guide-section">
              <div class="guide-section-head">
                <span>2. Prompt cho AI Edit Video (CapCut / Premiere / InVideo / Descript)</span>
                <button type="button" class="btn btn-xs btn-copy-prompt">📋 Copy Prompt</button>
              </div>
              <pre class="guide-pre q-ai-prompt">${esc(item.ai_edit_prompt)}</pre>
            </div>
          ` : ''}
          <div class="guide-section">
            <div class="guide-section-head"><span>3. Mô tả &amp; Tags đã cài sẵn</span></div>
            <pre class="guide-pre">${esc(item.description)}\n\nTags: ${esc((item.tags || []).join(', '))}</pre>
          </div>
        </details>
      ` : ''}
    </div>
  `;
}

async function loadUploads() {
  const data = await api('/api/uploads');
  state.uploads = data.items || [];

  if (state.queuePlaylistFilter !== 'all' && !state.playlists.some((p) => p.id === state.queuePlaylistFilter)) {
    state.queuePlaylistFilter = 'all';
  }
  renderPlaylistPipelineBoard();

  const filtered = state.uploads.filter((item) => {
    if (state.queuePlaylistFilter !== 'all' && item.playlist_id !== state.queuePlaylistFilter) {
      return false;
    }
    const hasFile = Boolean(item.video_filename || item.video_original_name);
    if (state.queueFilter === 'need_video') return item.status !== 'uploaded' && !hasFile;
    if (state.queueFilter === 'ready') return item.status !== 'uploaded' && hasFile;
    if (state.queueFilter === 'uploaded') return item.status === 'uploaded';
    return true;
  });

  document.getElementById('queueCountBadge').textContent = `${filtered.length}/${state.uploads.length} tập`;

  const container = document.getElementById('uploadQueueList');
  if (!filtered.length) {
    container.innerHTML = `<div class="muted">Không có tập nào khớp bộ lọc. Bấm <strong>✨ Nạp đủ 15 Tập (3 Playlist × 5)</strong> hoặc thêm ở form bên trái.</div>`;
    return;
  }

  let hasUploading = false;
  for (const item of filtered) {
    if (item.status === 'uploading') hasUploading = true;
  }

  if (state.queuePlaylistFilter === 'all') {
    const htmlParts = [];
    const seenIds = new Set();
    for (const p of state.playlists) {
      const groupItems = filtered.filter((it) => it.playlist_id === p.id);
      if (!groupItems.length) continue;
      const doneCnt = groupItems.filter((it) => it.status === 'uploaded').length;
      htmlParts.push(`
        <div class="playlist-group-header">
          <span>📂 ${esc(p.title)}</span>
          <span class="pill pill-teal">${doneCnt}/${groupItems.length} đã đăng</span>
        </div>
      `);
      for (const it of groupItems) {
        seenIds.add(it.id);
        htmlParts.push(renderQueueItemCard(it));
      }
    }
    const ungrouped = filtered.filter((it) => !seenIds.has(it.id));
    if (ungrouped.length) {
      htmlParts.push(`
        <div class="playlist-group-header">
          <span>📂 Khác / Chưa gắn Playlist</span>
          <span class="pill">${ungrouped.length} tập</span>
        </div>
      `);
      for (const it of ungrouped) htmlParts.push(renderQueueItemCard(it));
    }
    container.innerHTML = htmlParts.join('');
  } else {
    container.innerHTML = filtered.map(renderQueueItemCard).join('');
  }

  container.querySelectorAll('.queue-item').forEach((el) => {
    const id = el.dataset.qid;
    const item = state.uploads.find((x) => String(x.id) === String(id));

    const plSelect = el.querySelector('.q-playlist-select');
    if (plSelect) {
      plSelect.addEventListener('change', async () => {
        await api(`/api/uploads/${id}`, {
          method: 'PATCH',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ playlist_id: plSelect.value })
        });
        showToast('Đã cập nhật Playlist cho tập.');
        await loadPlaylists();
        await loadUploads();
      });
    }

    const vidInput = el.querySelector('.q-video-input');
    const vidBtn = el.querySelector('.btn-attach-vid');
    if (vidBtn && vidInput) {
      vidBtn.addEventListener('click', () => vidInput.click());
      vidInput.addEventListener('change', async () => {
        const file = vidInput.files?.[0];
        if (!file) return;
        vidBtn.disabled = true;
        vidBtn.textContent = '⏳ Đang lưu file...';
        try {
          const fd = new FormData();
          fd.append('video', file);
          await api(`/api/uploads/${id}/attach`, { method: 'POST', body: fd });
          showToast(`Đã chèn video "${file.name}" vào ${item?.episode_code || 'tập'}.`);
          await loadPlaylists();
          await loadUploads();
        } catch (err) {
          showToast(err.message, true);
          vidBtn.disabled = false;
          vidBtn.textContent = '📁 Chèn Video';
        }
      });
    }

    const thumbInput = el.querySelector('.q-thumb-input');
    const thumbBtn = el.querySelector('.btn-attach-thumb');
    if (thumbBtn && thumbInput) {
      thumbBtn.addEventListener('click', () => thumbInput.click());
      thumbInput.addEventListener('change', async () => {
        const file = thumbInput.files?.[0];
        if (!file) return;
        const fd = new FormData();
        fd.append('thumbnail', file);
        try {
          await api(`/api/uploads/${id}/attach`, { method: 'POST', body: fd });
          showToast(`Đã gắn thumbnail "${file.name}".`);
          await loadUploads();
        } catch (err) {
          showToast(err.message, true);
        }
      });
    }

    const copyBtn = el.querySelector('.btn-copy-prompt');
    if (copyBtn) {
      copyBtn.addEventListener('click', async () => {
        const txt = el.querySelector('.q-ai-prompt')?.textContent || '';
        await navigator.clipboard.writeText(txt);
        showToast(`Đã copy Prompt AI Edit (${item?.episode_code || 'Video'})!`);
      });
    }

    const pubBtn = el.querySelector('.btn-pub-q');
    if (pubBtn) {
      pubBtn.addEventListener('click', async () => {
        if (state.status?.mode === 'live' && !item?.video_filename) {
          showToast('Hãy bấm "Chèn Video" để chọn file .mp4/.mov trước khi Upload lên YouTube.', true);
          vidBtn?.click();
          return;
        }
        try {
          await api(`/api/uploads/${id}/publish`, { method: 'POST' });
          showToast('Đã bắt đầu tiến trình upload...');
          await loadUploads();
        } catch (err) {
          showToast(err.message, true);
        }
      });
    }

    el.querySelector('.btn-del-q').addEventListener('click', async () => {
      if (!window.confirm('Xóa mục này khỏi hàng chờ?')) return;
      await api(`/api/uploads/${id}`, { method: 'DELETE' });
      await loadPlaylists();
      await loadUploads();
    });
  });

  if (hasUploading && !state.uploadPollTimer) {
    state.uploadPollTimer = setInterval(async () => {
      await loadUploads();
      const stillUploading = state.uploads.some((u) => u.status === 'uploading');
      if (!stillUploading) {
        clearInterval(state.uploadPollTimer);
        state.uploadPollTimer = null;
        await loadPlaylists();
        await loadOverview();
        await loadVideos();
      }
    }, 1000);
  }
}

function renderBenchmarks(usFit) {
  const b = usFit.breakdown;
  const items = [
    { label: 'Tỷ lệ Traffic từ US', val: `${b.usSharePct}%`, target: 'Mục tiêu >= 30%', ok: b.usSharePct >= 30 },
    { label: 'Giữ chân Shorts tại US', val: `${b.usAvgViewPct}%`, target: 'Mục tiêu >= 80%', ok: b.usAvgViewPct >= 80 },
    { label: 'Tỷ lệ Tương tác', val: `${b.engagementRatePct}%`, target: 'Mục tiêu >= 5%', ok: b.engagementRatePct >= 5 },
    { label: 'Phản hồi tích cực / Hỏi tải', val: `${b.positiveRatioPct}%`, target: 'Mục tiêu >= 65%', ok: b.positiveRatioPct >= 65 }
  ];

  document.getElementById('benchmarkCards').innerHTML = items.map((it) => `
    <div class="bench-card">
      <div class="muted" style="font-size:0.8rem">${it.label}</div>
      <div style="font-size:1.35rem;font-weight:800;margin:4px 0">${it.val}</div>
      <span class="pill ${it.ok ? 'pill-green' : 'pill-yellow'}">${it.target} ${it.ok ? '✓ Đạt' : '• Cần tối ưu'}</span>
    </div>
  `).join('');

  document.getElementById('reportRecommendations').innerHTML = usFit.recommendations
    .map((r) => `<li>${esc(r)}</li>`)
    .join('');
}

async function loadReportPreview() {
  const q = new URLSearchParams({
    playlistId: state.selectedPlaylistId,
    days: String(state.selectedDays),
    format: 'json'
  });
  const data = await api(`/api/export/report?${q}`);
  document.getElementById('reportMarkdownPreview').textContent = data.markdown || '';
}

function renderAuthSettings(status) {
  const { auth } = status;
  const badge = document.getElementById('authStatusBadge');
  const box = document.getElementById('authDetailsBox');
  const btnDisconnect = document.getElementById('btnDisconnectGoogle');
  const btnConnect = document.getElementById('btnConnectGoogle');

  document.getElementById('redirectUriText').textContent = auth.redirectUri;

  if (auth.isConnected) {
    badge.className = 'pill pill-green';
    badge.textContent = 'Đã kết nối Google OAuth';
    box.innerHTML = `
      <div><strong>Kênh đang kết nối:</strong> ${esc(auth.channel?.title || 'Koi-Flow')} (${esc(auth.channel?.handle || '@Koi-Flow')})</div>
      <div class="muted">Client ID: ${esc(auth.clientIdMasked || 'Đã lưu')}</div>
    `;
    btnDisconnect.style.display = 'inline-flex';
    btnConnect.textContent = '🔄 Kết nối lại / Đổi tài khoản Google';
  } else if (auth.hasClientSecret) {
    badge.className = 'pill pill-yellow';
    badge.textContent = 'Đã có Key — Chưa đăng nhập';
    box.innerHTML = `
      <div>Đã nạp <code>client_secret.json</code> (${esc(auth.clientIdMasked)}).</div>
      <div class="muted">Bấm nút <strong>Đăng nhập Google &amp; Kết nối @Koi-Flow</strong> bên dưới để cấp quyền.</div>
    `;
    btnDisconnect.style.display = 'none';
    btnConnect.textContent = '🔗 Đăng nhập Google & Kết nối @Koi-Flow';
  } else {
    badge.className = 'pill pill-red';
    badge.textContent = 'Chưa cấu hình OAuth';
    box.innerHTML = `<div>Chưa có file <code>client_secret.json</code>. Hãy làm theo 6 bước hướng dẫn bên phải rồi nạp file vào đây.</div>`;
    btnDisconnect.style.display = 'none';
  }
}

function setupEventHandlers() {
  // Navigation tabs
  document.querySelectorAll('.nav-tab').forEach((btn) => {
    btn.addEventListener('click', () => switchTab(btn.dataset.tab));
  });
  document.querySelectorAll('[data-goto-tab]').forEach((btn) => {
    btn.addEventListener('click', () => switchTab(btn.dataset.gotoTab));
  });

  // Mode toggle
  document.querySelectorAll('.mode-btn').forEach((btn) => {
    btn.addEventListener('click', async () => {
      await api('/api/mode', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ mode: btn.dataset.mode })
      });
      state.selectedPlaylistId = 'all';
      await refreshAll();
      showToast(`Đã chuyển sang ${btn.dataset.mode === 'live' ? 'Live Mode' : 'Demo Mode'}.`);
    });
  });

  // Global filters & Sync
  document.getElementById('globalPlaylistFilter').addEventListener('change', (e) => {
    state.selectedPlaylistId = e.target.value;
    loadOverview();
    loadVideos();
    renderPlaylistStrip();
    if (state.activeTab === 'report') loadReportPreview();
  });

  document.getElementById('globalDaysFilter').addEventListener('change', (e) => {
    state.selectedDays = Number(e.target.value);
    loadOverview();
    if (state.activeTab === 'report') loadReportPreview();
  });

  document.getElementById('btnSync').addEventListener('click', async () => {
    const btn = document.getElementById('btnSync');
    btn.disabled = true;
    btn.textContent = '↻ Đang đồng bộ...';
    try {
      const res = await api('/api/sync', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          days: state.selectedDays,
          playlistId: state.selectedPlaylistId
        })
      });
      await refreshAll();
      if (res.warnings?.length) {
        showToast(`Đồng bộ xong (${res.warnings[0]})`);
      } else {
        showToast(res.message || 'Đồng bộ số liệu thành công!');
      }
    } catch (err) {
      showToast(err.message, true);
    } finally {
      btn.disabled = false;
      btn.textContent = '↻ Đồng bộ số liệu';
    }
  });

  // Video search & sort
  document.getElementById('videoSearch').addEventListener('input', loadVideos);
  document.getElementById('videoSort').addEventListener('change', loadVideos);

  // Comment filters
  ['cmtVideoFilter', 'cmtSentimentFilter', 'cmtTopicFilter', 'cmtOnlyUnreviewed'].forEach((id) => {
    document.getElementById(id).addEventListener('change', loadComments);
  });
  document.getElementById('cmtSearch').addEventListener('input', loadComments);

  document.getElementById('btnExportCommentsCsv').addEventListener('click', () => {
    const q = new URLSearchParams({
      videoId: document.getElementById('cmtVideoFilter').value,
      sentiment: document.getElementById('cmtSentimentFilter').value,
      topic: document.getElementById('cmtTopicFilter').value,
      search: document.getElementById('cmtSearch').value
    });
    window.location.href = `/api/export/comments.csv?${q}`;
  });

  // Modals
  document.querySelectorAll('[data-close-modal]').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.getElementById(btn.dataset.closeModal).classList.add('hidden');
    });
  });

  document.getElementById('btnOpenNewPlaylist').addEventListener('click', () => {
    document.getElementById('playlistModal').classList.remove('hidden');
  });

  document.getElementById('newPlaylistForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api('/api/playlists', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          title: document.getElementById('plTitle').value,
          description: document.getElementById('plDesc').value,
          privacyStatus: document.getElementById('plPrivacy').value
        })
      });
      document.getElementById('newPlaylistForm').reset();
      document.getElementById('playlistModal').classList.add('hidden');
      await loadPlaylists();
      showToast('Đã tạo Playlist mới!');
    } catch (err) {
      showToast(err.message, true);
    }
  });

  // Upload form dropzones & presets
  setupDropzone('videoDropzone', 'videoFileInput', 'videoFileLabel', 'Chưa chọn video');
  setupDropzone('thumbDropzone', 'thumbFileInput', 'thumbFileLabel', 'Chưa chọn ảnh');

  document.getElementById('btnSeedSeries').addEventListener('click', async () => {
    const res = await api('/api/uploads/seed-series', { method: 'POST' });
    await loadPlaylists();
    await loadUploads();
    showToast(res.addedCount > 0 ? `Đã nạp thêm ${res.addedCount} tập vào tiến trình!` : 'Cả 15 tập (3 Playlist × 5) đã có sẵn trong danh sách.');
  });

  document.querySelectorAll('#queueFilters [data-qfilter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.queueFilter = btn.dataset.qfilter;
      document.querySelectorAll('#queueFilters [data-qfilter]').forEach((b) => {
        b.classList.toggle('active', b === btn);
      });
      loadUploads();
    });
  });

  const upTitle = document.getElementById('upTitle');
  const titleCounter = document.getElementById('titleCounter');
  upTitle.addEventListener('input', () => {
    const len = upTitle.value.length;
    titleCounter.textContent = `${len} / 100 ký tự`;
    titleCounter.classList.toggle('warn', len > 60);
    const hasShorts = /#shorts/i.test(upTitle.value) || /#shorts/i.test(document.getElementById('upDescription').value);
    document.getElementById('shortsHint').textContent = hasShorts
      ? 'Đã có #shorts — chuẩn định dạng YouTube Shorts US.'
      : 'Gợi ý: Thêm #shorts vào tiêu đề hoặc mô tả để vào Shorts Feed.';
  });

  document.querySelectorAll('[data-preset]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const p = PRESETS[btn.dataset.preset];
      if (!p) return;
      upTitle.value = p.title;
      document.getElementById('upDescription').value = p.description;
      document.getElementById('upTags').value = p.tags;
      document.getElementById('upHookNote').value = p.hook_note;
      upTitle.dispatchEvent(new Event('input'));
    });
  });

  document.querySelectorAll('[data-schedule-hour]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const vnHour = Number(btn.dataset.scheduleHour);
      const dt = new Date();
      dt.setDate(dt.getDate() + 1);
      dt.setHours(vnHour, vnHour === 5 ? 30 : 0, 0, 0);
      const localIso = new Date(dt.getTime() - dt.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
      document.getElementById('upPublishAt').value = localIso;
      document.getElementById('upPrivacy').value = 'private';
    });
  });

  let submitMode = 'draft';
  document.querySelectorAll('#uploadForm button[type="submit"]').forEach((b) => {
    b.addEventListener('click', () => {
      submitMode = b.dataset.action || 'draft';
    });
  });

  document.getElementById('uploadForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const fd = new FormData();
    const videoFile = document.getElementById('videoFileInput').files[0];
    const thumbFile = document.getElementById('thumbFileInput').files[0];
    if (videoFile) fd.append('video', videoFile);
    if (thumbFile) fd.append('thumbnail', thumbFile);

    fd.append('title', document.getElementById('upTitle').value);
    fd.append('description', document.getElementById('upDescription').value);
    fd.append('tags', document.getElementById('upTags').value);
    fd.append('playlist_id', document.getElementById('upPlaylist').value);
    fd.append('privacy_status', document.getElementById('upPrivacy').value);
    fd.append('default_language', document.getElementById('upLanguage').value);
    fd.append('publish_at', document.getElementById('upPublishAt').value);
    fd.append('hook_note', document.getElementById('upHookNote').value);
    fd.append('is_short', '1');

    try {
      const created = await api('/api/uploads', { method: 'POST', body: fd });
      document.getElementById('uploadForm').reset();
      document.getElementById('videoFileLabel').textContent = 'Kéo thả hoặc bấm chọn file Video (.mp4 / .mov)';
      document.getElementById('thumbFileLabel').textContent = 'Ảnh bìa / Thumbnail (tùy chọn)';
      if (submitMode === 'publish') {
        await api(`/api/uploads/${created.id}/publish`, { method: 'POST' });
        showToast('Đã đưa vào hàng chờ và bắt đầu upload...');
      } else {
        showToast('Đã lưu nháp vào hàng chờ.');
      }
      await loadUploads();
    } catch (err) {
      showToast(err.message, true);
    }
  });

  // Report buttons
  document.getElementById('btnDownloadReport').addEventListener('click', () => {
    const q = new URLSearchParams({
      playlistId: state.selectedPlaylistId,
      days: String(state.selectedDays)
    });
    window.location.href = `/api/export/report?${q}`;
  });

  document.getElementById('btnCopyReport').addEventListener('click', async () => {
    const text = document.getElementById('reportMarkdownPreview').textContent;
    await navigator.clipboard.writeText(text);
    showToast('Đã copy nội dung báo cáo Markdown!');
  });

  // Settings & OAuth
  document.getElementById('btnCopyRedirect').addEventListener('click', async () => {
    await navigator.clipboard.writeText(document.getElementById('redirectUriText').textContent);
    showToast('Đã copy Redirect URI!');
  });

  document.getElementById('btnUploadSecretFile').addEventListener('click', async () => {
    const file = document.getElementById('clientSecretFile').files[0];
    if (!file) return showToast('Vui lòng chọn file JSON trước.', true);
    try {
      const rawJson = await file.text();
      await api('/api/auth/credentials', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ rawJson })
      });
      await loadStatus();
      showToast('Đã lưu file client_secret.json thành công!');
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnSaveManualSecret').addEventListener('click', async () => {
    try {
      await api('/api/auth/credentials', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          client_id: document.getElementById('manualClientId').value,
          client_secret: document.getElementById('manualClientSecret').value
        })
      });
      await loadStatus();
      showToast('Đã lưu Client ID & Secret!');
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnConnectGoogle').addEventListener('click', async () => {
    try {
      const { url } = await api('/api/auth/url');
      window.location.href = url;
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnDisconnectGoogle').addEventListener('click', async () => {
    await api('/api/auth/disconnect', { method: 'POST' });
    await loadStatus();
    showToast('Đã ngắt kết nối OAuth.');
  });

  document.getElementById('btnResetDemo').addEventListener('click', async () => {
    if (!window.confirm('Khôi phục toàn bộ dữ liệu Demo về trạng thái ban đầu?')) return;
    await api('/api/demo/reset', { method: 'POST' });
    await refreshAll();
    showToast('Đã reset dữ liệu Demo.');
  });

  // Instagram Reels events
  setupDropzone('igVideoDropzone', 'igVideoFileInput', 'igVideoFileLabel');

  document.querySelectorAll('[data-ig-preset]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const p = IG_PRESETS[btn.dataset.igPreset];
      if (!p) return;
      document.getElementById('igTitle').value = p.title;
      document.getElementById('igCaption').value = p.caption;
      document.getElementById('igHashtags').value = p.hashtags;
      document.getElementById('igHookNote').value = p.hook_note;
      showToast('Đã áp dụng mẫu Caption US!');
    });
  });

  document.querySelectorAll('#igReelsFilters [data-ig-filter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.igFilter = btn.dataset.igFilter;
      document.querySelectorAll('#igReelsFilters [data-ig-filter]').forEach((b) => {
        b.classList.toggle('active', b === btn);
      });
      renderInstagramReels(state.igReels);
    });
  });

  document.getElementById('igCreateForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const fd = new FormData();
    const file = document.getElementById('igVideoFileInput').files[0];
    const localRel = document.getElementById('igLocalVideoSelect').value;
    if (file) fd.append('video', file);
    if (localRel) fd.append('video_local_path', localRel);

    fd.append('code', document.getElementById('igCode').value);
    fd.append('title', document.getElementById('igTitle').value);
    fd.append('caption', document.getElementById('igCaption').value);
    fd.append('hashtags', document.getElementById('igHashtags').value);
    fd.append('hook_note', document.getElementById('igHookNote').value);

    try {
      await api('/api/instagram/reels', { method: 'POST', body: fd });
      document.getElementById('igCreateForm').reset();
      document.getElementById('igVideoFileLabel').textContent = 'Kéo thả hoặc bấm chọn file Video (.mp4 / .mov)';
      await loadInstagramReels();
      showToast('Đã lưu Reel vào danh sách!');
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnIgSeedCreatives').addEventListener('click', async () => {
    try {
      const res = await api('/api/instagram/reels/seed-creatives', { method: 'POST' });
      await loadInstagramReels();
      showToast(
        res.addedCount > 0
          ? `Đã nạp ${res.addedCount} Creative sẵn có vào danh sách Reels!`
          : 'Cả 3 Creative hàng đầu đã có sẵn trong danh sách.'
      );
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnIgSync').addEventListener('click', async () => {
    const btn = document.getElementById('btnIgSync');
    btn.disabled = true;
    btn.textContent = '↻ Đang đồng bộ IG...';
    try {
      const res = await api('/api/instagram/sync', { method: 'POST' });
      await loadInstagramTab();
      if (res.warnings?.length) {
        showToast(`Đồng bộ IG xong (${res.warnings[0]})`);
      } else if (res.mode === 'demo') {
        showToast(res.message);
      } else {
        showToast(`Đã đồng bộ ${res.syncedCount || 0} Reels từ Instagram!`);
      }
    } catch (err) {
      showToast(err.message, true);
    } finally {
      btn.disabled = false;
      btn.textContent = '↻ Đồng bộ Insights IG';
    }
  });

  document.getElementById('btnIgDiscover').addEventListener('click', async () => {
    const btn = document.getElementById('btnIgDiscover');
    btn.disabled = true;
    btn.textContent = '🔍 Đang dò tài khoản...';
    try {
      const token = document.getElementById('igAccessTokenInput').value.trim();
      const res = await api('/api/instagram/discover', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ accessToken: token })
      });
      if (res.selected?.igUserId) {
        document.getElementById('igUserIdInput').value = res.selected.igUserId;
      }
      renderInstagramStatus(res.status);
      showToast(`Đã nhận tài khoản @${res.selected?.igUsername || res.selected?.igUserId}!`);
    } catch (err) {
      showToast(err.message, true);
    } finally {
      btn.disabled = false;
      btn.textContent = '🔍 Tự nhận tài khoản IG từ Token';
    }
  });

  document.getElementById('btnIgSaveConfig').addEventListener('click', async () => {
    try {
      const res = await api('/api/instagram/config', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          accessToken: document.getElementById('igAccessTokenInput').value.trim(),
          igUserId: document.getElementById('igUserIdInput').value.trim(),
          appId: document.getElementById('igAppIdInput').value.trim(),
          appSecret: document.getElementById('igAppSecretInput').value.trim(),
          exchangeLongLived: document.getElementById('igExchangeLongLived').checked
        })
      });
      document.getElementById('igAccessTokenInput').value = '';
      document.getElementById('igAppSecretInput').value = '';
      renderInstagramStatus(res.status);
      showToast('Đã lưu cấu hình Instagram Graph API!');
    } catch (err) {
      showToast(err.message, true);
    }
  });

  document.getElementById('btnIgDisconnect').addEventListener('click', async () => {
    if (!window.confirm('Ngắt kết nối Instagram Graph API? (Danh sách Reels & số liệu Insights đã nhập vẫn được giữ lại.)')) {
      return;
    }
    const res = await api('/api/instagram/disconnect', { method: 'POST' });
    renderInstagramStatus(res.status);
    showToast('Đã ngắt kết nối Instagram API.');
  });

  // Multi-market (JP / KR / TW) events
  document.getElementById('btnMarketsRefresh').addEventListener('click', async () => {
    const btn = document.getElementById('btnMarketsRefresh');
    btn.disabled = true;
    btn.textContent = '↻ Đang đồng bộ 4 kênh...';
    try {
      const res = await api('/api/markets/sync-all', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ days: state.selectedDays || 28 })
      });
      await Promise.all([loadMarketsTab(), loadOverview()]);
      const summary = Object.entries(res.results || {})
        .filter(([, r]) => r.ok)
        .map(([k, r]) => `${k}: ${r.videoCount ?? '?'} video / ${fmtNum(r.views || 0)} views`)
        .join(' • ');
      showToast(`Đã đồng bộ ${res.syncedCount || 0} kênh! (${summary || 'Xong'})`);
    } catch (err) {
      showToast(`Lỗi đồng bộ: ${err.message}`, true);
    } finally {
      btn.disabled = false;
      btn.textContent = '↻ Đồng bộ tất cả 4 kênh';
    }
  });
  document.getElementById('btnMarketsSeed').addEventListener('click', async () => {
    const res = await api('/api/markets/seed', { method: 'POST' });
    await loadMarketsTab();
    showToast(res.addedCount > 0 ? `Đã nạp thêm ${res.addedCount} video thị trường.` : 'Cả 9 video bản địa hóa (JP/KR/TW) đã có sẵn.');
  });
  document.querySelectorAll('#marketsFilterBar [data-market-filter]').forEach((btn) => {
    btn.addEventListener('click', () => {
      state.marketFilter = btn.dataset.marketFilter;
      document.querySelectorAll('#marketsFilterBar [data-market-filter]').forEach((b) => {
        b.classList.toggle('active', b === btn);
      });
      if (state.marketsData) renderMarketVideos(state.marketsData.videos || []);
    });
  });
}

async function loadMarketsTab() {
  const q = new URLSearchParams({ days: String(state.selectedDays || 28) });
  const data = await api(`/api/markets/overview?${q}`);
  state.marketsData = data;
  renderMarketsCards(data.us, data.markets || []);
  renderMarketsChart(data.us, data.markets || []);
  renderMarketVideos(data.videos || []);

  const hasUploading = (data.videos || []).some((v) => v.status === 'uploading');
  if (hasUploading && !state.marketPollTimer) {
    state.marketPollTimer = setInterval(loadMarketsTab, 2000);
  } else if (!hasUploading && state.marketPollTimer) {
    clearInterval(state.marketPollTimer);
    state.marketPollTimer = null;
  }
}

function renderMarketsCards(us, markets) {
  const grid = document.getElementById('marketsCardsGrid');
  const all = [us, ...markets];
  grid.innerHTML = all.map((m) => {
    const code = m.market_code;
    const cls = code.toLowerCase();
    const isUs = code === 'US';
    const connected = Boolean(m.is_connected);
    const badge = connected
      ? '<span class="pill pill-green">Đã kết nối</span>'
      : '<span class="pill pill-yellow">Chưa kết nối</span>';
    const handle = m.channel_handle || m.suggested_handle || `@KoiFlow-${code}`;
    return `
      <div class="market-card ${cls}">
        <div class="market-head">
          <div class="market-name">${esc(m.flag || '')} ${esc(m.label)} (${esc(code)})</div>
          ${badge}
        </div>
        <div class="muted" style="font-size:0.8rem;">
          Kênh: <a href="${esc(m.channel_url || 'https://www.youtube.com/channel_switcher')}" target="_blank" rel="noreferrer">${esc(handle)}</a> • Ngôn ngữ: <code>${esc(m.language_code)}</code>
        </div>
        <div class="market-kpis">
          <div>
            <div class="market-kpi-label">Tổng Views</div>
            <div class="market-kpi-val">${fmtNum(m.view_count)}</div>
          </div>
          <div>
            <div class="market-kpi-label">Views đúng nước (${esc(code)})</div>
            <div class="market-kpi-val">${Number(m.target_country_views || 0) === 0 && Number(m.view_count || 0) > 0 ? `0 <span class="muted" style="font-size:0.7rem">(chờ 48h)</span>` : fmtNum(m.target_country_views)}</div>
          </div>
          <div>
            <div class="market-kpi-label">Subscribers</div>
            <div class="market-kpi-val">${fmtNum(m.subscriber_count)}</div>
          </div>
          <div>
            <div class="market-kpi-label">Video / Giữ chân</div>
            <div class="market-kpi-val">${fmtNum(m.video_count)} / ${Number(m.avg_view_pct || 0) > 0 ? `${Number(m.avg_view_pct)}%` : 'Chờ 48h'}</div>
          </div>
        </div>
        <div class="muted" style="font-size:0.76rem;">👍 ${fmtNum(m.likes || 0)} • 💬 ${fmtNum(m.comments_count || 0)} • ⏰ ${esc(m.golden_hours_vn || '—')}</div>
        ${!isUs && m.last_sync_at ? `<div class="muted" style="font-size:0.73rem;">↻ Đồng bộ: ${new Date(m.last_sync_at).toLocaleTimeString('vi-VN')}</div>` : ''}
        <div class="toolbar">
          ${isUs
            ? `<button type="button" class="btn btn-secondary btn-xs" data-goto-tab="overview">Xem chi tiết US →</button>`
            : connected
              ? `
                <button type="button" class="btn btn-primary btn-xs btn-mkt-sync" data-mkt="${esc(code)}">↻ Đồng bộ</button>
                <button type="button" class="btn btn-secondary btn-xs btn-mkt-connect" data-mkt="${esc(code)}">Đổi kênh</button>
                <button type="button" class="btn btn-danger btn-xs btn-mkt-disconnect" data-mkt="${esc(code)}">Ngắt</button>
              `
              : `<button type="button" class="btn btn-primary btn-xs btn-mkt-connect" data-mkt="${esc(code)}">🔗 Kết nối kênh ${esc(code)}</button>`
          }
        </div>
      </div>
    `;
  }).join('');

  grid.querySelectorAll('[data-goto-tab]').forEach((btn) => {
    btn.addEventListener('click', () => switchTab(btn.dataset.gotoTab));
  });
  grid.querySelectorAll('.btn-mkt-connect').forEach((btn) => {
    btn.addEventListener('click', async () => {
      try {
        const { url } = await api(`/api/markets/${encodeURIComponent(btn.dataset.mkt)}/auth/url`);
        window.location.href = url;
      } catch (err) {
        showToast(err.message, true);
      }
    });
  });
  grid.querySelectorAll('.btn-mkt-sync').forEach((btn) => {
    btn.addEventListener('click', async () => {
      btn.disabled = true;
      btn.textContent = '↻ Đang đồng bộ...';
      try {
        const res = await api(`/api/markets/${encodeURIComponent(btn.dataset.mkt)}/sync`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ days: state.selectedDays || 28 })
        });
        await loadMarketsTab();
        showToast(res.warnings?.length ? `Đồng bộ ${btn.dataset.mkt} xong (${res.warnings[0]})` : `Đã đồng bộ kênh ${btn.dataset.mkt}!`);
      } catch (err) {
        showToast(err.message, true);
      } finally {
        btn.disabled = false;
        btn.textContent = '↻ Đồng bộ';
      }
    });
  });
  grid.querySelectorAll('.btn-mkt-disconnect').forEach((btn) => {
    btn.addEventListener('click', async () => {
      if (!window.confirm(`Ngắt kết nối OAuth của kênh ${btn.dataset.mkt}?`)) return;
      await api(`/api/markets/${encodeURIComponent(btn.dataset.mkt)}/auth/disconnect`, { method: 'POST' });
      await loadMarketsTab();
      showToast(`Đã ngắt kết nối kênh ${btn.dataset.mkt}.`);
    });
  });
}

function renderMarketsChart(us, markets) {
  const all = [us, ...markets];
  if (state.charts.marketsCompare) state.charts.marketsCompare.destroy();
  const ctx = document.getElementById('marketsCompareChart').getContext('2d');
  state.charts.marketsCompare = new Chart(ctx, {
    type: 'bar',
    data: {
      labels: all.map((m) => `${m.flag || ''} ${m.label}`),
      datasets: [
        {
          label: 'Tổng Views kênh',
          data: all.map((m) => Number(m.view_count || 0)),
          backgroundColor: 'rgba(96, 165, 250, 0.85)',
          borderRadius: 6
        },
        {
          label: 'Views đúng quốc gia (US/JP/KR/TW+HK)',
          data: all.map((m) => Number(m.target_country_views || 0)),
          backgroundColor: 'rgba(255, 107, 53, 0.88)',
          borderRadius: 6
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      scales: {
        x: { ticks: { color: '#cbd5e1' }, grid: { display: false } },
        y: { ticks: { color: '#8b9bb0' }, grid: { color: 'rgba(255,255,255,0.06)' } }
      },
      plugins: { legend: { labels: { color: '#e6edf5' } } }
    }
  });
}

function renderMarketVideos(videos) {
  const counts = { all: videos.length, JP: 0, KR: 0, TW: 0 };
  for (const v of videos) {
    if (counts[v.market_code] !== undefined) counts[v.market_code] += 1;
  }
  const filterLabels = {
    all: `Tất cả (${counts.all})`,
    JP: `🇯🇵 Nhật Bản (${counts.JP})`,
    KR: `🇰🇷 Hàn Quốc (${counts.KR})`,
    TW: `🇹🇼 Đài Loan / HK (${counts.TW})`
  };
  document.querySelectorAll('#marketsFilterBar [data-market-filter]').forEach((b) => {
    const k = b.dataset.marketFilter;
    if (filterLabels[k]) b.textContent = filterLabels[k];
  });

  const container = document.getElementById('marketsVideosList');
  const filter = state.marketFilter || 'all';
  const filtered = filter === 'all' ? videos : videos.filter((v) => v.market_code === filter);
  if (!filtered.length) {
    container.innerHTML = `<div class="muted">Không có video nào cho bộ lọc này.</div>`;
    return;
  }

  const flags = { JP: '🇯🇵', KR: '🇰🇷', TW: '🇹🇼' };
  const pillCls = { JP: 'pill-red', KR: 'pill-blue', TW: 'pill-green' };

  container.innerHTML = filtered.map((v) => {
    const fileReady = Number(v.video_size_bytes || 0) > 0;
    const statusPill = {
      draft: fileReady
        ? '<span class="pill pill-teal">Sẵn sàng upload</span>'
        : '<span class="pill pill-yellow">Đang render...</span>',
      uploading: `<span class="pill pill-orange">Đang upload ${v.upload_progress}%</span>`,
      uploaded: '<span class="pill pill-green">Đã lên YouTube</span>',
      deleted: '<span class="pill pill-red">Đã xóa trên YT</span>',
      failed: '<span class="pill pill-red">Lỗi upload</span>'
    }[v.status] || `<span class="pill">${esc(v.status)}</span>`;

    const privPillCls = v.privacy_status === 'public' ? 'pill-green' : v.privacy_status === 'unlisted' ? 'pill-blue' : 'pill-yellow';
    const shortsUrl = v.youtube_video_id
      ? `https://www.youtube.com/shorts/${encodeURIComponent(v.youtube_video_id)}`
      : '';
    const studioUrl = v.youtube_video_id
      ? `https://studio.youtube.com/video/${encodeURIComponent(v.youtube_video_id)}/edit`
      : 'https://studio.youtube.com/';

    return `
      <div class="market-video-card" data-mv-id="${v.id}">
        <div class="queue-head">
          <div>
            <div class="queue-badges">
              <span class="pill ${pillCls[v.market_code] || 'pill-orange'}">${flags[v.market_code] || ''} ${esc(v.code)}</span>
              <span class="muted" style="font-size:0.76rem">⏰ ${esc(v.schedule_hint || '')}</span>
              ${fileReady
                ? `<span class="muted" style="font-size:0.76rem">🎬 <code>outputs/${esc(v.video_local_path)}</code> (${fmtBytes(v.video_size_bytes)})</span>`
                : `<span style="color:var(--yellow);font-size:0.76rem">⏳ Chưa thấy file outputs/${esc(v.video_local_path)}</span>`
              }
            </div>
          </div>
          ${statusPill}
        </div>

        <div class="form-group">
          <label>Tiêu đề bản địa (<code>${esc(v.default_language)}</code>)</label>
          <input type="text" class="mv-title" value="${esc(v.title)}" />
        </div>

        <div class="form-group">
          <label>Mô tả &amp; Hashtags</label>
          <textarea class="mv-desc" rows="3">${esc(v.description)}</textarea>
        </div>

        <div class="form-row three-col">
          <div class="form-group">
            <label>Tags (cách nhau dấu phẩy)</label>
            <input type="text" class="mv-tags" value="${esc((v.tags || []).join(', '))}" />
          </div>
          <div class="form-group">
            <label>Phiên bản giọng lồng tiếng</label>
            <select class="select-input full mv-voice">
              ${(() => {
                const m = v.market_code;
                const baseName = v.video_original_name || (v.video_local_path || '').split('/').pop() || '';
                const stem = baseName.replace(/_(Female|Male)\.mp4$/i, '').replace(/\.mp4$/i, '');
                const origPath = `Localized/${m}/${stem}.mp4`;
                const femPath = `Voiced/${m}/${stem}_Female.mp4`;
                const malePath = `Voiced/${m}/${stem}_Male.mp4`;
                const cur = v.video_local_path || '';
                return `
                  <option value="${esc(origPath)}" ${cur === origPath ? 'selected' : ''}>Gốc (Chỉ SFX game)</option>
                  <option value="${esc(femPath)}" ${cur === femPath ? 'selected' : ''}>👩 Lồng tiếng Giọng Nữ</option>
                  <option value="${esc(malePath)}" ${cur === malePath ? 'selected' : ''}>👨 Lồng tiếng Giọng Nam</option>
                `;
              })()}
            </select>
          </div>
          <div class="form-group">
            <label>Hiển thị</label>
            <select class="select-input full mv-privacy">
              <option value="private" ${v.privacy_status === 'private' ? 'selected' : ''}>Private (Mặc định)</option>
              <option value="unlisted" ${v.privacy_status === 'unlisted' ? 'selected' : ''}>Unlisted</option>
              <option value="public" ${v.privacy_status === 'public' ? 'selected' : ''}>Public</option>
            </select>
          </div>
        </div>

        ${v.status === 'uploading' ? `
          <div class="progress-track"><div class="progress-fill" style="width:${v.upload_progress}%"></div></div>
        ` : ''}
        ${v.error_message ? `<div style="color:var(--red);font-size:0.8rem">⚠️ ${esc(v.error_message)}</div>` : ''}

        <div class="toolbar">
          <button type="button" class="btn btn-secondary btn-xs btn-mv-copy">📋 Copy Tiêu đề &amp; Mô tả</button>
          <button type="button" class="btn btn-secondary btn-xs btn-mv-save">💾 Lưu sửa</button>
          ${v.status !== 'uploaded' && v.status !== 'uploading'
            ? `<button type="button" class="btn btn-primary btn-xs btn-mv-pub">🚀 Upload lên kênh ${esc(v.market_code)}</button>`
            : ''}
          ${v.status === 'uploaded' && shortsUrl
            ? `<span class="pill ${privPillCls}">${esc(v.privacy_status || 'private')}</span>
               <a class="btn btn-xs" href="${shortsUrl}" target="_blank" rel="noreferrer">Xem Shorts ↗</a>
               <a class="btn btn-xs" href="${studioUrl}" target="_blank" rel="noreferrer">Mở YouTube Studio ↗</a>`
            : ''}
          ${v.status === 'uploaded'
            ? `<span class="muted" style="font-size:0.78rem">👁 ${fmtNum(v.views || 0)} views • 👍 ${fmtNum(v.likes || 0)} • 💬 ${fmtNum(v.comments_count || 0)}</span>`
            : ''}
        </div>
      </div>
    `;
  }).join('');

  container.querySelectorAll('.market-video-card').forEach((card) => {
    const id = card.dataset.mvId;
    card.querySelector('.btn-mv-copy').addEventListener('click', async () => {
      const title = card.querySelector('.mv-title').value.trim();
      const desc = card.querySelector('.mv-desc').value.trim();
      await copyTextToClipboard(`${title}\n\n${desc}`);
      showToast('Đã copy Tiêu đề & Mô tả bản địa!');
    });

    card.querySelector('.btn-mv-save').addEventListener('click', async () => {
      const btn = card.querySelector('.btn-mv-save');
      btn.disabled = true;
      try {
        await api(`/api/markets/videos/${id}`, {
          method: 'PATCH',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            title: card.querySelector('.mv-title').value,
            description: card.querySelector('.mv-desc').value,
            tags: card.querySelector('.mv-tags').value,
            privacy_status: card.querySelector('.mv-privacy').value
          })
        });
        showToast('Đã lưu nội dung video!');
      } catch (err) {
        showToast(err.message, true);
      } finally {
        btn.disabled = false;
      }
    });

    const voiceSel = card.querySelector('.mv-voice');
    if (voiceSel) {
      voiceSel.addEventListener('change', async () => {
        try {
          await api(`/api/markets/videos/${id}`, {
            method: 'PATCH',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ video_local_path: voiceSel.value })
          });
          await loadMarketsTab();
          showToast(`Đã chuyển file video sang ${voiceSel.options[voiceSel.selectedIndex].text}!`);
        } catch (err) {
          showToast(err.message, true);
          await loadMarketsTab();
        }
      });
    }

    const pubBtn = card.querySelector('.btn-mv-pub');
    if (pubBtn) {
      pubBtn.addEventListener('click', async () => {
        pubBtn.disabled = true;
        try {
          const res = await api(`/api/markets/videos/${id}/publish`, { method: 'POST' });
          showToast(res.message);
          await loadMarketsTab();
        } catch (err) {
          showToast(err.message, true);
          pubBtn.disabled = false;
        }
      });
    }
  });
}

async function loadInstagramTab() {
  await Promise.all([
    loadInstagramStatus(),
    loadLocalOutputs(),
    loadInstagramReels()
  ]);
}

async function loadInstagramStatus() {
  const status = await api('/api/instagram/status');
  state.igStatus = status;
  renderInstagramStatus(status);
}

function renderInstagramStatus(status) {
  if (!status) return;
  state.igStatus = status;

  const headerBadge = document.getElementById('igHeaderStatusBadge');
  const apiBadge = document.getElementById('igApiStatusBadge');
  const detailsBox = document.getElementById('igApiDetailsBox');
  const btnDisconnect = document.getElementById('btnIgDisconnect');
  const igUserInput = document.getElementById('igUserIdInput');
  const appIdInput = document.getElementById('igAppIdInput');

  if (status.igUserId && !igUserInput.value) igUserInput.value = status.igUserId;
  if (status.appId && !appIdInput.value) appIdInput.value = status.appId;

  if (status.isConnected) {
    const handleText = status.igUsername ? `@${status.igUsername}` : status.igUserId;
    headerBadge.className = 'pill pill-green';
    headerBadge.textContent = `IG API: ${handleText}`;
    apiBadge.className = 'pill pill-green';
    apiBadge.textContent = 'Đã kết nối IG Graph API';
    detailsBox.innerHTML = `
      <div><strong>Tài khoản Instagram:</strong> ${esc(handleText)} (ID: <code>${esc(status.igUserId)}</code>)</div>
      ${status.pageName ? `<div class="muted">Facebook Page liên kết: ${esc(status.pageName)}</div>` : ''}
      <div class="muted">Followers: ${fmtNum(status.followersCount)} • Reels/Posts: ${fmtNum(status.mediaCount)} • Token: <code>${esc(status.tokenMasked || 'Đã lưu')}</code></div>
      ${status.tokenExpiresAt ? `<div class="muted">Hết hạn Token dự kiến: ${new Date(status.tokenExpiresAt).toLocaleDateString('vi-VN')}</div>` : ''}
    `;
    btnDisconnect.style.display = 'inline-flex';
  } else if (status.hasToken) {
    headerBadge.className = 'pill pill-yellow';
    headerBadge.textContent = 'IG: Thiếu IG User ID';
    apiBadge.className = 'pill pill-yellow';
    apiBadge.textContent = 'Đã có Token — Thiếu IG User ID';
    detailsBox.innerHTML = `
      <div>Đã lưu Token (<code>${esc(status.tokenMasked)}</code>). Hãy bấm <strong>🔍 Tự nhận tài khoản IG từ Token</strong> hoặc nhập IG User ID.</div>
    `;
    btnDisconnect.style.display = 'inline-flex';
  } else {
    headerBadge.className = 'pill pill-yellow';
    headerBadge.textContent = 'Chế độ quản lý & Copy 1-click';
    apiBadge.className = 'pill pill-red';
    apiBadge.textContent = 'Chưa cấu hình';
    detailsBox.innerHTML = `Chưa kết nối Instagram Graph API. Bạn vẫn dùng được đầy đủ quản lý danh sách, nút <strong>Copy Caption 1-click</strong> và nhập số liệu Insights thủ công.`;
    btnDisconnect.style.display = 'none';
  }
}

async function loadLocalOutputs() {
  const data = await api('/api/instagram/local-outputs');
  state.igLocalOutputs = data.items || [];
  const select = document.getElementById('igLocalVideoSelect');
  const prev = select.value;
  select.innerHTML = `<option value="">-- Hoặc kéo thả file video bên dưới --</option>` +
    state.igLocalOutputs.map((f) =>
      `<option value="${esc(f.relPath)}">${esc(f.relPath)} (${fmtBytes(f.sizeBytes)})</option>`
    ).join('');
  if (state.igLocalOutputs.some((f) => f.relPath === prev)) {
    select.value = prev;
  }
}

async function loadInstagramReels() {
  const q = new URLSearchParams({ days: String(state.selectedDays || 28) });
  const data = await api(`/api/instagram/reels?${q}`);
  state.igReels = data.items || [];
  state.igSummary = data.summary || null;
  state.igYoutubeComp = data.youtubeComparison || null;

  renderInstagramComparison(state.igSummary, state.igYoutubeComp);
  renderInstagramReels(state.igReels);

  const hasUploading = state.igReels.some((r) => r.status === 'uploading');
  if (hasUploading && !state.igPollTimer) {
    state.igPollTimer = setInterval(loadInstagramReels, 2000);
  } else if (!hasUploading && state.igPollTimer) {
    clearInterval(state.igPollTimer);
    state.igPollTimer = null;
  }
}

function renderInstagramComparison(ig, yt) {
  const igData = ig || {
    views: 0, us_views: 0, us_share_pct: 0,
    likes: 0, comments_count: 0, shares: 0, saves: 0,
    engagement_rate_pct: 0, avg_watch_sec: 0
  };
  const ytData = yt || {
    views: 0, us_views: 0, us_share_pct: 0,
    likes: 0, comments_count: 0, shares: 0,
    engagement_rate_pct: 0
  };

  document.getElementById('igKpiViews').textContent = fmtNum(igData.views);
  document.getElementById('igKpiViewsCompare').textContent = `YT Shorts: ${fmtNum(ytData.views)} views (${igData.published_count || 0}/${igData.total_count || 0} Reels đã đăng)`;

  document.getElementById('igKpiUsViews').textContent = fmtNum(igData.us_views);
  document.getElementById('igKpiUsShareCompare').textContent = `IG: ${igData.us_share_pct}% US • YT: ${ytData.us_share_pct}% US (${fmtNum(ytData.us_views)} views)`;

  document.getElementById('igKpiEngagement').textContent = `${igData.engagement_rate_pct}%`;
  document.getElementById('igKpiEngCompare').textContent = `YT Shorts: ${ytData.engagement_rate_pct}% engagement`;

  document.getElementById('igKpiSharesSaves').textContent = fmtNum((igData.shares || 0) + (igData.saves || 0));
  document.getElementById('igKpiSharesSub').textContent = `${fmtNum(igData.likes)} likes • ${fmtNum(igData.comments_count)} cmt • ${igData.avg_watch_sec || 0}s watch TB`;

  // Chart 1: Views & US Views (YT vs IG)
  if (state.charts.igCompareViews) state.charts.igCompareViews.destroy();
  const ctxV = document.getElementById('igCompareViewsChart').getContext('2d');
  state.charts.igCompareViews = new Chart(ctxV, {
    type: 'bar',
    data: {
      labels: ['Tổng Views / Plays', 'Views từ Mỹ (US)'],
      datasets: [
        {
          label: 'YouTube Shorts',
          data: [ytData.views || 0, ytData.us_views || 0],
          backgroundColor: 'rgba(255, 107, 53, 0.85)',
          borderRadius: 6
        },
        {
          label: 'Instagram Reels',
          data: [igData.views || 0, igData.us_views || 0],
          backgroundColor: 'rgba(225, 48, 108, 0.85)',
          borderRadius: 6
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      scales: {
        x: { ticks: { color: '#cbd5e1' }, grid: { display: false } },
        y: { ticks: { color: '#8b9bb0' }, grid: { color: 'rgba(255,255,255,0.06)' } }
      },
      plugins: { legend: { labels: { color: '#e6edf5' } } }
    }
  });

  // Chart 2: Detailed Engagement Comparison (YT vs IG)
  if (state.charts.igCompareEngage) state.charts.igCompareEngage.destroy();
  const ctxE = document.getElementById('igCompareEngageChart').getContext('2d');
  state.charts.igCompareEngage = new Chart(ctxE, {
    type: 'bar',
    data: {
      labels: ['Likes', 'Comments', 'Shares', 'Saves (IG)'],
      datasets: [
        {
          label: 'YouTube Shorts',
          data: [ytData.likes || 0, ytData.comments_count || 0, ytData.shares || 0, 0],
          backgroundColor: 'rgba(45, 212, 191, 0.8)',
          borderRadius: 6
        },
        {
          label: 'Instagram Reels',
          data: [igData.likes || 0, igData.comments_count || 0, igData.shares || 0, igData.saves || 0],
          backgroundColor: 'rgba(193, 53, 132, 0.85)',
          borderRadius: 6
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      scales: {
        x: { ticks: { color: '#cbd5e1' }, grid: { display: false } },
        y: { ticks: { color: '#8b9bb0' }, grid: { color: 'rgba(255,255,255,0.06)' } }
      },
      plugins: { legend: { labels: { color: '#e6edf5' } } }
    }
  });
}

function renderInstagramReels(items) {
  const listEl = document.getElementById('igReelsList');
  const filtered = items.filter((item) => {
    if (state.igFilter === 'draft') return item.status !== 'published';
    if (state.igFilter === 'published') return item.status === 'published';
    return true;
  });

  if (!filtered.length) {
    listEl.innerHTML = `<div class="muted">Chưa có Reel nào trong bộ lọc hiện tại. Hãy bấm "🎬 Nạp 3 Creative sẵn có" hoặc thêm Reel mới ở khung bên trái.</div>`;
    return;
  }

  const localOptsHtml = `<option value="">-- Gắn video từ outputs/ --</option>` +
    state.igLocalOutputs.map((f) =>
      `<option value="${esc(f.relPath)}">${esc(f.relPath)} (${fmtBytes(f.sizeBytes)})</option>`
    ).join('');

  listEl.innerHTML = filtered.map((r) => {
    const hasVideo = Boolean(r.video_filename || r.video_local_path);
    const statusPill = {
      draft: '<span class="pill pill-yellow">Nháp / Chưa đăng</span>',
      uploading: `<span class="pill pill-orange">Đang đăng ${r.upload_progress}%</span>`,
      published: '<span class="pill pill-green">Đã lên IG</span>',
      failed: '<span class="pill pill-red">Lỗi đăng IG</span>'
    }[r.status] || `<span class="pill">${esc(r.status)}</span>`;

    const videoLabel = r.video_local_path
      ? `outputs/${r.video_local_path}`
      : (r.video_original_name || r.video_filename || '');

    return `
      <div class="ig-reel-card" data-ig-id="${r.id}">
        <div class="queue-head">
          <div>
            <div class="queue-badges">
              ${r.code ? `<span class="pill pill-ig">${esc(r.code)}</span>` : ''}
              ${r.hook_note ? `<span class="muted" style="font-size:0.76rem">🎯 ${esc(r.hook_note)}</span>` : ''}
            </div>
            <div class="queue-title">${esc(r.title)}</div>
          </div>
          ${statusPill}
        </div>

        <div class="ig-attach-row">
          <span>
            ${hasVideo
              ? `🎬 <strong>${esc(videoLabel)}</strong> (${fmtBytes(r.video_size_bytes)})`
              : `⚠️ <span class="muted">Chưa gắn file video (.mp4)</span>`}
          </span>
          <select class="select-input ig-quick-local">${localOptsHtml}</select>
          <input type="file" class="ig-row-file-input" accept="video/mp4,video/quicktime,video/*" hidden />
          <button type="button" class="btn btn-secondary btn-xs btn-ig-attach-file">📁 Upload từ máy</button>
        </div>

        ${r.status === 'uploading' ? `
          <div class="progress-track">
            <div class="progress-fill" style="width:${r.upload_progress}%"></div>
          </div>
        ` : ''}
        ${r.error_message ? `<div style="color:var(--red);font-size:0.8rem">⚠️ ${esc(r.error_message)}</div>` : ''}

        <div class="ig-caption-box">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:8px;flex-wrap:wrap;">
            <strong style="font-size:0.79rem;color:var(--muted);">Caption &amp; Hashtags chuẩn US (có thể sửa trực tiếp)</strong>
            <div class="toolbar">
              <button type="button" class="btn btn-secondary btn-xs btn-ig-copy">📋 Copy Caption (1 click)</button>
              ${r.status === 'draft' || r.status === 'failed'
                ? `<button type="button" class="btn btn-ig btn-xs btn-ig-publish">🚀 Đăng tự động lên IG</button>`
                : ''}
              ${r.ig_permalink
                ? `<a class="btn btn-xs" href="${esc(r.ig_permalink)}" target="_blank" rel="noreferrer">Mở Reel ↗</a>`
                : ''}
              <button type="button" class="btn btn-danger btn-xs btn-ig-del">Xóa</button>
            </div>
          </div>
          <textarea class="ig-row-caption" rows="3">${esc(r.caption)}</textarea>
          <input type="text" class="ig-row-hashtags" value="${esc(r.hashtags)}" placeholder="#reels #koiflow #puzzlegame" />
        </div>

        <div class="ig-insights-panel">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:8px;flex-wrap:wrap;">
            <strong style="font-size:0.78rem;color:var(--teal);">📊 Số liệu Instagram Insights (US Views tự tính: <span class="ig-us-views-preview">${fmtNum(r.us_views)}</span>)</strong>
            <button type="button" class="btn btn-primary btn-xs btn-ig-save-row">💾 Lưu Insights</button>
          </div>
          <div class="ig-insights-grid">
            <div class="ig-metric-field">
              <label>Views / Plays</label>
              <input type="number" min="0" class="ig-m-views" value="${Number(r.views || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>US %</label>
              <input type="number" min="0" max="100" step="0.1" class="ig-m-uspct" value="${Number(r.us_pct || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Likes</label>
              <input type="number" min="0" class="ig-m-likes" value="${Number(r.likes || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Comments</label>
              <input type="number" min="0" class="ig-m-comments" value="${Number(r.comments_count || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Shares</label>
              <input type="number" min="0" class="ig-m-shares" value="${Number(r.shares || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Saves</label>
              <input type="number" min="0" class="ig-m-saves" value="${Number(r.saves || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Watch TB (s)</label>
              <input type="number" min="0" step="0.1" class="ig-m-watch" value="${Number(r.avg_watch_sec || 0)}" />
            </div>
            <div class="ig-metric-field">
              <label>Trạng thái</label>
              <select class="ig-m-status">
                <option value="draft" ${r.status === 'draft' ? 'selected' : ''}>Nháp</option>
                <option value="published" ${r.status === 'published' ? 'selected' : ''}>Đã đăng IG</option>
                <option value="failed" ${r.status === 'failed' ? 'selected' : ''}>Lỗi</option>
              </select>
            </div>
          </div>
          <div class="ig-metric-field">
            <label>Link Reel IG (nếu đăng thủ công thì dán link vào đây)</label>
            <input type="text" class="ig-m-permalink" value="${esc(r.ig_permalink)}" placeholder="https://www.instagram.com/reel/..." />
          </div>
        </div>
      </div>
    `;
  }).join('');

  listEl.querySelectorAll('.ig-reel-card').forEach((card) => {
    const id = card.dataset.igId;
    const viewsInput = card.querySelector('.ig-m-views');
    const usPctInput = card.querySelector('.ig-m-uspct');
    const usPreview = card.querySelector('.ig-us-views-preview');
    const updateUsPreview = () => {
      const v = Number(viewsInput.value || 0);
      const p = Number(usPctInput.value || 0);
      usPreview.textContent = fmtNum(Math.round((v * p) / 100));
    };
    viewsInput.addEventListener('input', updateUsPreview);
    usPctInput.addEventListener('input', updateUsPreview);

    card.querySelector('.btn-ig-copy').addEventListener('click', async () => {
      const cap = card.querySelector('.ig-row-caption').value.trim();
      const tags = card.querySelector('.ig-row-hashtags').value.trim();
      const full = [cap, tags].filter(Boolean).join('\n\n');
      await copyTextToClipboard(full);
      showToast('Đã copy Caption + Hashtags vào clipboard — sẵn sàng dán lên Instagram Reels!');
    });

    card.querySelector('.btn-ig-save-row').addEventListener('click', async () => {
      const btn = card.querySelector('.btn-ig-save-row');
      btn.disabled = true;
      try {
        await api(`/api/instagram/reels/${id}`, {
          method: 'PATCH',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            caption: card.querySelector('.ig-row-caption').value,
            hashtags: card.querySelector('.ig-row-hashtags').value,
            views: Number(viewsInput.value || 0),
            us_pct: Number(usPctInput.value || 0),
            likes: Number(card.querySelector('.ig-m-likes').value || 0),
            comments_count: Number(card.querySelector('.ig-m-comments').value || 0),
            shares: Number(card.querySelector('.ig-m-shares').value || 0),
            saves: Number(card.querySelector('.ig-m-saves').value || 0),
            avg_watch_sec: Number(card.querySelector('.ig-m-watch').value || 0),
            status: card.querySelector('.ig-m-status').value,
            ig_permalink: card.querySelector('.ig-m-permalink').value.trim()
          })
        });
        await loadInstagramReels();
        showToast('Đã lưu Insights & cập nhật biểu đồ so sánh!');
      } catch (err) {
        showToast(err.message, true);
      } finally {
        btn.disabled = false;
      }
    });

    const quickLocalSelect = card.querySelector('.ig-quick-local');
    quickLocalSelect.addEventListener('change', async () => {
      if (!quickLocalSelect.value) return;
      try {
        await api(`/api/instagram/reels/${id}/attach`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ video_local_path: quickLocalSelect.value })
        });
        await loadInstagramReels();
        showToast('Đã gắn video từ thư mục outputs/!');
      } catch (err) {
        showToast(err.message, true);
      }
    });

    const rowFileInput = card.querySelector('.ig-row-file-input');
    card.querySelector('.btn-ig-attach-file').addEventListener('click', () => rowFileInput.click());
    rowFileInput.addEventListener('change', async () => {
      const f = rowFileInput.files[0];
      if (!f) return;
      const fd = new FormData();
      fd.append('video', f);
      try {
        await api(`/api/instagram/reels/${id}/attach`, { method: 'POST', body: fd });
        await loadInstagramReels();
        showToast(`Đã tải lên video ${f.name}!`);
      } catch (err) {
        showToast(err.message, true);
      }
    });

    const pubBtn = card.querySelector('.btn-ig-publish');
    if (pubBtn) {
      pubBtn.addEventListener('click', async () => {
        pubBtn.disabled = true;
        try {
          const res = await api(`/api/instagram/reels/${id}/publish`, { method: 'POST' });
          showToast(res.message);
          await loadInstagramReels();
        } catch (err) {
          showToast(err.message, true);
          pubBtn.disabled = false;
        }
      });
    }

    card.querySelector('.btn-ig-del').addEventListener('click', async () => {
      if (!window.confirm('Xóa Reel này khỏi danh sách quản lý?')) return;
      try {
        await api(`/api/instagram/reels/${id}`, { method: 'DELETE' });
        await loadInstagramReels();
        showToast('Đã xóa Reel.');
      } catch (err) {
        showToast(err.message, true);
      }
    });
  });
}

function setupDropzone(zoneId, inputId, labelId) {
  const zone = document.getElementById(zoneId);
  const input = document.getElementById(inputId);
  const label = document.getElementById(labelId);

  zone.addEventListener('click', () => input.click());
  input.addEventListener('change', () => {
    const f = input.files[0];
    if (f) label.textContent = `✓ ${f.name} (${fmtBytes(f.size)})`;
  });
  zone.addEventListener('dragover', (e) => {
    e.preventDefault();
    zone.classList.add('dragover');
  });
  zone.addEventListener('dragleave', () => zone.classList.remove('dragover'));
  zone.addEventListener('drop', (e) => {
    e.preventDefault();
    zone.classList.remove('dragover');
    if (e.dataTransfer.files?.length) {
      input.files = e.dataTransfer.files;
      const f = input.files[0];
      label.textContent = `✓ ${f.name} (${fmtBytes(f.size)})`;
    }
  });
}

function handleQueryParamsOnBoot() {
  const params = new URLSearchParams(window.location.search);
  const tab = params.get('tab');
  if (tab) switchTab(tab);
  if (params.get('connected') === '1') {
    showToast('Kết nối YouTube @Koi-Flow thành công!');
  }
  if (params.get('authError')) {
    showToast(`Lỗi đăng nhập Google: ${params.get('authError')}`, true);
  }
  if (params.get('marketConnected')) {
    showToast(`Kết nối kênh YouTube thị trường ${params.get('marketConnected')} thành công!`);
  }
  if (params.get('marketAuthError')) {
    showToast(`Lỗi kết nối kênh thị trường: ${params.get('marketAuthError')}`, true);
  }
  if (tab || params.has('connected') || params.has('authError') || params.has('marketConnected') || params.has('marketAuthError')) {
    window.history.replaceState({}, '', '/');
  }
}

window.addEventListener('DOMContentLoaded', async () => {
  setupEventHandlers();
  handleQueryParamsOnBoot();
  try {
    await refreshAll();
  } catch (err) {
    showToast(`Lỗi khởi tạo: ${err.message}`, true);
  }
});
