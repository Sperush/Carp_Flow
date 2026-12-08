# CARPFLOW — AUDIO & HAPTICS DESIGN MANIFEST

> **Vai trò:** Lead Game Audio & Haptics Director  
> **Dự án:** CarpFlow (*Cá Chép Hóa Rồng — Tactile Zen-Arcade Puzzle*)  
> **Chế độ rà soát:** Read-Only Codebase Audit (`Assets/CarpFlow/Scripts/Runtime/**` & `Assets/CarpFlow/Audio/**`)  
> ** Engine & Middleware hiện hữu:** Unity Audio (`AudioService` 16-voice pool + `AudioCatalog` + `DOTween`) & `MoreMountains.NiceVibrations` (`Haptics.cs`)

---

## MỤC LỤC
1. [Chẩn Đoán Hiện Trạng Codebase (Read-Only Audit)](#0-chẩn-đoán-hiện-trạng-codebase-read-only-audit)
2. [Phần 1: Game Feel Identity (Bản Sắc Âm Thanh & Xúc Giác)](#1-game-feel-identity-bản-sắc-âm-thanh--xúc-giác)
3. [Phần 2: Event Matrix (Ma Trận Điểm Chạm Âm Thanh & Rung)](#2-event-matrix-ma-trận-điểm-chạm-âm-thanh--rung)
   - [2.1. Nhóm UI & Điều Hướng (`UI_*`)](#21-nhóm-ui--điều-hướng-ui_)
   - [2.2. Nhóm Core Loop & Tương Tác Mặt Hồ (`SFX_CORE_*`)](#22-nhóm-core-loop--tương-tác-mặt-hồ-sfx_core_)
   - [2.3. Nhóm Lane Mechanics, Pond Modifiers & Boosters (`SFX_MECH_*` & `SFX_BOOST_*`)](#23-nhóm-lane-mechanics-pond-modifiers--boosters-sfx_mech_--sfx_boost_)
   - [2.4. Nhóm Combo, Streak & Fever Overdrive (`SFX_COMBO_*`)](#24-nhóm-combo-streak--fever-overdrive-sfx_combo_)
   - [2.5. Nhóm Cảnh Báo Nguy Hiểm & Cận Thua (`SFX_DANGER_*`)](#25-nhóm-cảnh-báo-nguy-hiểm--cận-thua-sfx_danger_)
   - [2.6. Nhóm Kết Quả Win / Lose / Revive (`SFX_RESULT_*`)](#26-nhóm-kết-quả-win--lose--revive-sfx_result_)
   - [2.7. Nhóm Meta, Shop, Gacha & Sổ Sưu Tầm (`SFX_META_*`)](#27-nhóm-meta-shop-gacha--sổ-sưu-tầm-sfx_meta_)
4. [Phần 3: Adaptive BGM States & Mixing Rules](#3-adaptive-bgm-states--mixing-rules)

---

## 0. Chẩn Đoán Hiện Trạng Codebase (Read-Only Audit)

Qua quá trình quét toàn bộ mã nguồn `CarpFlow.Runtime`, hệ thống Audio & Haptics hiện tại có nền tảng kiến trúc gọn sạch nhưng còn nhiều khoảng trống về cảm giác chạm (*tactile micro-feedback*) và phân tầng cảm xúc:

### Điểm sáng kiến trúc hiện hữu
* **`AudioService` (`CarpAudioService.cs`)**: Đã có cơ chế Pool 16 `AudioSource`, chống spam bằng `cooldown`, giới hạn đa âm (*polyphony cap*) cho từng nhóm âm lặp nhanh (`Splash: 2`, `FishTap: 3`, `FishToGate: 3`, `UiClick: 3`, `DragonAscend: 2`), giảm âm lượng mềm **Auto-Headroom** `1 / (1 + 0.16 * recentCount)` trong cửa sổ `120ms`, tự động giãn nhịp (*harmonic stagger* `90ms–160ms`) giữa `DragonAscend` với `TaskComplete`/`Reward`, và ducking nhạc nền cơ bản.
* **Thang âm Ngũ Cung đã được mầm mống áp dụng**:
  * `GameController.cs` (dòng 34): `PentatonicPitches = { 1.000f, 1.122f, 1.260f, 1.498f, 1.682f, 2.000f }` (tương ứng bậc `1 - 2 - 3 - 5 - 6 - 8` của thang Ngũ Cung Trưởng) với cửa sổ `AscendComboWindow = 2.8s`.
  * `VictoryPopup.cs` (dòng 85): `starPitches = { 1.000f, 1.260f, 1.498f }` (hợp âm Trưởng `I - III - V` khi nổ 3 sao).
* **Tài nguyên Audio kép (`Assets/CarpFlow/Audio/` & `Audio/Zen/`)**: Đã có bộ 14 SFX gốc và nhánh thử nghiệm âm sắc `Zen/*.wav`.

### Các điểm nghẽn & lỗ hổng cần khắc phục ở pha Implementation tiếp theo
1. **Lỗi rơi nhánh Haptics (`Haptics.cs:13-21`)**: `Enums.cs` có khai báo `HapticKind.Warning` và `GameController.cs` gọi `Haptics.Play(HapticKind.Warning)` khi kẹt làn / đầy hồ, nhưng `switch` trong `Haptics.cs` **bỏ quên `HapticKind.Warning`**, khiến nó rơi vào `_ => HapticTypes.Selection` (rung siêu nhẹ như bấm nút thường thay vì rung cảnh báo kép `HapticTypes.Warning`).
2. **Chưa khai thác Core Haptics liên tục/tùy biến của `NiceVibrations`**: Codebase đã cài sẵn `MoreMountains.NiceVibrations` (hỗ trợ `TransientHaptic(intensity, sharpness)` và `ContinuousHaptic`), nhưng `Haptics.cs` mới chỉ gọi 5 preset tĩnh.
3. **Dùng chung SFX gây sai lệch ngữ nghĩa cảm xúc**:
   * `DifficultyBanner.cs:48` (cờ báo màn `HARD` / `SUPER HARD`) đang phát `SfxId.Blocked` (tiếng báo lỗi bị chặn).
   * `ShopView.cs` & `NoAdsPopup.cs` đang phát `SfxId.Win` (nhạc thắng màn) cho thao tác mua vật phẩm/nhận quà nhỏ.
   * `CoinFlyFx.cs:170` và `LuckySpinPopup.cs:271` đang dùng `SfxId.UiClick` cho cả tiếng kim nguyên bảo/ngọc bay về túi và tiếng kim vòng quay gảy chốt.
4. **Điểm mù phản hồi (Silent Touchpoints) trong Gameplay & UI**:
   * **Pre-Claim Spark (`TaskBoard.TryPreClaim` / `TaskSlot.PlayPreClaimPulse`)**: Có tia sáng bay `180ms` lên ô nhiệm vụ ở `T=0ms` nhưng hoàn toàn câm tiếng.
   * **Cơ chế Làn & Hồ**: Cá tan mây (`CloudMechanic.Reveal`), Hang ngầm nhả cá/đóng hang (`CaveMechanic.Emit/Close`), Đàn cá đồng tâm lao nối đuôi (`MagneticSchoolMechanic` chỉ có Haptic Light, thiếu tiếng vút chuỗi), Đảo chiều dòng nước bằng vuốt (`PondModifiers.RippleSwipeModifier` đảo hướng bơi chỉ rung `Medium`, không có SFX xoáy nước), Hợp nhất cá 2 màu (`ColorFusionModifier` chỉ rung `Medium`, không có SFX), và Booster `Vortex` khi nổ xáo bài ở `0.25s` chưa có SFX xoáy lốc riêng.
   * **Trạng thái Nguy hiểm (`PondDangerStateChangedEvent`)**: Có shader `_DangerPulse` và HUD Vignette đỏ nhấp nháy ở nhịp `0.22s–0.30s` (`LoseGrace = 1.2s`), nhưng chưa có tiếng tim đập/trống cảnh báo hay BGM biến đổi theo cấp độ nguy hiểm `dangerLevel = 1, 2`.
   * **Hồ Zen tương tác ở `HomeScreen` (`UpdateZenPond`)**: Người chơi chạm/vuốt mặt nước dẫn dụ 7 chú cá Koi bơi theo ngón tay nhưng chưa có âm thanh gợn nước hay rung phản hồi.
   * **Hồi sinh (`GameController.Continue` / `FailedPopup`)**: Khi cứu màn (+Capacity & hóa Cầu Vồng 2 cá bay thẳng lên cổng) hoàn toàn thiếu stinger âm thanh hồi sinh.

---

## 1. Game Feel Identity (Bản Sắc Âm Thanh & Xúc Giác)

### 1.1. Triết lý chủ đạo: *"Tactile Hydro-Zen & Celestial Ascension"* (Thiền Thủy Xúc Giác & Thăng Hoa Hóa Rồng)
**CarpFlow** kết hợp hai thái cực cảm xúc trong cùng một vòng lặp 30–90 giây:
1. **Sự tĩnh tại, mướt mát của dòng nước Á Đông (Zen Flow)**: Mở đầu mỗi chạm là cảm giác ngón tay chạm vào mặt hồ trong vắt, tre trúc khẽ gõ, cá quẫy mềm mại. Không bao giờ gây chói tai (*ear fatigue*) dù người chơi tap liên thanh 3–4 lần/giây.
2. **Sự bùng nổ thần thoại khi Cá Chép vượt Vũ Môn (Arcade Climax)**: Khi chuỗi cá khớp màu liên tiếp bay vào Cổng Mây hóa Rồng hoặc kích hoạt **Dragon Pearl Overdrive (Fever)**, âm thanh mở rộng không gian chiều dọc từ mặt nước (Mid-Low) vút lên tầng mây (High Shimmer + Sub-bass uy lực).

### 1.2. Hệ thống Nhạc lý: Thang âm & Giọng chủ đạo (Musical Scale & Key)
* **Giọng chủ đạo (Root Key):** **Rê Trưởng Ngũ Cung — D Major Pentatonic (`D - E - F# - A - B`)** *(Cung - Thương - Giốc - Chủy - Vũ)*.
  * **Lý do kỹ thuật loa di động:** Loa điện thoại suy hao mạnh dưới `220 Hz` và dễ gắt ở `3.5–4.5 kHz`. Nốt chủ âm **D4 (`293.66 Hz`)** và **D5 (`587.33 Hz`)** nằm trọn trong "điểm ngọt" cộng hưởng thân máy, giúp tiếng gõ gỗ/ngọc/đàn tranh dày, ấm, rõ nét ngay cả ở mức âm lượng 25% nơi công cộng.
  * **Đồng bộ tuyệt đối với Codebase hiện tại:** Mảng `PentatonicPitches` trong `GameController.cs` (`1.000, 1.122, 1.260, 1.498, 1.682, 2.000`) khi nhân với bất kỳ file SFX gốc nào được tune chuẩn ở nốt **D5 (`587.3 Hz`)** sẽ tự động phát ra chuỗi nốt **`D5 → E5 → F#5 → A5 → B5 → D6`** chính xác tới từng cent, hòa quyện 100% với nhạc nền mà không bao giờ phô chênh!
* **Biến thể thang âm theo trạng thái (Modal Shifting):**
  * **Menu / Normal Gameplay / Victory:** **D Major Pentatonic** (`D - E - F# - A - B`) — sáng, thanh khiết, thư thái, mang năng lượng phong thủy tích cực.
  * **Fever / Blessing Ritual (Thăng hoa):** **D Lydian Pentatonic / Add9 Shimmer** (`D - E - F# - G# - A - B`) — thêm quãng 4 tăng nhẹ ở tầng chuông gió/pad tạo cảm giác bay bổng thần tiên.
  * **Danger / LoseGrace / Defeat:** Chuyển trục trọng tâm về âm tương đương **B Minor Pentatonic / Hirajoshi pha màu** (`B - D - E - F# - A`, nhấn trầm vào `B2/F#3`) — tạo độ căng kịch tính ngay lập tức mà **không phá vỡ cùng hệ 5 nốt với SFX đang kêu trên bàn chơi**.

### 1.3. Nhịp độ (BPM) & Đồng bộ Vi mô với Animation Gameplay
| Trạng thái | Nhịp độ đề xuất | Nhịp (Time Sig) | Cơ sở đồng bộ với thông số vật lý trong Codebase |
| :--- | :---: | :---: | :--- |
| **Menu & Codex Zen** | **72 BPM** | 4/4 (Rubato nhẹ) | Khớp chu kỳ thở nút Play (`0.8s` yoyo ≈ 75 BPM trong `HomeScreen.cs`) và nhịp bơi lững lờ của 7 chú cá Zen (`0.45 rad/s`). |
| **Core Gameplay (1x)** | **96 BPM** | 4/4 (Fluid Groove) | Nốt đen = `625ms`, nốt móc đơn = `312.5ms`, móc kép = `156ms`. Khớp tự nhiên với thời gian cá phóng ra hồ (`jumpToPondDuration = 360ms`), bay lên cổng (`JumpToGateTime = 480ms`), và tia Pre-claim (`180ms`). |
| **Climax / Fever & Speed 2x** | **120 BPM** *(hoặc 96 BPM Double-time Subdivision)* | 4/4 (Driving Pulse) | Phản ánh tốc độ hồ nhân đôi (`FeverSpeedMultiplier = 2.0x` trong `4.0s`, `fastForward = 1.8x`, hoặc nút `2x` `Time.timeScale = 2f`). |
| **Danger Level 2 (`LoseGrace`)** | **136 BPM** *(Heartbeat Pulse)* | Nhịp tim kép | Khớp chính xác chu kỳ nhấp nháy thanh Capacity đỏ `beat = 0.22s` (yoyo `0.44s` = `136.3 BPM` trong `GameHUD.cs:459`) trong cửa sổ `LoseGrace = 1.2s`. |

### 1.4. Bảng màu Âm sắc chủ đạo (Timbral Palette — 4 Nguyên tố)
Để bản phối luôn trong trẻo khi nhiều sự kiện nổ cùng lúc, mỗi cơ chế gameplay được gán cứng vào một chất liệu vật lý và một hốc tần số (*Spectral Slot*) riêng biệt:

1. **THỦY (Organic Water Foley — `250 Hz – 2.2 kHz`)**: Tiếng giọt nước tròn (*water bloop*), tiếng vẫy đuôi mềm không nhiễu trắng gắt (*filtered pink-noise splash*, cắt bớt dải xì `> 6 kHz`). Đại diện cho cá Koi, làn suối và mặt hồ Donut.
2. **MỘC (Tactile Bamboo & Rosewood — `350 Hz – 3.0 kHz`)**: Tiếng ống tre rỗng (*bamboo claves / mokugyo*), mộc cầm (*marimba ấm*). Đại diện cho thao tác Tap của người chơi, khóa Tre Phong Thủy (`BambooMechanic`), và nút bấm UI — tạo cảm giác "chạm thật tay" (*tactile*).
3. **NGỌC & KIM (Jade Chimes, Guzheng & Singing Bowl — `1.2 kHz – 8.5 kHz`)**: Tiếng đàn tranh gảy móng ngọc, khánh ngọc bích ngân trong, chuông xoay Tây Tạng. Đại diện cho phần thưởng, khớp màu TaskSlot, mở khóa Sổ Sưu Tầm và hóa Cầu Vồng.
4. **LONG KHÍ (Celestial Breath, Silk Whoosh & Soft Taiko — `65 Hz – 250 Hz` & Air `8 kHz – 14 kHz`)**: Tiếng trống Taiko bịt da trầm ấm, tiếng sáo Shakuhachi/Tiêu lướt gió và tiếng lụa/mây cuộn bay lên. Đại diện cho Cổng Mây (`GateView`), Rồng thăng thiên (`DragonAscend`), Booster Bão Rồng và Nghi thức Chúc Phúc.

---

## 2. Event Matrix (Ma Trận Điểm Chạm Âm Thanh & Rung)

> [!IMPORTANT]
> **Quy ước chuẩn hóa thông số trong Ma trận:**
> * **Mức độ ưu tiên (Priority `1` – `5`):**
>   * **`1` (Critical — Tối thượng):** Thắng/Thua/Hồi sinh/Nghi thức đỉnh điểm. Không bao giờ bị cướp voice (*Never Culled*), luôn kích hoạt BGM Ducking sâu.
>   * **`2` (High — Quan trọng):** Hoàn thành Task, Hóa Rồng, Cảnh báo nguy hiểm, Kích hoạt Booster, Nhận thưởng lớn. Không bị các âm P3–P5 đè.
>   * **`3` (Medium — Core Loop):** Tap thả cá, Cá nhảy lên cổng, Mở khóa cơ chế làn, Đảo chiều hồ. Xương sống nhịp điệu của bàn chơi.
>   * **`4` (Low — Micro-feedback):** Tiếng đáp nước phụ, bấm nút UI phổ thông, gảy kim vòng quay, đồng xu lẻ bay về ví. Cho phép cướp voice sớm khi đầy pool.
>   * **`5` (Ambient / Cosmetic — Nền trang trí):** Gợn nước chạm hồ Zen ở Home, lật trang nhẹ, gợi ý nhấp nháy sau 4s nghỉ. Bị loại bỏ đầu tiên khi quá tải polyphony.
> * **Thông số Haptics (`Intensity 0.0–1.0` | `Sharpness 0.0–1.0` | `Duration ms`):** Thiết kế theo chuẩn Apple Core Haptics (`AHAP` / `MMVibrationManager.TransientHaptic` & `ContinuousHaptic`) kèm fallback tương đương sang `HapticTypes` trên thiết bị Android cơ bản.

---

### 2.1. Nhóm UI & Điều Hướng (`UI_*`)

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `UI_BTN_TAP` | `UIButtonFx.cs:27` (`SfxId.UiClick` + `Selection`) — Mọi nút bấm chuẩn toàn game. **[Đã có]** | **45 ms** \| `800 Hz – 3.2 kHz` (Tiếng gõ tre khô pha giọt nước nhỏ, attack 2ms cực gọn, không đuôi vang) \| Pitch: `±3%` (`±50 cents`), Vol: `±0.5 dB` \| Cooldown: `25ms`, MaxVoices: `3`. | **4** | **Transient Tap:** Intensity `0.25`, Sharpness `0.75`, Duration **12 ms** *(Fallback: `Selection`)*. |
| `UI_BTN_PLAY_START` | `HomeScreen.cs:428` (`OnPlayClicked` -> bắt đầu vào bàn chơi). **[Dùng chung `UiClick` - Đề xuất tách]** | **320 ms** \| `280 Hz – 5.5 kHz` (Trống gỗ ấm mở lối + tiếng gảy đàn tranh vút nhẹ lên quãng 5 `D5->A5`) \| Không random pitch, Vol: `0 dB` \| Cooldown: `300ms`. | **2** | **Double Accent:** `[0.45 / 0.60 @ 0ms]` → nghỉ `45ms` → `[0.70 / 0.80 @ 55ms]`, tổng **95 ms** *(Fallback: `MediumImpact`)*. |
| `UI_TAB_SWITCH` | `TabBarItem.cs:206` / `HomeScreen.SwitchTab` (Chuyển tab Shop / Home / Challenge). **[Chưa có riêng]** | **75 ms** \| `600 Hz – 2.8 kHz` (Tiếng trượt vách giấy Shoji mềm + chuông tre nhỏ) \| Pitch theo tab: Shop `0.94x`, Home `1.00x`, Challenge `1.06x`, Vol: `±0.5 dB`. | **4** | **Crisp Tick:** Intensity `0.30`, Sharpness `0.80`, Duration **15 ms** *(Fallback: `Selection`)*. |
| `UI_TAB_LOCKED` | `TabBarItem.cs:183` & `HomeScreen.cs:457` (`SfxId.Blocked` + Toast "Coming Soon!"). **[Đã có SFX, thiếu Haptic]** | **140 ms** \| `180 Hz – 950 Hz` (2 tiếng gõ ống tre đục trầm `D4 -> B3` báo khóa nhẹ nhàng, không chói gắt) \| Pitch: `±2%`, Vol: `0 dB` \| Cooldown: `120ms`. | **4** | **Muted Double-Knock:** `[0.45 / 0.35 @ 0ms]` → nghỉ `40ms` → `[0.30 / 0.25 @ 55ms]`, tổng **80 ms** *(Fallback: `Warning`)*. |
| `UI_POPUP_OPEN` | `UIPopup.AnimateIn` (`UIView.cs:122`, scale `0.6 -> 1.0` Ease.OutBack `350ms`). **[Chưa có]** | **180 ms** \| `300 Hz – 3.5 kHz` (Tiếng lụa mở nhẹ *airy silk whoosh* kết hợp âm bồi ngọc mảnh) \| Pitch: `±3%`, Vol: `-3 dB` \| Cooldown: `100ms`. | **4** | **Soft Swell:** Continuous nhẹ Intensity `0.15 -> 0.32`, Sharpness `0.30`, Duration **60 ms** *(Fallback: `LightImpact`)*. |
| `UI_POPUP_CLOSE` | `UIPopup.AnimateOut` (`UIView.cs:130`, scale `1.0 -> 0.8` Ease.InBack `150ms`) & `GameHUD` Cancel Booster (`0.94x`). **[Một phần]** | **110 ms** \| `250 Hz – 1.8 kHz` (Tiếng khép quạt giấy êm hạ cao độ `A4 -> D4`) \| Pitch: `±2%` (mặc định `0.92x`), Vol: `-4 dB`. | **4** | **Soft Release:** Intensity `0.20`, Sharpness `0.45`, Duration **12 ms** *(Fallback: `Selection`)*. |
| `UI_TOGGLE_SWITCH` | `SettingsPopup.cs:263-291` (Bật/tắt Music, Sound, Haptic, chọn Ngôn ngữ). **[Dùng chung `UiClick`]** | **60 ms** \| `700 Hz – 4.0 kHz` (Bật `ON`: nốt ngọc sáng `F#5`; Tắt `OFF`: nốt gỗ trầm `D4`) \| Không random pitch (để phân biệt rõ Bật/Tắt). | **4** | **Toggle Snap:** Khi Bật: `0.40 / 0.85` (**18 ms**); Khi Tắt: `0.25 / 0.40` (**15 ms**) *(Đặc biệt: Khi vừa gạt Haptic sang `ON`, phát ngay 1 nhịp test rung rõ)*. |
| `UI_SPEED_TOGGLE` | `GameHUD.cs:195` (`OnSpeedClicked` chuyển `1x` ↔ `2x`). **[Dùng chung `UiClick`]** | **130 ms** \| `500 Hz – 5.0 kHz` (Chuyển `2x`: tiếng gió lướt tăng tốc `D5 -> A5`; Về `1x`: hạ êm `A5 -> D5`) \| Không random pitch. | **3** | **Speed Shift:** Lên `2x`: 2 tap tăng dần `[0.30/0.7 @ 0ms -> 0.55/0.9 @ 45ms]`; Về `1x`: 1 tap êm `[0.30/0.4 @ 0ms]` (**20 ms**). |
| `UI_TOAST_POP` | `Toast.cs:33` (`OnToast`, bung thông báo ngắn `250ms`). **[Chưa có]** | **90 ms** \| `500 Hz – 2.4 kHz` (Tiếng bong bóng nước nhỏ *soft bubble pop* tinh tế, không lấn át `SFX_BLOCKED` nếu đi kèm) \| Pitch: `±4%`, Vol: `-5 dB` \| Cooldown: `250ms`. | **5** | *Không rung riêng* (tránh rung chồng với sự kiện lỗi/thành công vừa gọi Toast). |
| `UI_TUTORIAL_PROMPT` | `TutorialDirector.cs:186` (`_overlay.Present` hiện bàn tay chỉ dẫn / khung thoại). **[Chưa có]** | **220 ms** \| `900 Hz – 4.8 kHz` (Tiếng chuông gió tre 2 nốt nhẹ `A4 -> E5` thu hút sự chú ý dịu dàng) \| Pitch: `±2%`, Vol: `-3 dB`. | **4** | **Gentle Nudge:** Intensity `0.28`, Sharpness `0.50`, Duration **25 ms** *(Fallback: `LightImpact`)*. |

---

### 2.2. Nhóm Core Loop & Tương Tác Mặt Hồ (`SFX_CORE_*`)

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_CORE_LEVEL_START` | `GameController.cs:183` (`StartLevel` + `PlayLaneIntro` cá trượt vào làn `0.5s`). **[Đã có SFX, thiếu Haptic]** | **950 ms** \| `180 Hz – 6.5 kHz` (Tiếng suối mở dòng + 1 lướt đàn tranh Guzheng ngũ cung từ trầm lên cao `D4-E4-F#4-A4-D5`) \| Không random pitch \| Cooldown: `500ms`. | **2** | **Stream Cascade:** Rung gợn sóng êm 3 nhịp nhẹ theo đàn cá trồi lên làn `[0.25/0.3 @ 150ms -> 0.35/0.4 @ 260ms -> 0.45/0.5 @ 380ms]` *(Fallback: `LightImpact`)*. |
| `SFX_CORE_DIFFICULTY_ALERT` | `DifficultyBanner.cs:48` (Cờ báo màn `HARD` / `SUPER HARD` trượt ra trong `2.2s`). **[Đang dùng nhầm `Blocked`]** | **850 ms** \| `90 Hz – 3.8 kHz` (`HARD`: 1 hồi trống Taiko trầm + sáo trúc rung sắc; `SUPER HARD`: trống Taiko đôi uy lực + khánh đồng ngân trầm ở `B2`) \| Không random pitch. | **2** | **War-Drum Impact:** `HARD`: `[0.75 / 0.50, 90ms]`; `SUPER HARD`: `[0.85 / 0.65 @ 0ms]` → nghỉ `90ms` → `[1.00 / 0.45, sustain 140ms]` *(Fallback: `HeavyImpact`)*. |
| `SFX_CORE_FISH_TAP` | `GameController.cs:551` (`JumpToPond` ở `T=0ms` khi người chơi chạm thả cá đầu làn). **[Đã có]** | **85 ms** \| `450 Hz – 3.4 kHz` (Tiếng *Pluck* tre-nước giòn ngọt khi cá búng đuôi rời suối — transient rõ ở `1.8 kHz`) \| Pitch: `±6%` (`±100 cents`), Vol: `±0.8 dB` \| Cooldown: `30ms`, MaxVoices: `3`. | **3** | **Crisp Pluck:** Transient Intensity `0.42`, Sharpness `0.78`, Duration **18 ms** *(Cảm giác cá bật khỏi ngón tay — Fallback: `LightImpact`)*. |
| `SFX_CORE_PRECLAIM_SPARK` | `TaskBoard.cs:96` & `TaskSlot.cs:88` (`PlayPreClaimPulse` + tia sáng bay lên ô nhiệm vụ trong `180ms`). **[Chưa có]** | **120 ms** \| `2.2 kHz – 7.5 kHz` (Tiếng ánh kim ngọc mảnh *spirit glint* cực khẽ xác nhận cá vừa thả đã có "chỗ nhận" trên cổng) \| Pitch: `±4%`, Vol: `-6 dB` (rất tinh tế) \| Cooldown: `45ms`, MaxVoices: `2`. | **4** | *Không rung riêng* (giữ độ sạch cho cú chạm `FISH_TAP` vừa diễn ra ở `0ms`). |
| `SFX_CORE_POND_SPLASH` | `GameController.cs:548` (`JumpToPond.OnComplete` sau `360ms` khi cá đáp xuống hồ) & `636` (vọt khỏi hồ). **[Đã có]** | **160 ms** \| `280 Hz – 2.4 kHz` (3 biến thể `splash_1..3`: tiếng lõm bõm nước tròn trịa, ấm, cắt gọt dải xì cao để nghe êm như hồ cá thật) \| Pitch: `±8%`, Vol: `±1.2 dB` \| Cooldown: `40ms`, MaxVoices: `2`. | **4** | **Water Cushion:** Transient mềm Intensity `0.22`, Sharpness `0.20` (độ sắc thấp = cảm giác êm của mặt nước), Duration **22 ms**. |
| `SFX_CORE_POND_SWIPE_TICK` | `PondModifiers.cs:103` (`RippleSwipeModifier` vuốt mặt hồ tăng tốc bơi `1.85x`, mỗi `35°` cung tròn). **[Đã có Haptic, thiếu SFX]** | **95 ms** \| `400 Hz – 2.0 kHz` (Tiếng lướt nước *silky water swirl* mềm mại, tăng nhẹ pitch `+3%` mỗi nhịp vuốt liên tiếp tối đa `+18%`) \| Vol: `-4 dB` \| Cooldown: `65ms`, MaxVoices: `2`. | **4** | **Velvet Ripple Tick:** Intensity `0.20`, Sharpness `0.30`, Duration **10 ms** mỗi `35°` cung vuốt *(Fallback: `Selection`)*. |
| `SFX_CORE_POND_REVERSE` | `PondModifiers.cs:85` (`ctx.Pond.SetSwimDirection` khi vuốt ngược chiều vượt ngưỡng `8°` làm cả đàn cá quay đầu). **[Đã có Haptic, thiếu SFX]** | **240 ms** \| `200 Hz – 2.8 kHz` (Tiếng dòng nước xoáy đảo chiều *whoosh-swirl* trầm ấm kèm tiếng đàn cá quẫy đuôi đồng loạt) \| Pitch: CCW `1.04x`, CW `0.96x`, Vol: `-1 dB` \| Cooldown: `180ms`. | **3** | **Tidal Turn:** Continuous lướt ngắn `0.35 -> 0.65` (Sharpness `0.40`) trong **70 ms** kết thúc bằng 1 nẩy nhẹ *(Fallback: `MediumImpact`)*. |
| `SFX_CORE_FISH_TO_GATE` | `GameController.cs:660` (`SendToGate` khi cá vượt Checkpoint `90°` bay cong chữ C vào Cổng Mây trong `480ms`). **[Đã có]** | **260 ms** \| `580 Hz – 6.8 kHz` (Tiếng gảy Đàn Tranh kết hợp chuông Ngọc Bích tune chuẩn gốc **D5**, đuôi ngân sạch để xếp chồng hợp âm khi bay nối đuôi) \| Pitch điều khiển bởi **Combo Ngũ Cung** (xem mục 2.4), Vol: `±0.5 dB` \| MaxVoices: `3`. | **3** | **Gate Arrival Tap (tại `OnComplete` 480ms):** Intensity `0.38`, Sharpness `0.65`, Duration **16 ms** *(Fallback: `LightImpact`)*. |
| `SFX_CORE_DRAGON_ASCEND` | `GateView.cs:208` (`SpawnAscension` khi cá chui qua cổng hóa Rồng bay chữ S lên trời trong `1.6s`). **[Đã có]** | **720 ms** \| `140 Hz – 9.5 kHz` (Tiếng sấm mây ấm ở đáy + tiếng gió lụa thần + tiếng ngân sáo/chuông linh khí vút cao dần) \| Pitch: `±5%` (riêng Rồng Cầu Vồng `+12%` sáng lấp lánh), Vol: `±0.8 dB` \| Cooldown: `70ms`, MaxVoices: `2`. | **2** | **Ascension Lift:** Continuous vuốt nhẹ từ bụng lên ngón tay: Intensity `0.45 -> 0.15`, Sharpness `0.55 -> 0.85`, Duration **110 ms** *(hoặc gộp cùng nhịp chạm cổng để không mỏi tay khi bay 4 con liên tiếp)*. |
| `SFX_CORE_TASK_COMPLETE` | `GameController.cs:677` (`OnTaskCompleted` khi ô nhiệm vụ về `0`, nổ punch scale `0.35s` và nạp ô mới). **[Đã có]** | **520 ms** \| `350 Hz – 8.0 kHz` (Hợp âm rải 3 nốt Đàn Tranh + Khánh Ngọc `D5-F#5-A5` tròn đầy, tự động giãn nhịp `90ms` sau `DragonAscend` như cơ chế sẵn có trong `CarpAudioService`) \| Pitch: `±2%`, Vol: `0 dB`. | **2** | **Satisfying Seal:** Pattern 2 nhịp chắc gọn: `[0.55 / 0.70 @ 0ms]` → nghỉ `45ms` → `[0.80 / 0.85 @ 60ms]`, tổng **110 ms** *(Fallback: `MediumImpact` / `Success`)*. |
| `SFX_CORE_HINT_NUDGE` | `GameController.cs:823` (`UpdateHint` sau `4.0s` người chơi không thao tác, cá đầu làn nháy sáng). **[Chưa có]** | **140 ms** \| `900 Hz – 3.2 kHz` (Tiếng giọt sương rơi khẽ lên lá sen *tiny dewdrop*, cực nhỏ chỉ đủ gợi ý tinh tế) \| Pitch: `±4%`, Vol: `-9 dB` \| Cooldown: `4000ms`. | **5** | *Không rung* (không làm giật mình khi người chơi đang suy nghĩ). |

---

### 2.3. Nhóm Lane Mechanics, Pond Modifiers & Boosters (`SFX_MECH_*` & `SFX_BOOST_*`)

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_MECH_LANE_LOCKED` | `GameController.cs:416` (`TryRelease` vào làn đang bị khóa Tre / Sluice / thiếu chỗ cho Đàn cá đồng tâm -> `lane.Shake()`). **[Đã có `Blocked`, lỗi Haptic]** | **150 ms** \| `160 Hz – 1.1 kHz` (Tiếng thân tre khô va vào nhau *hollow bamboo clack* 2 nhịp cực ngắn `D4 -> G#3`, truyền tải ngay trạng thái "bị chặn cơ học") \| Pitch: `±4%`, Vol: `0 dB` \| Cooldown: `80ms`. | **3** | **Rigid Double-Stop:** `[0.65 / 0.90 @ 0ms]` → nghỉ `35ms` → `[0.45 / 0.85 @ 50ms]`, tổng **75 ms** *(Sửa bug `Haptics.cs` để map đúng vào `HapticTypes.Warning`)*. |
| `SFX_MECH_BAMBOO_UNLOCK` | `LaneMechanics.cs:219` (`BambooMechanic.Unlock` khi xong Task liên kết, dây thừng bung & thanh tre bay lên `450ms`). **[Đang dùng `TaskComplete` pitch 1.2x]** | **380 ms** \| `320 Hz – 5.2 kHz` (Tiếng dây thừng tre bật tung *taut rope snap* + ống tre rỗng nảy vang lên cao `A4 -> F#5`, tách biệt rõ với tiếng xong Task ở cổng) \| Pitch: `±3%`, Vol: `0 dB` (Phát trễ `110ms` sau `TaskComplete`). | **2** | **Snap & Release:** `[0.75 / 0.95 @ 0ms (dây bật)]` → Continuous nhẹ `0.25 -> 0.0` trong **90 ms** *(Fallback: `MediumImpact`)*. |
| `SFX_MECH_CLOUD_REVEAL` | `LaneMechanics.cs:91` & `Fish.cs:287` (`CloudMechanic` khi cá mù lên đầu làn và tan mây trắng trong `350ms`). **[Chưa có]** | **210 ms** \| `500 Hz – 6.0 kHz` (Tiếng mây tan *soft airy puff* pha chuông gió mỏng hé lộ màu cá) \| Pitch: `±5%`, Vol: `-3 dB` \| Cooldown: `60ms`. | **4** | **Airy Puff:** Intensity `0.22`, Sharpness `0.40`, Duration **18 ms**. |
| `SFX_MECH_CAVE_EMIT` | `LaneMechanics.cs:146` & `CaveView.cs:38` (`CaveMechanic.Emit` nhả cá mới từ hang đá ra đầu làn, punch `250ms`). **[Chưa có]** | **170 ms** \| `190 Hz – 1.6 kHz` (Tiếng ục nước trong hang đá ngầm *sub-aquatic cavern bubble* ấm và có độ sâu reverb ngắn) \| Pitch: tăng nhẹ `+4%` khi số cá còn lại trong hang giảm dần về `0`! \| Cooldown: `60ms`. | **4** | **Deep Bubble Thump:** Intensity `0.35`, Sharpness `0.25` (trầm đục), Duration **25 ms**. |
| `SFX_MECH_CAVE_CLOSE` | `LaneMechanics.cs:174` & `CaveView.cs:46` (`CaveMechanic.Close` khi hang hết sạch cá và thu biến mất `350ms`). **[Chưa có]** | **260 ms** \| `150 Hz – 2.2 kHz` (Tiếng đá cuội khép êm dưới nước + nốt mộc cầm xác nhận dọn sạch chướng ngại) \| Pitch: `±2%`, Vol: `-2 dB`. | **3** | **Stone Settle:** Intensity `0.45`, Sharpness `0.35`, Duration **35 ms**. |
| `SFX_MECH_SCHOOL_CHAIN` | `LaneMechanics.cs:286` (`MagneticSchoolMechanic` kéo chuỗi 2–3 cá theo sau cá đầu đàn với nhịp giãn `65ms`/con). **[Đã có Haptic, thiếu SFX]** | **90 ms / con** \| `550 Hz – 4.5 kHz` (Biến thể `FISH_TAP` lướt nhanh kèm bồi âm linh quang, tự động tăng pitch bậc thang `1.08x → 1.18x → 1.30x` theo từng con thứ `2, 3, 4` trong đàn!) \| MaxVoices: `4`. | **3** | **Rapid Ripple Train:** Mỗi con phóng theo ở nhịp `65ms` phát 1 Transient `0.35 / 0.75` (**14 ms**) tạo cảm giác "rần-rần-rần" cực đã tay! |
| `SFX_MECH_JADE_SLUICE` | `LaneMechanics.cs:497` (`JadeSluiceMechanic` đóng/mở cửa phai ngọc luân phiên `180ms` — dự phòng khi bật lại). **[Đã có Haptic]** | **140 ms** \| `650 Hz – 4.2 kHz` (Tiếng chốt đá ngọc bích trượt khớp rãnh: Mở `D5->A5` sáng; Đóng `A4->D4` chắc) \| Vol: `-2 dB`. | **3** | **Jade Latch:** Intensity `0.48`, Sharpness `0.82`, Duration **20 ms**. |
| `SFX_MECH_BUBBLE_POP` | `LaneMechanics.cs:580` (`ResonanceBubbleMechanic.PopHeadBubble` vỡ bóng nước cộng hưởng). **[Đã có `Splash` 1.35x + `Medium`]** | **150 ms** \| `800 Hz – 6.5 kHz` (Tiếng vỡ bong bóng thủy tinh pha nốt ngọc cộng hưởng trong vắt) \| Pitch: `±4%`, Vol: `-1 dB`. | **3** | **Crisp Pop:** Intensity `0.50`, Sharpness `0.90`, Duration **16 ms**. |
| `SFX_MECH_COLOR_FUSION` | `PondModifiers.cs:238` (`ColorFusionModifier` 2 cá đơn sắc chạm nhau ở góc `180°` hợp nhất thành cá song sắc). **[Đã có Haptic, thiếu SFX]** | **310 ms** \| `450 Hz – 7.2 kHz` (2 nốt sáo/ngọc quyện xoắn vào nhau thành hợp âm quãng 5 `D5+A5` lấp lánh) \| Pitch: `±3%`, Vol: `0 dB`. | **2** | **Harmonic Merge:** `[0.35/0.5 @ 0ms]` → hội tụ Continuous `0.65/0.8` trong **65 ms** *(Fallback: `MediumImpact`)*. |
| `SFX_BOOST_TARGET_START` | `GameController.cs:860` (`BeginBooster` mở chế độ chọn mục tiêu hoặc chuẩn bị nổ booster). **[Đã có SFX, thiếu Haptic]** | **280 ms** \| `300 Hz – 6.0 kHz` (Tiếng tụ linh khí mở pháp trận nhẹ + chuông ngọc ngân chờ lệnh) \| Không random pitch, Vol: `-1 dB`. | **2** | **Focus Charge:** Intensity `0.45`, Sharpness `0.65`, Duration **35 ms** *(Fallback: `MediumImpact`)*. |
| `SFX_BOOST_DRAGON_STORM` | `GameController.cs:915` (`CompleteSlotWithStorm` — cuốn đàn cá đúng màu từ hồ/làn/hang bay dồn dập `100ms`/con lên cổng). **[Thiếu SFX nổ riêng]** | **920 ms** \| `80 Hz – 10 kHz` (Tiếng cuồng phong lốc nước uy lực + tiếng Rồng gầm thanh thoát pha sáo trúc, mở đường cho chuỗi `FISH_TO_GATE` liên thanh phía sau) \| Vol: `0 dB` (Kích hoạt Ducking sâu). | **1** | **Tempest Roar:** `[0.95 / 0.80 @ 0ms]` → Continuous cuộn lốc `0.70 -> 0.35` (Sharpness `0.50`) suốt **280 ms** *(Fallback: `HeavyImpact`)*. |
| `SFX_BOOST_RAINBOW_BLESS` | `Boosters.cs:175` (`RainbowFishBooster.HandleTap` hóa Cầu Vồng `N` chú cá trong hồ). **[Đang dùng `Booster` 1.2x]** | **580 ms** \| `600 Hz – 11 kHz` (Tiếng rải hạc cầm/đàn tranh ngũ sắc lấp lánh *prismatic glissando* `D5-E5-F#5-A5-B5-D6`) \| Pitch: `±2%`, Vol: `0 dB`. | **2** | **Shimmer Cascade:** 3 nhịp rung sáng tăng dần cao độ cảm nhận `[0.35/0.6 @ 0ms -> 0.50/0.8 @ 55ms -> 0.70/0.95 @ 115ms]` *(Fallback: `Success`)*. |
| `SFX_BOOST_VORTEX_SWIRL` | `Boosters.cs:221` (`VortexBooster.Execute` sau nhịp chờ `0.25s`, xoay `360°` toàn bộ cá trên làn & xua tan mây). **[Thiếu SFX tại điểm nổ `0.25s`]** | **680 ms** \| `130 Hz – 7.5 kHz` (Tiếng xoáy nước khổng lồ cuốn tròn *360° hydro-vortex* trong `450ms`, kết thúc bằng tiếng chuông gió sáng khi cá xếp lại ngay ngắn) \| Vol: `0 dB`. | **2** | **Whirlpool Spin:** Continuous xoáy hình sin `0.30 -> 0.80 -> 0.25` (Sharpness `0.35 -> 0.75`) trong **320 ms** *(Fallback: `HeavyImpact`)*. |

---

### 2.4. Nhóm Combo, Streak & Fever Overdrive (`SFX_COMBO_*`)

Codebase hiện có **2 trục chuỗi liên hoàn song song**:
1. **Ascend Pitch Combo (`GameController.cs:656`)**: Cửa sổ `AscendComboWindow = 2.8s`, leo 6 bậc `PentatonicPitches`.
2. **Dragon Pearl Overdrive (`PondModifiers.cs:129`)**: Cửa sổ `ComboWindow = 2.0s` tích lũy linh khí vào Ngọc Rồng trung tâm tới `MaxStacks = 8`, kích hoạt **4.0 giây Fever Mode** (`2.0x` tốc độ hồ + thanh Capacity ánh hoàng kim `#E3E397`).

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_COMBO_ASCEND_CHAIN` *(Tier 1 → 6+)* | `GameController.cs:656-660` (`_ascendCombo` tăng mỗi lần cá vượt cổng cách nhau `< 2.8s`). **[Đã có Pitch, chưa có Haptic leo thang]** | **260 ms** \| `580 Hz – 8.5 kHz` \| **Không random pitch ngẫu nhiên** — khóa cứng theo thang Ngũ Cung Rê Trưởng:<br>• Combo 1: `1.000x` (**D5**)<br>• Combo 2: `1.122x` (**E5**)<br>• Combo 3: `1.260x` (**F#5**)<br>• Combo 4: `1.498x` (**A5**)<br>• Combo 5: `1.682x` (**B5**)<br>• Combo 6+: `2.000x` (**D6** + thêm lớp bồi âm chuông bạc lấp lánh từ Combo 6 trở đi). | **3 → 2** *(từ bậc 5+)* | **Escalating Pulse:** Cường độ & độ sắc leo thang theo bậc combo:<br>• Bậc 1–2: `0.35 / 0.60` (**15 ms**)<br>• Bậc 3–4: `0.50 / 0.75` (**18 ms**)<br>• Bậc 5+: **Double-Tap** giòn `[0.45/0.8 @ 0ms -> 0.72/0.95 @ 45ms]` (**65 ms**). |
| `SFX_COMBO_PEARL_CHARGE` *(Stacks 1 → 7)* | `PondModifiers.cs:185` (`FeverModeChangedEvent` với `active = false, stacks = 1..7` trong cửa sổ `< 2.0s`). **[Chưa có]** | **140 ms** \| `1.5 kHz – 9.0 kHz` (Lớp âm bồi Ngọc Rồng ngân khẽ chồng phía sau `DragonAscend` từ stack thứ `4/8` tới `7/8`, pitch nhích dần `1.0x -> 1.35x` báo hiệu sắp nổ Fever) \| Vol: `-5 dB -> -2 dB`. | **4** | *Gộp chung với Haptic của `ASCEND_CHAIN` để tránh nhiễu rung.* |
| `SFX_COMBO_FEVER_IGNITE` *(Stack 8/8!)* | `PondModifiers.cs:170-183` (`_stacks >= 8` kích hoạt `4.0s` Fever Mode `2.0x` tốc độ hồ). **[Đang dùng tạm `Booster` 1.0x]** | **880 ms** \| `75 Hz – 12 kHz` (Tiếng Ngọc Rồng khai mở: 1 cú trống trầm ấm + cồng chiêng hoàng kim bừng sáng hợp âm `D Major Add9` vang dội, chuyển BGM sang nhánh Climax/Fever) \| Không random pitch, Vol: `+1 dB`. | **1** | **Dragon Awakening Pattern:** `[0.85 / 0.90 @ 0ms]` → nghỉ `40ms` → `[0.60 / 0.70 @ 55ms]` → Continuous ngân hào quang `0.75 -> 0.20` trong **220 ms** *(Fallback: `HeavyImpact` + `Success`)*. |
| `SFX_COMBO_FEVER_END` | `PondModifiers.cs:140` / `GameHUD` (Khi hết `4.0s` Fever Mode, tốc độ hồ trở về bình thường). **[Chưa có]** | **350 ms** \| `300 Hz – 3.5 kHz` (Tiếng chuông ngọc hạ màn êm ái `D6 -> A5 -> D5`, khép lại lớp nhạc Fever mượt mà không bị hẫng) \| Vol: `-3 dB`. | **3** | **Soft Exhale:** Continuous hạ dần `0.30 -> 0.05`, Sharpness `0.30`, Duration **80 ms**. |

---

### 2.5. Nhóm Cảnh Báo Nguy Hiểm & Cận Thua (`SFX_DANGER_*`)

Trong `GameController.CheckEnd()` (dòng 704–736) và `GameHUD.cs` (dòng 448–506), game có **3 tầng nguy hiểm cực kỳ rõ ràng**:
* `dangerLevel = 1`: Hồ chỉ còn đúng **1 chỗ trống cuối cùng** (`freeSlots <= 1`), cá bơi bồn chồn (`agitation = 1.25x`), thanh Capacity đập nhịp `0.30s`.
* `PondFullWarningEvent`: Hồ đã đầy kín (`N/N`), người chơi vẫn cố tap thả thêm cá từ làn -> làn rung lắc + thanh Capacity giật punch scale.
* `dangerLevel = 2` (`LoseGrace = 1.2s`): Hết nước đi & không còn cá khớp nhiệm vụ, Vignette đỏ máu nhấp nháy `0.28s`, thanh Capacity đập gấp `0.22s`, đếm ngược `1.200 ms` trước khi xử thua!

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_DANGER_LAST_SLOT` *(Danger Level 1)* | `GameController.cs:697` (`PondDangerStateChangedEvent` chuyển từ `0 -> 1`: còn 1 ô trống cuối). **[Chưa có SFX/Haptic]** | **280 ms (One-shot khi vừa chớm vào Level 1)** \| `120 Hz – 1.8 kHz` (1 nhịp trống gỗ Mokugyo trầm kép *tok-tok* cảnh báo tinh tế "hồ sắp đầy", không lặp gây điếc tai nếu người chơi giữ trạng thái này lâu) \| Cooldown: `2.5s`. | **2** | **Subtle Heartbeat Nudge (1 lần khi vào trạng thái):** `[0.45 / 0.40 @ 0ms]` → nghỉ `90ms` → `[0.30 / 0.30 @ 110ms]`, tổng **140 ms**. |
| `SFX_DANGER_POND_FULL_TAP` | `GameController.cs:425-432` (`TryRelease` khi `pond.IsFull` -> `SfxId.Warning` + `PondFullWarningEvent`). **[Đã có SFX, lỗi Haptic]** | **220 ms** \| `140 Hz – 2.6 kHz` (Tiếng nước tràn nghẹt + khánh đồng cảnh báo nửa cung căng `F#4 -> F4` hoặc quãng 2 hẹp `E4-F#4`, phân biệt rõ với tiếng kẹt tre `LANE_LOCKED`) \| Pitch: `±2%`, Vol: `0 dB` \| Cooldown: `100ms`. | **2** | **Sharp Warning Double-Pulse:** `[0.80 / 0.85 @ 0ms]` → nghỉ `50ms` → `[0.65 / 0.75 @ 70ms]`, tổng **110 ms** *(Map đúng vào `HapticTypes.Warning`)*. |
| `SFX_DANGER_GRACE_TICK` *(Danger Level 2 — 1.2s Countdown)* | `GameController.cs:732-735` (`dangerLevel == 2`, `loseProgress` chạy từ `0.0 -> 1.0` trong `1.2s` `LoseGrace`). **[Chưa có]** | **180 ms / nhịp (3 nhịp tại `0.0s`, `0.42s`, `0.84s`)** \| `70 Hz – 1.5 kHz` (Tiếng tim đập trống da trầm *Lub-Dub* kết hợp tích tắc tre gấp gáp, tăng pitch `+6%` mỗi nhịp khi `loseProgress` tiến sát `1.0`; **ngắt ngay lập tức** nếu người chơi bấm kịp Booster cứu nguy!) \| Vol: `-1 dB -> +1 dB`. | **1** | **Urgent Heartbeat Pattern (mỗi nhịp `420ms` trong 1.2s):** `[0.65 / 0.35 @ 0ms (Lub)]` → nghỉ `75ms` → `[0.90 / 0.55 @ 95ms (Dub)]` *(Ngắt tức thì nếu dùng Booster / cá kịp khớp cổng)*. |

---

### 2.6. Nhóm Kết Quả Win / Lose / Revive (`SFX_RESULT_*`)

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_RESULT_WIN_FANFARE` | `GameController.cs:750` (`Win()` ngay khi bàn chơi sạch bóng cá + tung pháo giấy `Confetti`, trước khi mở Popup `0.9s`). **[Đã có]** | **2,100 ms** \| `90 Hz – 12 kHz` (Khúc khải hoàn Á Đông rực rỡ: Trống hội mở đầu + Sáo Dizi vút giai điệu chiến thắng trên nền Đàn Tranh rải hợp âm **D Major** `D-F#-A-D'` hào sảng) \| Không random pitch \| Duck/Crossfade BGM sâu. | **1** | **Triumph Celebration:** `[0.90 / 0.75 @ 0ms]` → nghỉ `80ms` → `[0.55 / 0.80 @ 110ms]` → `[0.70 / 0.85 @ 200ms]` → Continuous ngân ấm `0.50 -> 0.0` trong **250 ms** *(Fallback: `Success`)*. |
| `SFX_RESULT_CONFETTI_BURST` | `GameController.cs:752` (`Vfx.Spawn(VfxId.Confetti)` tại Cổng Mây khi thắng). **[Có file `confetti` nhưng chưa được gọi trong `Win()`!]** | **650 ms** \| `1.2 kHz – 11 kHz` (Tiếng pháo giấy bung mềm + chuông gió lấp lánh rải rác trên cao, phát trễ `80ms` sau `WIN_FANFARE` để làm đầy dải High-Air) \| Pitch: `±3%`, Vol: `-2 dB`. | **3** | *Đã bao hàm trong chuỗi Haptic của `WIN_FANFARE`.* |
| `SFX_RESULT_STAR_HIT` *(Star 1, 2, 3)* | `VictoryPopup.cs:85-88` (`StarAnimRoutine` đóng từng ngôi sao cách nhau `250ms`). **[Đang mượn `FishToGate`]** | **340 ms / sao** \| `500 Hz – 9.5 kHz` (Tiếng đóng ấn Ngọc Tỷ + chuông vàng ngân sáng; giữ chuẩn 3 cao độ hợp âm Trưởng sẵn có trong code:<br>• Sao 1: `1.000x` (**D5**)<br>• Sao 2: `1.260x` (**F#5**)<br>• Sao 3: `1.498x` (**A5** + lớp lấp lánh kim tuyến khi đạt trọn 3 sao!)). | **2** | **Star Stamp Escalation:**<br>• Sao 1 (`0.30s`): `0.40 / 0.70` (**20 ms**)<br>• Sao 2 (`0.55s`): `0.60 / 0.80` (**25 ms**)<br>• Sao 3 (`0.80s`): `0.88 / 0.95` (**40 ms** — đóng dấu dứt khoát!). |
| `SFX_RESULT_LOSE_SIGH` | `GameController.cs:763` (`Lose()` sau khi hết `1.2s` `LoseGrace`, đàn cá trong hồ giật mình `DOPunchScale`). **[Đã có]** | **1,450 ms** \| `110 Hz – 2.8 kHz` (Tiếng sáo Shakuhachi/Tiêu thở dài trầm lắng đi xuống theo thang ngũ cung thứ `F#4 -> E4 -> D4 -> B3` kết hợp mặt nước chùng xuống — **tiếc nuối nhẹ nhàng, không chê bai nặng nề** để khuyến khích bấm *Play On*) \| Không random pitch. | **1** | **Defeat Sink:** `[0.70 / 0.50 @ 0ms]` → nghỉ `60ms` → `[0.50 / 0.35 @ 90ms]` → Continuous chìm dần `0.40 -> 0.05` (Sharpness `0.15`) trong **220 ms** *(Fallback: `Failure`)*. |
| `SFX_RESULT_REVIVE_BLESS` | `GameController.cs:794` (`Continue(extraCapacity)` từ Gem hoặc Ad — mở rộng hồ & hóa Cầu Vồng 2 chú cá bay thẳng lên cổng). **[Chưa có!]** | **1,100 ms** \| `120 Hz – 10.5 kHz` (Tiếng nước suối hồi sinh tuôn trào mở rộng bờ hồ + hợp âm đảo ngược từ tối ra sáng `Bm -> G -> A -> D Major` đầy hy vọng!) \| Không random pitch \| Khôi phục BGM Gameplay ngay sau đó. | **1** | **Second-Wind Surge:** Continuous cuộn dâng từ thấp lên cao `0.25 -> 0.85` (Sharpness `0.30 -> 0.85`) trong **200 ms**, chốt bằng nhịp bật sáng `[0.90 / 0.90]` (**25 ms**) *(Fallback: `Success`)*. |

---

### 2.7. Nhóm Meta, Shop, Gacha & Sổ Sưu Tầm (`SFX_META_*`)

| Event ID chuẩn hóa | Điểm chạm trong Codebase & Trạng thái hiện tại | Đặc tính SFX (Thời lượng, Dải tần, Random Pitch/Vol, Cooldown) | Priority (1-5) | Đặc tính Haptics (Intensity, Sharpness, Thời lượng / Pattern) |
| :--- | :--- | :--- | :---: | :--- |
| `SFX_META_COIN_FLY_LAND` | `CoinFlyFx.cs:170` (Tối đa `10` viên Gems bung ra và bay đáp vào icon `CurrencyView` cách nhau `60ms`). **[Đang dùng `UiClick`]** | **95 ms / viên** \| `1.8 kHz – 9.0 kHz` (Tiếng ngọc bích/pha lê chạm nhau trong trẻo *crystal gem clink*, giữ nguyên công thức leo cao độ `1.0f + 0.05f * landed` từ `1.05x -> 1.50x` cực bắt tai!) \| Vol: `-2 dB` \| Cooldown: `35ms`, MaxVoices: `4`. | **3** | **Gem Clink Stream:** Transient sắc gọn `0.32 / 0.92`, Duration **12 ms** cho mỗi viên ngọc chạm đích *(Fallback: `LightImpact`)*. |
| `SFX_META_REWARD_POPUP` | `RewardInfoPopup.cs:250`, `BoosterUnlockPopup.cs:65`, `FishUnlockPopup.cs:202`. **[Đã có `Reward`]** | **780 ms** \| `400 Hz – 9.5 kHz` (Hợp âm Ngọc Khánh & Chuông Vàng tươi sáng `D5-F#5-A5-D6` chúc mừng nhận vật phẩm) \| Pitch: `±2%`, Vol: `0 dB`. | **2** | **Reward Chime:** `[0.50 / 0.75 @ 0ms]` → nghỉ `50ms` → `[0.80 / 0.90 @ 65ms]`, tổng **105 ms** *(Fallback: `Success`)*. |
| `SFX_META_SHOP_PURCHASE` | `ShopView.cs:276, 306, 328` & `NoAdsPopup.cs:55` (Mua Booster, Gem Pack, Dragon's Pass, No Ads). **[Đang dùng chung `Win`]** | **620 ms** \| `350 Hz – 8.8 kHz` (Tiếng túi gấm mở + ngọc quý ngân vang sang trọng, ngắn gọn hơn `WIN_FANFARE` để người chơi mua liên tiếp nhiều lần trong Shop không bị ngợp) \| Pitch: `±2%`, Vol: `0 dB`. | **2** | **Crisp Transaction:** `[0.60 / 0.85 @ 0ms]` → `[0.85 / 0.95 @ 60ms]`, tổng **95 ms** *(Fallback: `Success`)*. |
| `SFX_META_SPIN_PEG_TICK` | `LuckySpinPopup.cs:271` (`DoSpinAnimation` mỗi khi kim chỉ quẹt qua vách ngăn ô thưởng, `>= 50ms`). **[Đang dùng `UiClick`]** | **32 ms** \| `1.1 kHz – 4.5 kHz` (Tiếng thẻ tre đàn hồi gảy chốt gỗ *bamboo peg flick*, siêu ngắn để ở đầu vòng quay tốc độ cao 15–18 lần/giây nghe mượt như cò quay thật) \| Pitch: giảm nhẹ từ `1.12x -> 0.95x` khi bánh xe chậm dần! \| Cooldown: `45ms`, MaxVoices: `3`. | **4** | **Mechanical Detent:** Transient cực bén `0.28 / 0.95`, Duration **8 ms** mỗi chốt *(Ở những chốt cuối cùng khi bánh xe sắp dừng có thể tăng lên `0.45` tạo hồi hộp)*. |
| `SFX_META_CHEST_OPEN_SEQ` | `OpenChestPopup.cs:159-204` (`EpicChest_Open_ANIM` mở rương Bạc/Đồng 3D cho tới khi vật phẩm bay vọt lên đạt đỉnh `scale 1.2`). **[Chỉ có `Reward` ở cuối, thiếu đoạn mở rương]** | **1,150 ms (Đồng bộ theo Animator)** \| `120 Hz – 9.0 kHz` (`0.0s`: Tiếng bản lề gỗ-đồng bật mở + ánh sáng tụ khí rì rầm tăng dần cao độ → `Peak`: Nổ hào quang nối mượt vào `SFX_META_REWARD_POPUP`; Rương Bạc sáng và dày hơn Rương Đồng) \| Vol: `0 dB`. | **2** | **Chest Build & Burst:** Rung rền tăng dần khi nắp rương hé mở: Continuous `0.20 -> 0.65` trong **450 ms** → Đỉnh nổ `[0.92 / 0.90]` (**35 ms**) khi vật phẩm bay ra! |
| `SFX_META_CODEX_SLIDE` | `FishCollectionPanel.cs:590, 1001, 1020` (`SlideTransition` lướt qua lại giữa các chú cá trong Sổ Sưu Tầm `220ms`). **[Đang dùng `Splash`]** | **150 ms** \| `320 Hz – 2.5 kHz` (Tiếng lướt nước nhẹ êm như lật cuộn tranh lụa trên mặt hồ — giảm bớt transient "bõm" của `Splash` gameplay để lướt nhanh 10 con cá không bị ồn) \| Pitch: Next `1.04x`, Prev `0.96x`, Vol: `-3 dB`. | **4** | **Silk Scroll Glide:** Intensity `0.22`, Sharpness `0.45`, Duration **14 ms**. |
| `SFX_META_BLESSING_RITUAL` | `FishCollectionPanel.cs:1357-1488` (`GraftingRitualRoutine` — Nghi thức Chúc Phúc Thần Quang kéo dài `~2.5s`: cá ngự giữa màn hình, 2 vòng hào quang xoay `720°` và bùng nổ bậc `1/3, 2/3` hoặc Đắc Đạo `3/3`). **[Đang ghép thủ công `Splash` + `FishTap` + `DragonAscend`]** | **Chuỗi 3 pha đồng bộ:**<br>• **Pha Tụ Khí (`0.0s – 1.8s`):** Pad chuông xoay Tây Tạng & hào quang dâng cao độ liên tục (`220 Hz -> 4.5 kHz`) + 2 xung ngọc tại `0.6s` (`F#5`) và `1.25s` (`A5`).<br>• **Pha Kết Tinh Bậc 1 & 2 (`1.8s`):** Hợp âm ngọc tụ khí `D5-A5` (**550 ms**).<br>• **Pha Đắc Đạo Viên Mãn 3/3 (`1.8s`):** Tiếng Rồng ngân + Đại hồng chung + Đàn tranh bừng sáng **D6** (**1,400 ms**). | **1** | **Sacred Celestial Ritual:**<br>• `0.0s`: `[0.50 / 0.50, 30ms]`<br>• `0.6s – 1.8s`: Continuous dâng dần `0.18 -> 0.68` (Sharpness `0.30 -> 0.80`) điểm xuyết 2 xung tại `0.6s` & `1.25s`<br>• `1.8s (3/3 Climax)`: Cú nổ viên mãn `[1.00 / 0.95, 45ms]` + dư chấn ấm `250ms`! |
| `SFX_META_ZEN_POND_TOUCH` | `HomeScreen.cs:303-311` (`UpdateZenPond` khi người chơi chạm/vuốt mặt hồ Zen ở màn hình chính gọi 7 chú cá Koi bơi tới). **[Chưa có!]** | **130 ms** \| `450 Hz – 2.6 kHz` (Tiếng ngón tay khẩy nhẹ mặt nước tĩnh lặng *delicate zen droplet*, ngẫu nhiên 1 trong 5 nốt chuông nước ngũ cung cực khẽ) \| Vol: `-7 dB` \| Cooldown: `220ms`, MaxVoices: `2`. | **5** | **Feather Ripple:** Transient siêu mịn Intensity `0.15`, Sharpness `0.25`, Duration **10 ms** *(chỉ phát khi chạm mới `MouseButtonDown`, không rung liên tục khi rê tay ở Home)*. |

---

## 3. Adaptive BGM States & Mixing Rules

### 3.1. Sơ đồ Máy Trạng Thái Nhạc Nền (Adaptive BGM State Machine)

Thay vì chỉ có 2 bản nhạc rời rạc (`bgm_menu.mp3` và `bgm_game.mp3`) chuyển bằng fade trắng `0.25s -> 0.50s` như hiện tại trong `CarpAudioService.cs`, hệ thống BGM được nâng cấp thành mô hình **Vertical Stem Layering (Phối chồng lớp dọc)** kết hợp **State Crossfading (Chuyển cảnh ngang)** đồng bộ chặt với `GameState`, `FeverModeChangedEvent` và `PondDangerStateChangedEvent`:

```mermaid
stateDiagram-v2
    [*] --> BGM_MENU_ZEN : App Boot / HomeScreen.OnShow()

    state "BGM_MENU_ZEN (72 BPM - D Maj Pentatonic)" as BGM_MENU_ZEN
    BGM_MENU_ZEN --> BGM_CODEX_SANCTUARY : Mở FishCollectionPanel / Blessing Ritual
    BGM_CODEX_SANCTUARY --> BGM_MENU_ZEN : Đóng Sổ Sưu Tầm

    BGM_MENU_ZEN --> BGM_GAME_FLOW : Play Level (Crossfade 0.8s)

    state "IN-GAME ADAPTIVE MULTI-STEM (96 BPM Base)" as INGAME {
        BGM_GAME_FLOW : Stem A (Zen Bed + Guzheng)<br/>Normal Playing (Danger = 0)
        BGM_GAME_CLIMAX : Stem A + Stem B (Taiko Groove + Dizi Lead)<br/>Fever Overdrive (8/8) hoặc Combo >= 5
        BGM_GAME_DANGER : Stem A (LPF) + Stem C (Tense Pulse)<br/>Danger Level 1 & 2 ( <= 1 ô trống / LoseGrace)
        BGM_GAME_FOCUS : Low-Pass Filter 950Hz (-4 dB)<br/>Paused / Settings / Booster Targeting

        BGM_GAME_FLOW --> BGM_GAME_CLIMAX : FeverModeChanged(active=true) / Combo >= 5 (Fade-in Stem B 0.35s)
        BGM_GAME_CLIMAX --> BGM_GAME_FLOW : Hết Fever 4.0s & Combo nghỉ (Fade-out Stem B 1.2s)

        BGM_GAME_FLOW --> BGM_GAME_DANGER : PondDangerStateChanged(level >= 1) (Fade-in Stem C 0.4s)
        BGM_GAME_DANGER --> BGM_GAME_FLOW : Giải tỏa hồ trống >= 2 ô (Fade-out Stem C 0.8s)
        BGM_GAME_DANGER --> BGM_GAME_CLIMAX : Bật Booster cứu nguy / Nổ Fever! (Instant Lift 0.25s)

        BGM_GAME_FLOW --> BGM_GAME_FOCUS : SetPaused(true) / GameState.Targeting
        BGM_GAME_FOCUS --> BGM_GAME_FLOW : Resume / Booster Applied
    }

    INGAME --> BGM_RESULT_WIN : GameState.Won (Mute BGM 0.12s -> Win Stinger -> Victory Loop)
    INGAME --> BGM_RESULT_LOSE : GameState.Lost (Mute BGM 0.15s -> Lose Sigh -> Quiet Pond Ambience)

    BGM_RESULT_LOSE --> BGM_GAME_FLOW : Revive / Play On (SFX_RESULT_REVIVE_BLESS -> Drop-in Beat)
    BGM_RESULT_LOSE --> BGM_GAME_FLOW : Restart Level
    BGM_RESULT_WIN --> BGM_MENU_ZEN : Continue về Home (Crossfade 0.9s)
```

---

### 3.2. Đặc tả Chi tiết Từng Trạng Thái BGM & Quy tắc Chuyển Đổi (Crossfade Matrix)

| Trạng thái BGM | Cấu trúc Nhạc cụ & Không gian âm thanh (Stems) | Điều kiện Kích hoạt (Code Trigger) | Quy tắc Chuyển tiếp (Crossfade / Filter) |
| :--- | :--- | :--- | :--- |
| **1. `BGM_MENU_ZEN`** *(Menu & Shop)* | **72 BPM — D Major Pentatonic.** Đàn tranh Guzheng gảy thưa thoáng, tiếng nước suối róc rách khẽ ở nền (`-24 LUFS`), chuông gió tre và pad ấm. Khoảng lặng rộng để tôn tiếng chạm hồ Zen. | `HomeScreen.OnShow()` *(bao gồm cả khi mở các tab Shop, Daily Task, Lucky Spin)*. | • Từ `Boot`: Fade-in `1.0s` (`Ease.OutSine`).<br>• Từ `Victory`: Equal-power crossfade `0.9s`. |
| **2. `BGM_CODEX_SANCTUARY`** *(Sub-state của Menu)* | Giữ nguyên nhịp `BGM_MENU_ZEN` nhưng hạ nhẹ nhánh giai điệu chính `-3 dB` và đẩy nhẹ lớp Pad linh khí lung linh; khi chạy `GraftingRitualRoutine` (`2.5s`), duck BGM xuống `-9 dB` để tôn nghi thức Chúc Phúc. | Mở `FishCollectionPanel` / bấm nút `Grafting`. | • Fade EQ/Volume mềm trong `0.45s` (`SetUpdate(true)`), giữ nguyên pha nhịp (*phase-locked*) với nhạc Menu. |
| **3. `BGM_GAME_FLOW`** *(Gameplay Bình thường)* | **96 BPM — Stem A (Core Bed):** Bass pizzicato gỗ tròn trịa, nhịp gõ tre Mokugyo mảnh giữ nhịp điềm tĩnh, câu rải Guzheng/Kalimba gợi cảm giác dòng chảy thông suốt, không hối thúc nhưng có đà tiến. | `GameController.StartLevel()` / `GameHUD.OnShow()` khi `dangerLevel == 0` và `!IsFeverActive`. | • Từ `Menu`: Fade-out Menu `0.35s` song song đón `SFX_CORE_LEVEL_START`, sau `0.40s` Fade-in `BGM_GAME_FLOW` trong `0.65s`. |
| **4. `BGM_GAME_CLIMAX`** *(Cao trào / Fever / Cuối màn)* | **96 BPM Double-Time Feel — Stem A + Stem B (Climax Layer):** Bổ sung bộ gõ Taiko/Shaker lướt nhanh gấp đôi nhịp nền, sáo trúc Dizi bay bổng ở quãng cao và hợp âm hào quang vàng khi: <br>*(a)* Nổ **Dragon Pearl Fever** (`4.0s`), hoặc <br>*(b)* Chuỗi `_ascendCombo >= 5`, hoặc <br>*(c)* Chỉ còn `<= 2` Task cuối cùng trên bàn chơi! | `FeverModeChangedEvent(active: true)`, hoặc `_ascendCombo >= 5`, hoặc `TaskBoard` bước vào pha dứt điểm cuối màn. | • **Vào Climax:** Mở khóa âm lượng `Stem B` (đang chạy ngầm đồng bộ sample-accurate với `Stem A`) từ `0 -> 100%` chỉ trong **`0.30s`**.<br>• **Thoát Climax:** Giữ thêm `1.0s` dư âm hào hứng rồi mới fade-out `Stem B` mượt trong **`1.20s`** (`Ease.InOutSine`) để không tụt cảm xúc đột ngột. |
| **5. `BGM_GAME_DANGER`** *(Cảnh báo nguy hiểm)* | **Stem A (lọc bớt dải cao ấm áp) + Stem C (Tension Pulse):** Lớp nhịp trống tim trầm căng ở nốt `B2/F#3` và tiếng tre rung hồi hộp.<br>• `dangerLevel == 1` (còn 1 ô trống): `Stem C` ở mức `45%` âm lượng.<br>• `dangerLevel == 2` (`LoseGrace 1.2s`): `Stem C` tăng vọt lên `100%` + đẩy nhẹ pitch/LPF căng cứng hòa cùng `SFX_DANGER_GRACE_TICK`. | `PondDangerStateChangedEvent` (`dangerLevel == 1` hoặc `2`). | • **Vào Danger 1:** Crossfade `Stem C` lên `45%` trong **`0.40s`**.<br>• **Vào Danger 2 (`LoseGrace`):** Đẩy `Stem C` lên `100%` + hạ `Stem A` `-4 dB` trong **`0.15s`**.<br>• **Thoát nguy hiểm (Cứu thành công):** Cắt `Stem C` trong **`0.35s`** trả lại sự nhẹ nhõm tức thì! |
| **6. `BGM_GAME_FOCUS`** *(Tạm dừng / Ngắm Booster)* | Giữ nhạc nền đang phát nhưng áp dụng **Low-Pass Filter (`Cutoff = 900 Hz`)** + giảm âm lượng **`-4.5 dB`** tạo cảm giác "lặn nhẹ dưới mặt nước tĩnh tâm suy nghĩ". *(Lưu ý: Khi bật tốc độ `2x`, **KHÔNG** nhân `pitch` BGM theo `Time.timeScale` — chỉ nhích nhẹ pitch BGM lên `1.03x` hoặc đẩy `Stem B` ở mức `30%` để báo tốc độ nhanh mà vẫn êm tai).* | `GameState.Paused` (`SettingsPopup` mở trong trận) hoặc `GameState.Targeting` (đang chọn ô/cá cho Booster). | • Quét Low-Pass Filter & Volume trong **`0.20s`** (`unscaledTime`); mở lại nguyên trạng trong **`0.25s`** khi đóng Popup / thả xong Booster. |
| **7. `BGM_RESULT_WIN` & `BGM_RESULT_LOSE`** *(Kết thúc màn)* | • **Win:** Nhường trọn sân khấu cho `SFX_RESULT_WIN_FANFARE` (`2.1s`), sau đó ngân nhẹ lớp **Ambient Pad + Chuông gió chiến thắng** (`-18 LUFS`) trong lúc người chơi xem sao ở `VictoryPopup`.<br>• **Lose:** Ngắt nhịp trống, chỉ để lại tiếng nước mặt hồ tĩnh lặng và chuông gió xa xăm trong `FailedPopup` để thôi thúc quyết định *Play On (Revive)*. | `GameState.Won` / `GameState.Lost` (và khôi phục ngay về `BGM_GAME_FLOW` nếu gọi `Continue()`). | • **Khi Thắng/Thua:** Fade-out nhanh BGM Gameplay về `0` trong **`0.12s – 0.15s`** để Stinger Thắng/Thua nổ sạch tuyệt đối 100%.<br>• **Khi Hồi sinh (`Continue`):** Ngay sau đỉnh `SFX_RESULT_REVIVE_BLESS` (`0.45s`), fade-in `BGM_GAME_FLOW` trở lại trong **`0.50s`**. |

---

### 3.3. Quy Tắc Sidechain Ducking, Auto-Headroom & Quản Lý Đa Âm (Mixing Rules)

Hiện tại `CarpAudioService.cs` mới chỉ có 1 mức ducking cố định (`0.65x` ≈ `-3.7 dB`, Attack `80ms`, Hold `350ms`, Release `450ms`). Để bản phối đạt chuẩn AAA Mobile Casual (tương đương *Royal Match* / *Monument Valley*), cần áp dụng **Ma trận Ducking 4 Tầng (4-Tier Ducking Matrix)** kết hợp chuẩn âm lượng đầu ra:

#### A. Chuẩn Âm Lượng Đầu Ra (Loudness Targets)
* **Master Limiter Ceiling:** `-1.0 dBTP` (chống vỡ tiếng trên loa ngoài điện thoại).
* **BGM Target Loudness:** `-19 LUFS` (Menu) / `-17 LUFS` (Gameplay bình thường) / `-15.5 LUFS` (Fever Climax).
* **Core SFX Peak Range:** `-6 dBFS` đến `-3 dBFS` (luôn nổi cao hơn nền BGM từ `+6 dB` đến `+10 dB` ở dải tần trung cao `1.5–4 kHz`).

#### B. Ma Trận BGM Ducking 4 Tầng (4-Tier Ducking Rules)

| Tầng Ducking | Sự kiện Kích hoạt (Trigger Events) | Mức giảm BGM (Attenuation) | Attack (Lặn xuống) | Hold (Giữ nền) | Release (Hồi lại) | Ghi chú Kỹ thuật |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| **Tier S — Full Stage Cut** | `SFX_RESULT_WIN_FANFARE`, `SFX_RESULT_LOSE_SIGH` | **`-80 dB` (Mute / Fade 0)** | `120 ms` | Suốt Stinger | Chuyển sang Result Ambience | Ngắt hoàn toàn xung đột hòa âm giữa BGM đang chạy dở và bản nhạc Fanfare Thắng/Thua. |
| **Tier A — Deep Hero Duck** | `SFX_BOOST_DRAGON_STORM`, `SFX_COMBO_FEVER_IGNITE`, `SFX_RESULT_REVIVE_BLESS`, `SFX_META_BLESSING_RITUAL` (pha Climax 3/3) | **`-7.5 dB`** *(Volume × `0.42`)* | **`45 ms`** *(Linear nhanh)* | `500 ms` | **`650 ms`** *(Ease.OutSine)* | Nhường trọn dải Sub-bass & High-Shimmer cho các khoảnh khắc thần thoại bùng nổ nhất game. |
| **Tier B — Musical Accent Duck** | `SFX_CORE_TASK_COMPLETE`, `SFX_CORE_LEVEL_START`, `SFX_CORE_DIFFICULTY_ALERT`, `SFX_BOOST_VORTEX_SWIRL`, `SFX_BOOST_RAINBOW_BLESS`, `SFX_META_REWARD_POPUP`, `SFX_META_CHEST_OPEN_SEQ` | **`-4.0 dB`** *(Volume × `0.63`)* | **`70 ms`** | `300 ms` | **`450 ms`** *(Ease.OutQuad)* | Tương đương mức duck hiện tại của `CarpAudioService`, nhưng tối ưu lại Attack ngắn hơn (`70ms`) để nhường ngay phần đầu (*transient*) của tiếng đàn tranh/khánh ngọc. |
| **Tier C — Transparent Flow (No Volume Duck)** | `SFX_CORE_FISH_TAP`, `SFX_CORE_POND_SPLASH`, `SFX_CORE_FISH_TO_GATE`, `SFX_CORE_DRAGON_ASCEND`, `UI_BTN_TAP`, `SFX_META_COIN_FLY_LAND` | **`0 dB` (Không hạ BGM)** | — | — | — | **Tuyệt đối không duck BGM** cho các âm lặp từng giây để tránh hiệu ứng "bơm nhịp" (*pumping*) gây mệt tai; độ tách bạch đạt được nhờ **Spectral Slotting** (dọn hốc EQ `1.8–3.5 kHz` trên BGM). |

#### C. Quy Tắc Chống Đè Tiếng & Bảo Vệ Tai Người Chơi (Anti-Mud & Anti-Fatigue Rules)
1. **Harmonic Stagger (Giãn nhịp hòa âm tự động):** Giữ và mở rộng cơ chế rất hay sẵn có trong `CarpAudioService.cs`:
   * Khi `SFX_CORE_DRAGON_ASCEND` và `SFX_CORE_TASK_COMPLETE` kích hoạt cùng một frame (do con cá cuối cùng của ô nhiệm vụ vừa chạm cổng), trễ `TASK_COMPLETE` **`90 ms`**.
   * Khi `SFX_MECH_BAMBOO_UNLOCK` nổ dây chuyền ngay sau `TASK_COMPLETE`, trễ `BAMBOO_UNLOCK` thêm **`110 ms`** (tổng `200 ms` tính từ lúc cá chạm cổng) → Tạo thành một chuỗi arpeggio **3 nốt tự nhiên (`Chạm Cổng [0ms] → Xong Task [90ms] → Bung Khóa Tre [200ms]`)** nghe rõ từng sự kiện như một bản nhạc!
2. **Haptic Coalescing (Gộp xung rung chống tê tay):**
   * Thiết bị di động bị hiện tượng "nhòe motor" (*actuator mud*) nếu gọi 2 lệnh rung cách nhau `< 40 ms`.
   * Bộ điều phối `Haptics` cần có **cửa sổ chống chồng lấp `45 ms`**: nếu trong vòng `45 ms` có 2 yêu cầu rung cùng xảy ra (ví dụ `FISH_TO_GATE` chạm cổng trùng lúc người chơi vừa `FISH_TAP` ở làn dưới), hệ thống chỉ phát **xung có cường độ/ưu tiên cao hơn** thay vì gửi đúp 2 lệnh xuống phần cứng.
3. **Auto-Headroom Theo Nhóm Tần Số:** Khi `DragonStorm` cuốn 6–8 con cá bay lên cổng liên thanh cách nhau `100 ms`, áp dụng suy hao lũy tiến `-1.2 dB` cho mỗi voice `POND_SPLASH` / `DRAGON_ASCEND` chồng lên nhau từ con thứ 3 trở đi, giữ nguyên độ sáng cho nốt giai điệu `COMBO_ASCEND_CHAIN` để chuỗi thang âm Ngũ Cung luôn dẫn dắt cảm xúc rõ ràng nhất.

