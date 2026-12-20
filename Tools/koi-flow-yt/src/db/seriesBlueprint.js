/**
 * Pre-configured 15-episode (3 Playlists × 5) US Market Test Shorts pipeline
 * matched 1-to-1 with the real gameplay mechanics of Koi Flow: Fish Loop Puzzle:
 * - Vertical lanes push head fish into the circular Donut Pond (no lane fish blocks another in the pond).
 * - Fish loop around the Donut Pond and enter matching Temple Gate Task Slots.
 * - Overflowing pondCapacity triggers Pond Overflow / jam.
 * - Real mechanics: Bamboo Lock, Underwater Cave, Cloud Trap, Magnetic School (x3/x4),
 *   Ripple Swipe (speed boost + reverse swim direction), 2x Speed, and Boosters (Dragon Storm, Rainbow Fish, Vortex).
 */

export const RECOMMENDED_PLAYLISTS = [
  {
    id: 'PL_CARP_US_TEST',
    title: 'Koi Flow — Can You Solve This?',
    description: 'Brain-teaser Shorts & puzzle hooks for Koi Flow: Fish Loop Puzzle (US test).'
  },
  {
    id: 'PL_KOI_SATISFYING',
    title: 'Koi Flow — Oddly Satisfying Gameplay',
    description: 'Cozy ASMR water ripples, crisp tap SFX, and clean Donut Pond loop combos.'
  },
  {
    id: 'PL_CARP_DEVLOG',
    title: 'Koi Flow — Devlog & Feedback',
    description: 'Community polls, difficulty feedback, and mechanic showcases.'
  }
];

export const EPISODE_SERIES_BLUEPRINT = [
  {
    episode_code: 'EP01',
    strategy_tag: 'Sức chứa Hồ (Donut Pond)',
    playlist_name: 'Koi Flow — Can You Solve This?',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 1)',
    title: "Don't Fill the Pond! Can You Clear This? #shorts #puzzle",
    description:
      'Every koi you release swims into the circular pond! Fill the pond with non-matching colors and it overflows. Which lane should you tap first? Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #fishloop #puzzlegame #mobilegame',
    tags: ['shorts', 'koi flow', 'fish loop puzzle', 'puzzle game', 'pond puzzle', 'mobile game', 'brain teaser'],
    hook_note: 'Nhấn mạnh luật chơi thật: thả cá từ làn vào Hồ Vòng Tròn (Donut Pond) — đừng để hồ đầy trước khi khớp hết Cổng Đền!',
    recording_guide: `📐 Chuẩn bị quay: Bỏ qua Tutorial (chơi từ Level 5–12 trở lên), TẮT Wi-Fi/4G để ẩn banner AdMob thử nghiệm. Quay dọc 9:16 (1080×1920), 60fps.
• 0:00 – 0:03: Vào thẳng bàn chơi (không quay màn hình loading). Thả nhanh 2–3 con cá khớp màu Cổng Đền để người xem hiểu ngay cá tự đẩy đầu rãnh lên hồ rồi bơi vòng vào Cổng.
• 0:03 – 0:10: Thả thêm vài con khác màu khiến sức chứa hồ gần đầy (còn 1–2 chỗ trống), rồi chọn đúng làn mở ra màu khớp Cổng Đền giúp hồ thoáng lại.
• 0:10 – 0:24: Thả nhịp đều dọn sạch hết các làn và hoàn thành toàn bộ ô trên Cổng Đền.`,
    ai_edit_prompt: `Edit this raw 9:16 (1080x1920, 60fps) gameplay clip of "Koi Flow: Fish Loop Puzzle" into a crisp 23-second US YouTube Short.
1. Clean Framing: If any bottom test ad banner is visible, crop/scale subtly (107%–109%) so the bottom edge is 100% clean pond scenery. Start at 0.0s directly on active gameplay.
2. Safe-Zone Captions (English, bold clean sans-serif, white text with dark drop shadow, placed at Y=18%–28% so Shorts UI never covers the Temple Gate or lanes):
   - 0.0s–3.5s: "DON'T LET THE POND OVERFLOW! ⚠️"
   - 3.6s–9.0s: "Match the Temple Gate colors 🎯"
   - 9.1s–16.0s: "Only 2 pond slots left... 👀"
   - Final 3s: "Clean clear! Would you play this?"
3. Pacing & Motion: Trim idle pauses >0.45s between lane taps. Apply a gentle 100% -> 106% zoom-in when the pond gets tight around 8s, easing back out as fish clear into the Temple Gate.
4. Audio Mix: Keep water splash & gate-entry SFX crisp at 0dB; soft cozy lo-fi marimba beat at -22dB.`
  },
  {
    episode_code: 'EP02',
    strategy_tag: 'Fail-Bait (Tràn Hồ)',
    playlist_name: 'Koi Flow — Can You Solve This?',
    schedule_hint: '08:00 sáng VN (20:00 EST - Ngày 2)',
    title: '1 Wrong Lane = Pond Overflow! #shorts #puzzle',
    description:
      'Released too many wrong colors into the pond and almost jammed! Spot the saving lane at 0:10? Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #puzzlegame #mobilegaming #fishloop',
    tags: ['shorts', 'koi flow', 'puzzle game', 'pond overflow', 'mobile game', 'brain teaser'],
    hook_note: 'Cố tình thả sai làn làm Hồ Vòng Tròn đầy sát nút (10/12 hoặc 11/12) rồi mới cứu bàn thua trông thấy.',
    recording_guide: `📐 Chuẩn bị quay: Level 6–15, TẮT Wi-Fi/4G ẩn banner AdMob, quay dọc 9:16 (1080×1920), 60fps.
• 0:00 – 0:07: Cố tình tap vào 1 làn toàn màu chưa khớp Cổng Đền hiện tại để cá bơi đầy gần hết vòng hồ (còn đúng 1 ô trống!).
• 0:07 – 0:09: Dừng 1 giây cho người xem thấy vòng hồ sắp tràn.
• 0:09 – 0:24: Tap đúng làn cứu nguy khớp màu Cổng Đền -> cá liên tiếp hút vào Cổng giải phóng hồ -> dọn sạch bàn chơi.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) gameplay recording of "Koi Flow: Fish Loop Puzzle" into a 23-second high-tension YouTube Short.
1. Crop out any bottom ad banner cleanly if present. Start immediately on the first lane tap at 0.0s.
2. Tension Moment (~7s–9s when the Donut Pond is nearly full): Add a 0.4s micro zoom-in (112%) toward the crowded pond ring with a subtle warning pulse caption:
   - 0.0s–3.5s: "1 WRONG LANE = POND FULL 💀"
   - 4.0s–8.5s: "Uh oh... only 1 slot left!"
   - 9.0s–16.0s: "Wait—this lane saves it! ✨"
   - 19.0s–23.0s: "Rate that comeback 1–10 👇"
3. Audio: Crisp water splash SFX (+2dB) + soft rising tension chime at 7s resolving into celebratory splash chimes as the Temple Gate clears.`
  },
  {
    episode_code: 'EP03',
    strategy_tag: 'ASMR Hồ Vòng Tròn',
    playlist_name: 'Koi Flow — Oddly Satisfying Gameplay',
    schedule_hint: '23:30 tối VN (11:30 EST - Ngày 3)',
    title: 'Oddly Satisfying Koi Loop & Temple Gate (ASMR) #shorts',
    description:
      'Turn sound ON 🔊 Watch koi glide around the pond and slip smoothly into the Temple Gate in Koi Flow: Fish Loop Puzzle. #shorts #oddlysatisfying #asmr #cozygame #koiflow',
    tags: ['shorts', 'oddly satisfying', 'asmr', 'cozy game', 'koi flow', 'relaxing game', 'temple gate'],
    hook_note: 'Tắt BGM hoàn toàn, giữ tiếng nước + tiếng cá lướt vào Cổng Đền đều nhịp ASMR.',
    recording_guide: `📐 Chuẩn bị quay: TẮT nhạc nền trong Settings game (chỉ giữ SFX & Rung), tắt Wi-Fi/4G ẩn banner AdMob, quay dọc 9:16, 60fps.
• Chọn màn vừa phải (Level 5–10) có nhiều cá khớp Cổng Đền liên tiếp.
• Tap đều tay giữ nhịp cá bơi vòng hồ và chui vào Cổng Đền mượt liên hoàn trong 18–22 giây, không bị khựng hay đầy hồ.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920, 60fps) ASMR clip of "Koi Flow: Fish Loop Puzzle" into a calming 20-second loopable YouTube Short.
1. Audio: NO background music! Normalize and enhance the natural water splashes and Temple Gate chime SFX (-14 LUFS, gentle high-mid clarity) for crisp ASMR satisfaction.
2. Minimal Captions (upper safe-zone Y=20%):
   - 0.0s–3.0s: "Sound ON 🔊 Koi Pond ASMR"
   - 15.0s–20.0s: "So smooth... replay? ✨"
3. Color Grade: Clean cozy pond look — boost turquoise water (+10) and warm koi orange/gold (+8), soft contrast (-4). Crop out bottom ad edge if present.
4. Seamless Loop: Trim end right as the final koi enters the Temple Gate and crossfade 0.15s water ambience back to 0.0s.`
  },
  {
    episode_code: 'EP04',
    strategy_tag: 'Khóa Tre (Bamboo Lock)',
    playlist_name: 'Koi Flow — Can You Solve This?',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 4)',
    title: 'Locked by Bamboo! Which Task Opens First? #shorts #puzzle',
    description:
      'That lane is tied shut by a Bamboo Lock until its linked Temple Gate task finishes! Spot the unlock order? Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #puzzlegame #logicpuzzle #mobilegame',
    tags: ['shorts', 'koi flow', 'bamboo lock', 'puzzle game', 'brain teaser', 'fish loop'],
    hook_note: 'Khoe mechanic Khóa Tre (BambooMechanic) buộc dây nối trực tiếp lên 1 ô nhiệm vụ trên Cổng Đền.',
    recording_guide: `📐 Chuẩn bị quay: Chọn 1 level có **Bamboo Lock** (cây tre chắn ngang đầu rãnh có dây nối lên ô Cổng Đền). Tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:03: Thử tap nhẹ vào rãnh bị khóa tre để người xem thấy nó chưa thả được cá.
• 0:03 – 0:14: Thả cá từ các rãnh còn lại để hoàn thành đúng ô Cổng Đền đang buộc dây với tre.
• 0:14 – 0:24: Khoảnh khắc Khóa Tre bung mở + hiệu ứng unlock -> thả nốt rãnh vừa mở về đích.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) Bamboo Lock gameplay clip of "Koi Flow: Fish Loop Puzzle" into a 24-second puzzle Short.
1. Highlight the Mechanic: At 0.0s–3.2s, subtly zoom (106%) toward the Bamboo Lock and its rope leading to the Temple Gate slot, with caption: "LANE LOCKED BY BAMBOO! 🎋".
2. Captions (upper safe-zone):
   - 3.3s–9.0s: "Finish the linked task to untie it..."
   - 13.0s–17.0s: "BAMBOO UNLOCKED! 🔓✨" (sync a clean flash/pop SFX to the unlock VFX)
   - 18.0s–24.0s: "Clean clear! Did you spot the rope?"
3. Keep all lanes and the Temple Gate unobstructed. Crop bottom ad strip if visible.`
  },
  {
    episode_code: 'EP05',
    strategy_tag: 'Khảo sát Độ khó 1–10',
    playlist_name: 'Koi Flow — Devlog & Feedback',
    schedule_hint: '08:00 sáng VN (20:00 EST - Ngày 5)',
    title: 'Too Easy or Too Hard? Rate This Level 1-10! #shorts',
    description:
      'Balancing level difficulty for Koi Flow: Fish Loop Puzzle! Watching the Donut Pond slots & lane order—is this too easy, just right, or stressful? Rate 1–10! #shorts #koiflow #gamedev #indiedev #puzzlegame',
    tags: ['shorts', 'koi flow', 'gamedev', 'indiedev', 'puzzle game', 'playtest', 'feedback'],
    hook_note: 'Quay tốc độ 1x tự nhiên 1 level trung bình để xin đánh giá độ khó từ người chơi US.',
    recording_guide: `📐 Chuẩn bị quay: Chọn 1 level độ khó vừa phải (Level 8–16), tốc độ **1x** tự nhiên (không bấm 2x), tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• Chơi bình thường mượt mà từ đầu đến cuối (~22–25 giây) để người xem US cảm nhận đúng nhịp độ cân não khi quản lý sức chứa hồ.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) 1x-speed playtest clip of "Koi Flow: Fish Loop Puzzle" into a 24-second feedback YouTube Short.
1. Keep gameplay at natural 1.0x speed so US players can accurately judge pacing and pond capacity difficulty.
2. Captions (clean pill style in upper safe-zone Y=19%):
   - 0.0s–4.5s: "Playtesting Level Difficulty 👀"
   - 5.0s–13.0s: "Managing pond space vs gate colors..."
   - 14.0s–24.0s: "Too easy or too hard? Rate 1–10 👇"
3. Audio: Light cozy marimba track (-21dB) + crisp natural splash SFX (0dB). Crop out any bottom test ad.`
  },
  {
    episode_code: 'EP06',
    strategy_tag: '2x + Vuốt Đảo Chiều Hồ',
    playlist_name: 'Koi Flow — Oddly Satisfying Gameplay',
    schedule_hint: '23:30 tối VN (11:30 EST - Ngày 6)',
    title: '2x Speed + Reverse Pond Swipe Combo! #shorts #satisfying',
    description:
      'Pro tip in Koi Flow: Fish Loop Puzzle — swipe the pond to speed up & reverse swim direction, plus 2x mode! So satisfying! #shorts #koiflow #satisfying #speedrun #mobilegame',
    tags: ['shorts', 'koi flow', 'speedrun', 'ripple swipe', 'satisfying', 'puzzle game'],
    hook_note: 'Khoe combo độc quyền của game: bật tốc độ 2x + vuốt trực tiếp trên mặt hồ (RippleSwipeModifier) để tăng tốc & đảo chiều bơi.',
    recording_guide: `📐 Chuẩn bị quay: Bật nút **2x** ở góc trên bên phải! Tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:05: Thả nhanh cá từ các rãnh xuống hồ ở chế độ 2x.
• 0:05 – 0:12: **Vuốt tròn ngược chiều trên mặt hồ Donut Pond** để kích hoạt vệt sóng nước + **đảo chiều bơi của cả đàn cá** vào đúng Cổng Đền!
• 0:12 – 0:22: Thả dứt điểm hết cá còn lại tạo cơn mưa cá chui vào Cổng Đền siêu nhanh.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920, 60fps) high-tempo clip of "Koi Flow: Fish Loop Puzzle" into a 22-second showcase Short.
1. Highlight the Swipe Mechanic: Right when the player swipes to reverse the pond direction (~5s–8s), add a subtle finger-arc hint or brief pop caption: "SWIPE TO REVERSE THE POND! 🔄🌊".
2. Captions (upper safe-zone):
   - 0.0s–4.5s: "2X SPEED KOI FLOW ⚡"
   - 5.0s–11.0s: "Swipe water to reverse swim direction! 🌊"
   - 16.0s–22.0s: "Cleanest mobile puzzle mechanic? 👀"
3. Audio: Energetic light indie-synth pulse (-18dB) + crisp water swoosh/splash SFX synced to the swipe and rapid gate clears.`
  },
  {
    episode_code: 'EP07',
    strategy_tag: 'Visual Cận Cảnh Cozy',
    playlist_name: 'Koi Flow — Oddly Satisfying Gameplay',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 7)',
    title: 'Coziest Koi Loop Puzzle You’ll See Today ✨ #shorts',
    description:
      'Rippling turquoise water, glowing Temple Gate, and dual-color koi in Koi Flow: Fish Loop Puzzle. What pond theme should we add next? #shorts #cozygame #koiflow #indiegame #unity3d',
    tags: ['shorts', 'cozy game', 'indie game', 'koi flow', 'water shader', 'relaxing', 'unity3d'],
    hook_note: 'Tôn vinh Art & Shader mặt hồ + Cổng Đền + cá Koi nhị sắc (Bi-color Koi) cho tệp Cozy US.',
    recording_guide: `📐 Chuẩn bị quay: Bật đồ họa đẹp nhất, chọn level có cá nhị sắc (2 màu) + ánh sáng đẹp, tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• Chơi nhịp vừa phải, có những cú chạm tay nhẹ lên mặt hồ để tạo gợn sóng tròn lan tỏa đẹp mắt giữa lúc cá đang bơi vào Cổng Đền.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920, 60fps) aesthetic gameplay clip of "Koi Flow: Fish Loop Puzzle" into a 22-second cozy visual showcase.
1. Color Grading: Warm-teal dreamy cozy grade — crisp aqua pond highlights, rich coral/gold koi vibrancy (+10), clean Temple Gate glow. Crop out bottom ad strip if present.
2. Captions (minimal, aesthetic, upper safe-zone Y=20%):
   - 0.0s–4.0s: "Coziest Koi Pond Puzzle ✨"
   - 12.0s–22.0s: "Next pond theme: Sakura or Night Glow? 🌸🌙"
3. Motion: Gentle 103% slow cinematic drift zoom-in across the pond.
4. Audio: Soft ambient kalimba chimes (-20dB) blended with crisp water splash SFX.`
  },
  {
    episode_code: 'EP08',
    strategy_tag: 'Hang Ngầm & Cá Mây',
    playlist_name: 'Koi Flow — Can You Solve This?',
    schedule_hint: '08:00 sáng VN (20:00 EST - Ngày 8)',
    title: "What's Inside the Underwater Cave? #shorts #puzzle",
    description:
      'Every front fish you clear slides the Underwater Cave forward—and Cloud Fish hide their color until they reach the front! Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #puzzlegame #mystery',
    tags: ['shorts', 'koi flow', 'underwater cave', 'cloud fish', 'puzzle game', 'mobile game'],
    hook_note: 'Khoe combo mechanic Hang Ngầm tự trượt lên đầu rãnh (CaveMechanic) + Cá Mây lộ màu ở đầu rãnh (CloudMechanic).',
    recording_guide: `📐 Chuẩn bị quay: Chọn 1 level có **Hang Ngầm (Cave)** ở giữa/sau rãnh (càng có thêm **Cá Mây / Cloud** bí ẩn càng hay). Tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:08: Tap cá phía trước để Hang Ngầm trượt dần lên đầu rãnh.
• 0:08 – 0:16: Hang mở ra đẩy từng con cá ẩn lên đầu rãnh (hoặc Cá Mây nổ khói lộ màu thật!).
• 0:16 – 0:24: Hang đóng lại, các cá phía sau tiếp tục trượt lên hoàn thành màn.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) Cave & Cloud Fish clip of "Koi Flow: Fish Loop Puzzle" into a 24-second mystery puzzle Short.
1. Hook (0.0s–3.5s): Highlight the Underwater Cave sliding up the lane with caption: "WHAT'S HIDING IN THE CAVE? 🕳️🐟".
2. Reveal Moments:
   - When the cave emits hidden fish (~8s–12s): "Wait—3 hidden koi inside! 👀"
   - When a Cloud Fish reveals color (or cave closes): "Surprise color reveal! ✨"
   - Final 3s: "Can you adapt your pond plan?"
3. Keep lane motion smooth (trim dead gaps >0.4s). Crop out any bottom ad bar.`
  },
  {
    episode_code: 'EP09',
    strategy_tag: 'Giới thiệu Đảo Chiều Hồ',
    playlist_name: 'Koi Flow — Devlog & Feedback',
    schedule_hint: '23:30 tối VN (11:30 EST - Ngày 9)',
    title: 'Did You Know You Can Reverse the Pond? #shorts #gamedev',
    description:
      'Adding tactile controls to Koi Flow: Fish Loop Puzzle! Swipe along the water to boost speed or reverse the whole school toward the Temple Gate. Useful or gimmicky? Tell us! #shorts #koiflow #gamedev #indiedev',
    tags: ['shorts', 'koi flow', 'gamedev', 'indie dev', 'unity3d', 'game mechanics', 'touch controls'],
    hook_note: 'Giải thích cho người chơi thấy tính năng vuốt mặt hồ vừa tăng tốc vừa đảo chiều bơi — hỏi góp ý UX.',
    recording_guide: `📐 Chuẩn bị quay: Tốc độ 1x, tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:08: Thả 5–6 con cá vào hồ để chúng bơi đều theo chiều mặc định.
• 0:08 – 0:16: Vuốt ngược chiều trên mặt hồ để vệt sóng kéo theo cả đàn cá quay đầu bơi ngược lại thẳng vào Cổng Đền!
• 0:16 – 0:22: Vuốt tăng tốc thêm 1 nhịp cho cá chạy vèo vào Cổng.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) mechanic spotlight of "Koi Flow: Fish Loop Puzzle" into a 22-second devlog Short.
1. Visual Clarity: Add a clean animated curved swipe arrow icon right when the player drags across the pond (~8s) so viewers immediately understand the touch gesture.
2. Captions (upper safe-zone):
   - 0.0s–4.0s: "Secret Mechanic in Koi Flow 🤫"
   - 7.5s–14.5s: "Swipe the water = Boost + Reverse! 🔄"
   - 15.0s–22.0s: "Cool mechanic or keep it simple? Comment 👇"
3. Audio: Soft indie devlo-fi beat (-20dB) + crisp water swipe/ripple SFX.`
  },
  {
    episode_code: 'EP10',
    strategy_tag: 'Đo Nhu cầu Tải (Beta CTA)',
    playlist_name: 'Koi Flow — Devlog & Feedback',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 10)',
    title: 'Would You Play Koi Flow on iOS / Android? #shorts',
    description:
      'Early look at Koi Flow: Fish Loop Puzzle! Release koi into the loop, unlock Bamboo gates, and rescue full ponds with Dragon Storm. Comment "KOI" for early iOS/Android beta! #shorts #koiflow #mobilegame #iosgame #androidgame',
    tags: ['shorts', 'koi flow', 'ios game', 'android game', 'beta test', 'mobile puzzle', 'indie game'],
    hook_note: 'Tổng hợp 3 cảnh hay nhất (Hồ đông cá -> Bung Khóa Tre -> Dragon Storm dọn sạch) + CTA comment "KOI" đo nhu cầu tải US.',
    recording_guide: `📐 Chuẩn bị quay: Tắt Wi-Fi/4G, quay dọc 9:16, 60fps. Quay 3 đoạn ngắn ghép lại (mỗi đoạn ~7–8 giây):
1) 0:00–0:08: Cảnh thả cá liên hoàn từ các làn vào hồ bơi mượt mà vào Cổng Đền.
2) 0:08–0:16: Cảnh bung Khóa Tre hoặc Hang Ngầm đẩy cá ẩn ra rất kịch tính.
3) 0:16–0:24: Cảnh dùng Booster Dragon Storm hoặc dọn sạch cá cuối thắng màn.`,
    ai_edit_prompt: `Edit these 3 gameplay clips of "Koi Flow: Fish Loop Puzzle" into a 24-second store-intent teaser YouTube Short.
1. Clean Framing: Crop out any bottom test ad bar across all 3 clips. Cut on beat at 8.0s and 16.0s with snappy 0.15s zoom-dissolves.
2. Captions (upper safe-zone, crisp mobile-game ad style):
   - 0.0s–7.5s: "Would you play this Koi Loop Puzzle? 🐟"
   - 8.0s–15.5s: "Bamboo locks, hidden caves & smart combos ✨"
   - 16.0s–24.0s: "Comment 'KOI' for early iOS / Android beta! 👇"
3. Color & Audio: Vibrant teal water (+8), warm koi (+10), friendly upbeat indie-puzzle track (-19dB) + crisp splash SFX.`
  },
  {
    episode_code: 'EP11',
    strategy_tag: 'Đàn Cá Nam Châm (Magnetic School)',
    playlist_name: 'Koi Flow — Can You Solve This?',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 11)',
    title: 'Need 4 Free Slots for This Magnetic School! #shorts',
    description:
      'These linked koi swim together as one school! If the Donut Pond doesn’t have enough free space, the whole school stays blocked! Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #puzzlegame #logicpuzzle',
    tags: ['shorts', 'koi flow', 'magnetic school', 'fish loop puzzle', 'logic puzzle', 'brain teaser'],
    hook_note: 'Khoe mechanic Đàn Cá Kéo Đuôi (MagneticSchoolMechanic x3/x4): phải chừa đủ slot trống trong hồ thì cả đàn mới phóng lên được.',
    recording_guide: `📐 Chuẩn bị quay: Chọn level có **Đàn cá nối đuôi nhau (có dây spirit tether & huy hiệu x3 hoặc x4)**. Tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:05: Tap vào đàn cá x3/x4 khi hồ đang gần đầy -> thấy nó bị giữ lại vì hồ chưa đủ chỗ!
• 0:05 – 0:14: Xả bớt cá trên hồ vào Cổng Đền để trống >= 4 ô.
• 0:14 – 0:23: Tap lại đàn cá x3/x4 -> cả đàn nối đuôi nhau phóng vèo lên hồ cực đã mắt!`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920) Magnetic School clip of "Koi Flow: Fish Loop Puzzle" into a 23-second puzzle Short.
1. Explain Visually: At 0.0s–4.5s, highlight the linked fish school ("x3" / "x4" tether) with caption: "THEY ONLY SWIM TOGETHER! 🔗🐟".
2. Captions (upper safe-zone):
   - 4.6s–10.0s: "Not enough pond space yet... ❌"
   - 10.5s–15.0s: "Clear 4 pond slots first!"
   - 15.5s–23.0s: "HERE THEY GO! Chain release 🔥"
3. Audio: Add subtle magnetic link chime + staggered splash SFX when the whole school launches together.`
  },
  {
    episode_code: 'EP12',
    strategy_tag: 'Booster Cứu Bàn (Dragon Storm)',
    playlist_name: 'Koi Flow — Oddly Satisfying Gameplay',
    schedule_hint: '23:30 tối VN (11:30 EST - Ngày 12)',
    title: 'Dragon Storm Saves a Full Pond! #shorts #satisfying',
    description:
      'Pond almost overflowing? Unleash Dragon Storm (or Rainbow Fish / Vortex) to clear a Temple Gate task in one sweep! Game: Koi Flow: Fish Loop Puzzle. #shorts #koiflow #satisfying #dragonstorm #mobilegame',
    tags: ['shorts', 'koi flow', 'dragon storm', 'rainbow fish', 'satisfying', 'puzzle game'],
    hook_note: 'Khoe hiệu ứng Booster Dragon Storm (hoặc Vortex / Rainbow Fish) cứu nguy lúc hồ gần đầy.',
    recording_guide: `📐 Chuẩn bị quay: Dùng level >= 5 (đã mở Booster ở đáy màn hình). Tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• 0:00 – 0:08: Chơi đến khi Hồ Vòng Tròn đầy gần kín cá nhiều màu khác nhau.
• 0:08 – 0:18: Bấm chọn **Booster Dragon Storm** (hoặc **Vortex / Rainbow Fish**) ở đáy màn hình -> chọn ô Cổng Đền -> xem hiệu ứng hút sạch cá cực mãn nhãn!
• 0:18 – 0:23: Dọn nốt màn hình gọn gàng.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920, 60fps) Booster rescue clip of "Koi Flow: Fish Loop Puzzle" into a 22-second climax Short.
1. Build-up -> Payoff:
   - 0.0s–6.5s: "Pond at 95% capacity... 💀" (quick tension pace)
   - 7.0s–15.0s: "DRAGON STORM UNLEASHED! 🐉⚡" (keep full VFX clear, subtle 105% punch-in on the Temple Gate impact)
   - 15.5s–22.0s: "Instant clutch save! 🔥"
2. Audio: Emphasize the Dragon Storm whoosh & chime VFX (+2dB impact) over soft background groove (-21dB). Crop out any bottom ad bar.`
  },
  {
    episode_code: 'EP13',
    strategy_tag: 'Perfect Loop Run 100%',
    playlist_name: 'Koi Flow — Oddly Satisfying Gameplay',
    schedule_hint: '05:30 sáng VN (17:30 EST - Ngày 13)',
    title: 'Perfect Koi Loop Run — Zero Overflow! #shorts #satisfying',
    description:
      'Every single koi lands straight into a matching Temple Gate slot without clogging the pond! Pure flow in Koi Flow: Fish Loop Puzzle. #shorts #satisfying #koiflow #puzzlegame #mobilegaming',
    tags: ['shorts', 'satisfying', 'perfect run', 'koi flow', 'puzzle game', 'flow state'],
    hook_note: 'Chơi 1 mạch chuẩn xác 100%: cá vừa thả xuống hồ bơi nửa vòng là chui thẳng vào Cổng Đền luôn, hồ luôn thoáng sạch.',
    recording_guide: `📐 Chuẩn bị quay: Level 6–14, tắt Wi-Fi/4G, quay dọc 9:16, 60fps.
• Canh nhịp chỉ thả các con cá đúng màu đang mở trên Cổng Đền (hoặc màu sắp mở ngay sau đó) sao cho hồ lúc nào cũng thông thoáng, cá bơi nối đuôi vào Cổng Đền không ngừng nghỉ.`,
    ai_edit_prompt: `Edit this 9:16 (1080x1920, 60fps) flawless run of "Koi Flow: Fish Loop Puzzle" into a 20-second ultra-satisfying Short.
1. Pacing: Trim idle gaps >0.3s between lane releases so the pond has an unbroken stream of koi gliding straight into the Temple Gate.
2. Captions (upper safe-zone):
   - 0.0s–3.2s: "PERFECT FLOW — ZERO CLOGGING ✨"
   - 14.0s–20.0s: "So clean to watch 🐟💧"
3. Color & Audio: Boost water teal (+8), keep splash & gate chimes crisp at 0dB with soft lo-fi marimba at -22dB. Loop cleanly back to 0.0s.`
  },
  {
    episode_code: 'EP14',
    strategy_tag: 'So sánh Level 1 vs Level 20',
    playlist_name: 'Koi Flow — Devlog & Feedback',
    schedule_hint: '08:00 sáng VN (20:00 EST - Ngày 14)',
    title: 'Level 1 vs Level 20 in Koi Flow! #shorts #gamedev',
    description:
      'Starting chill at Level 1 vs juggling Bamboo Locks, Underwater Caves & Magnetic Schools at Level 20 in Koi Flow: Fish Loop Puzzle! Which looks more fun? #shorts #koiflow #gamedev #puzzlegame',
    tags: ['shorts', 'koi flow', 'gamedev', 'level design', 'puzzle game', 'indie game'],
    hook_note: 'So sánh tiến hóa độ sâu gameplay từ Level 1 (đã bỏ tutorial) lên Level 20 có đủ Bamboo + Cave + Magnetic School.',
    recording_guide: `📐 Chuẩn bị quay: Tắt Wi-Fi/4G, quay dọc 9:16, 60fps. Quay 2 đoạn:
• Đoạn 1 (7 giây): Vào lại **Level 1** (lúc đã qua tutorial nên màn hình sáng sạch!), quay cảnh thả cá đơn giản nhẹ nhàng.
• Đoạn 2 (15 giây): Chuyển sang **Level 15–20+** có đủ Khóa Tre, Hang Ngầm, Đàn Cá Nam Châm để người xem thấy sự bùng nổ cơ chế!`,
    ai_edit_prompt: `Edit this Level 1 vs Level 20 comparison of "Koi Flow: Fish Loop Puzzle" into a 23-second Short.
1. Structure:
   - 0.0s–6.5s: Clean Level 1 gameplay, top caption: "LEVEL 1: Chill Koi Warmup 🌿"
   - 6.5s–7.0s: Quick swipe transition + whoosh SFX.
   - 7.0s–23.0s: Mechanic-packed Level 20 gameplay, top caption: "LEVEL 20: Bamboo + Caves + Schools! 🤯"
   - Final 3s: "Ready for Level 20? 👇"
2. Crop out any bottom ad bar cleanly. Keep audio upbeat (-20dB) with crisp game SFX.`
  },
  {
    episode_code: 'EP15',
    strategy_tag: 'Poll Mechanic Yêu thích',
    playlist_name: 'Koi Flow — Devlog & Feedback',
    schedule_hint: '23:30 tối VN (11:30 EST - Ngày 15)',
    title: 'Bamboo Lock or Magnetic School — Which Is Cooler? #shorts',
    description:
      'Building more levels for Koi Flow: Fish Loop Puzzle! Do you like the puzzle twist of Bamboo Locks (A) or the chain rush of Magnetic Schools (B)? Vote A or B! #shorts #koiflow #gamedev #puzzlegame',
    tags: ['shorts', 'koi flow', 'gamedev', 'bamboo lock', 'magnetic school', 'poll', 'indie game'],
    hook_note: 'Cho người chơi US bình chọn xem họ thích mechanic Khóa Tre (A) hay Đàn Cá Kéo Đuôi (B) để ưu tiên thiết kế level.',
    recording_guide: `📐 Chuẩn bị quay: Tắt Wi-Fi/4G, quay dọc 9:16, 60fps. Quay 2 đoạn ngắn 10–11 giây mỗi đoạn:
• Đoạn A: Cảnh hoàn thành Task làm bung **Khóa Tre (Bamboo Lock)**.
• Đoạn B: Cảnh cả **Đàn Cá Nam Châm (Magnetic School x3/x4)** phóng nối đuôi nhau vào hồ.`,
    ai_edit_prompt: `Edit these 2 mechanic clips of "Koi Flow: Fish Loop Puzzle" into a 22-second A/B community poll YouTube Short.
1. Structure:
   - 0.0s–10.5s: Bamboo Lock unlock moment — label "A: Bamboo Lock Puzzle 🎋"
   - 10.5s–22.0s: Magnetic School chain launch — label "B: Magnetic Fish School 🔗"
2. Persistent Top Question (Y=18%): "WHICH MECHANIC IS COOLER? A or B 👇"
3. Smooth 0.15s transition between A and B; keep crisp splash/unlock SFX at 0dB and soft cozy beat at -21dB.`
  }
];
