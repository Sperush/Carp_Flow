# Đặc tả Kỹ thuật: Level Code (`CF1`) & Cơ chế Hang Ngầm Tự Tịnh Tiến (`caveFrontCount`)

Tài liệu này mô tả chi tiết hai tính năng cốt lõi được đồng bộ giữa **Runtime Game (`CarpFlow`)**, **Unity Editor**, **Firebase Remote Config (LiveOps)** và **công cụ xếp màn (`CarpFlow_LevelTool`)**.

---

## 1. Tổng quan & Mục tiêu thiết kế

1. **Mã màn chơi chuẩn `CF1` (Full Binary Snapshot)**
   - Chỉ với **1 chuỗi ký tự duy nhất (`CF1...`)** đưa lên Firebase Remote Config, client tái tạo **chính xác 100%** từng task, từng rãnh và từng con cá (bao gồm cả màn sinh tự động từ `LevelGenerator`, màn xếp tay trên `CarpFlow_LevelTool`, hoặc màn sinh theo seed rồi chỉnh sửa thủ công).
   - Loại bỏ giới hạn của việc chỉ gửi `seed`: mọi chỉnh sửa tay đều được đóng gói nguyên vẹn vào chuỗi ngắn gọn (~30 đến 180 ký tự Base64Url) kèm kiểm tra toàn vẹn CRC16-CCITT.

2. **Hang ngầm đặt linh hoạt & tự tịnh tiến (`caveFrontCount`)**
   - Khắc phục sai lệch trước đây khi công cụ xếp màn cố định Hang ở cuối rãnh: trong gameplay thực tế, Hang (`Underwater Cave`) có thể đặt ở **bất kỳ vị trí nào trong rãnh** (sau 1 cá đầu hoặc giữa/cuối phần cá lộ mặt).
   - Khi các cá phía trước Hang nhảy vào hồ, Hang tự động tịnh tiến mượt lên đầu rãnh, đẩy từng cá ẩn ra trước, rồi mới đóng lại để dãy cá phía sau Hang tiếp tục trượt lên.

---

## 2. Định dạng mã Level Code `CF1`

Cài đặt tại `Assets/CarpFlow/Scripts/Runtime/Data/LevelCodeCodec.cs` (`namespace CarpFlow`).

### 2.1 Cấu trúc khung gói tin (Wire Format)

```
Mã chuỗi = "CF1" + Base64Url([flags (1 byte)] + [body (N bytes)] + [CRC16-CCITT Big-Endian (2 bytes)])
```

- **Prefix**: `"CF1"` (`FormatVersion = 1`).
- **Encoding**: Base64Url chuẩn RFC 4648 (`+` -> `-`, `/` -> `_`, bỏ dấu đệm `=`), an toàn khi nhúng vào JSON hoặc CSV.
- **Flags (1 byte)**:
  - Bit `0x01` (`FlagCompressed`): `1` nếu `body` được nén bằng `DeflateStream(CompressionLevel.Optimal)` (chỉ bật khi kích thước sau nén nhỏ hơn raw); `0` nếu giữ nguyên `rawPayload`.
  - Giới hạn an toàn giải nén: `MaxCompressedOutputBytes = 8192` bytes.
- **Checksum CRC16-CCITT (2 bytes cuối, Big-Endian)**:
  - Đa thức `0x1021`, giá trị khởi tạo `0xFFFF`, tính trên `(FormatVersion, flags, body)`.
  - Mọi lỗi thiếu ký tự, dư ký tự hoặc gõ nhầm đều bị từ chối ngay trước khi giải nén hoặc cấp phát `ScriptableObject`.

### 2.2 Cấu trúc Payload nhị phân (bên trong `body` sau giải nén)

1. **Header màn chơi (6 bytes)**:
   - `levelNumber`: `uint16` (`1..65535`).
   - `header`: `1 byte` đóng gói bit:
     - bits `0..1`: `LevelDifficulty` (`0..3`: Bonus, Normal, Hard, SuperHard).
     - bits `2..3`: `slotCount - 2` (`0..2` tương ứng `2..4` ô Task).
     - bits `4..5`: `laneCount - 1` (`0..3` tương ứng `1..4` rãnh).
   - `pondCapacity`: `uint8` (`6..20`).
   - `rewardGems`: `uint16`.
   - `taskCount`: `uint8` (`1..255`).

2. **Danh sách Task (`taskCount` phần tử)**:
   - `ColorToIndex(KoiColor)` chuẩn hóa màu thành chỉ số 5-bit (`0..27`):
     - `0..6`: 7 màu đơn sắc (`KoiColor.Mono(0..6)`).
     - `7..27`: 21 loài nhị sắc (`KoiColor.Bi(a, b)` với `a < b`).
   - Đóng gói:
     - Nếu `count` nằm trong `1..7`: ghi **1 byte** `(cIdx | (count << 5))`.
     - Nếu `count > 7`: ghi byte `(cIdx | 0)` theo sau bởi `1 byte` chứa `count`.

3. **Danh sách Rãnh (`laneCount` phần tử)**:
   - `fishCount`: `uint8` (`0..255`).
   - `caveCount`: `uint8` (`0..fishCount`).
   - Nếu `caveCount > 0`: ghi thêm `caveFrontCount` (`uint8`, `ResolvedCaveFrontCount`).
   - `bambooTask`: `sbyte` (`-1` nếu không khóa, hoặc chỉ số task `0..127`).
   - `jadeSluiceState`: `uint8` (`0`: không có, `1`: mở đầu màn, `2`: đóng đầu màn).
   - Từng `FishSpec` (`fishCount` phần tử theo thứ tự mảng `lane.fish`):
     - `1 byte` `packed = cIdx (bits 0..4) | cloud (0x20) | resonanceBubble (0x40) | hasMagnetic (0x80)`.
     - Nếu `hasMagnetic` bật (`magneticSchoolCount > 1`): ghi thêm `1 byte` chứa `magneticSchoolCount` (`2..255`).

### 2.3 Public API

- `LevelCodeCodec.Encode(LevelDefinition def)` và overload `Encode(levelNumber, difficulty, pondCapacity, slotCount, rewardGems, tasks, lanes)`
- `LevelCodeCodec.TryDecode(string code, out DecodedLevel decoded, out string error)`
- `LevelCodeCodec.TryDecodeToDefinition(string code, out LevelDefinition def, out string error, int? levelNumberOverride = null)` (tự tạo `LevelDefinition` tạm và chạy `def.Validate()`).
- `DecodedLevel.ApplyTo(LevelDefinition target, int? levelNumberOverride = null)`

---

## 3. Tích hợp Firebase Remote Config & LiveOps

### 3.1 Remote Keys (`RemoteKeys.cs` & `remoteconfig.template.json`)

| Key Firebase | Tham chiếu C# | Định dạng hỗ trợ | Giá trị mặc định |
| --- | --- | --- | --- |
| `level_code_overrides` | `RemoteKeys.LevelCodeOverrides` | JSON object `{"10":"CF1..."}` hoặc danh sách `10:CF1...,60:CF1...` (phân tách `,` / `;` / xuống dòng) | `""` |
| `challenge_level_codes` | `RemoteKeys.ChallengeLevelCodes` | Map theo chặng `{"1":"CF1..."}` hoặc danh sách tuần tự 5 mã `CF1...,CF1...` cho Chặng 1 đến 5 | `""` |

### 3.2 Bộ phân giải & Cache (`LevelCodeRemoteResolver.cs`)

- `Assets/CarpFlow/Scripts/Runtime/RemoteConfig/LevelCodeRemoteResolver.cs`:
  - Theo dõi chuỗi raw hiện tại của `RemoteKeys.LevelCodeOverrides` và `RemoteKeys.ChallengeLevelCodes`.
  - Chỉ parse lại khi chuỗi Remote Config thay đổi; các `LevelDefinition` runtime cũ được giải phóng ngay (`Destroy` / `DestroyImmediate`).
  - Nếu một mã bị lỗi (sai CRC, vượt ngưỡng `Validate()`), ghi `Debug.LogWarning`, đánh dấu bỏ qua mã lỗi đó để tránh parse lặp và tự fallback về asset/seed gốc.

### 3.3 Thứ tự ưu tiên tải màn trong Game

- **Màn tuyến chính (`LevelCurveService.Get(int levelNumber)`)**:
  1. Kiểm tra `LevelCodeRemoteResolver.TryGetLevelOverride(levelNumber, out var remoteDef)` trước.
  2. Nếu không có override hợp lệ, tải từ `Current.Get(levelNumber)` (asset curve đang chọn).
- **Weekly Challenge (`ProgressService.GetChallengeDefinition(int stage)`)**:
  1. Kiểm tra `LevelCodeRemoteResolver.TryGetChallengeOverride(clampedStage, out var remoteDef)` trước.
  2. Nếu không có override hợp lệ, sinh động bằng `ChallengeLevelGenerator.Generate(clampedStage, seed, spotlight)`.

### 3.4 Xuất / Nhập nhanh trong Editor & Tool

- **Unity Inspector (`Assets/CarpFlow/Scripts/Editor/LevelDefinitionEditor.cs`)**:
  - Tự động hiển thị khung **LiveOps Level Code (CF1 Full Snapshot)** dưới Inspector của mọi `LevelDefinition` asset.
  - Có nút `Copy Level Code`, `Copy Remote Map Entry` (tạo sẵn `"<level>":"CF1..."`) và ô `Import Level Code` (hỗ trợ `Undo.RecordObject`).
- **CarpFlow_LevelTool (`TopToolbarView`, `ModalAndToastView`, `LevelToolApp`)**:
  - Nút **`Mã CF1`** trên thanh công cụ mở `CodeModal` (`OpenLevelCodeModal()` -> `modals.ShowLevelCode(...)`), hiển thị độ dài chuỗi hiện tại, nút copy nhanh và ô dán mã để nạp ngay vào trình biên tập.

---

## 4. Cơ chế Hang Ngầm Đặt Vị Trí Linh Hoạt & Tự Tịnh Tiến (`caveFrontCount`)

### 4.1 Dữ liệu chuẩn (`LaneSpec` trong `LevelDefinition.cs`)

- `caveCount`: số lượng `N` cá ẩn trong Hang (luôn lưu ở `N` phần tử cuối danh sách `lane.fish`).
- `caveFrontCount`: số lượng cá lộ mặt nằm **phía trước** Hang ở thời điểm bắt đầu màn:
  - `caveFrontCount == 0` (toàn bộ 120 file `Level_xxx.asset` cũ): `ResolvedCaveFrontCount` quy đổi về `1` khi `caveCount > 0 && VisibleFishCount > 0` (giữ nguyên hành vi Hang ở ô thứ 2 ngay sau cá đầu rãnh).
  - `1 <= caveFrontCount <= VisibleFishCount`: Hang nằm sau `caveFrontCount` cá đầu tiên và trước `VisibleFishCount - caveFrontCount` cá còn lại phía sau Hang.
- **Single Source of Truth**:
  - `LaneSpec.VisibleFishCount` = `fish.Count - Clamp(caveCount, 0, fish.Count)`
  - `LaneSpec.ResolvedCaveFrontCount` = vị trí slot bắt đầu của Hang (`0` nếu không có Hang)
  - `LaneSpec.BuildEffectiveReleaseOrder()` trả về đúng thứ tự cá ra rãnh ngoài gameplay: `[cá trước Hang] -> [cá trong Hang H1..HM] -> [cá sau Hang]`.

### 4.2 Đồng bộ Gameplay, Vault, Evaluator & Level Tool

1. **Gameplay (`Lane.cs`, `LaneMechanics.cs`, `GameController.cs`)**:
   - `Lane` gọi `m.OnFishRemovedAt(idx)` mỗi khi cá bị rút khỏi `Queue` hoặc `Pending` (`PopHead`, `Remove`, `PopPendingAt`).
   - `CaveMechanic` giữ biến `_frontRemaining` (khởi tạo = `Lane.Spec.ResolvedCaveFrontCount`) và khai báo `ReservedSlot = _closed ? -1 : Mathf.Max(1, _frontRemaining)`.
   - Khi cá phía trước Hang rời đi (`queueOrPendingIndex < _frontRemaining`), `_frontRemaining` giảm `1` và `SyncViewPosition(animate: true)` tịnh tiến Hang mượt lên bằng DOTween (`0.22s`, `Ease.OutQuad`). Nếu `ReservedSlot >= Lane.MaxVisibleFish`, Hang tạm ẩn cho đến khi trượt vào vùng nhìn.
   - Khi `_frontRemaining == 0`, Hang lần lượt nhả từng cá ẩn ra đầu rãnh (`Emit`), đặt lại `_frontRemaining = 1` cho đến khi `Lane.Hidden.Count == 0` rồi gọi `Close()`, cho phép dãy cá phía sau Hang trượt nối tiếp lên trên.
   - Booster Dragon Storm trong `GameController.cs` sử dụng `lane.GetCaveWorldPos()` để hút cá theo đúng vị trí Hang thực tế thay vì cố định `SlotPos(1)`.
2. **Mã hóa Vault & Đánh giá độ khó**:
   - `VaultDataHydrator.cs` tuần tự hóa thêm `lane.caveFrontCount` trong cả `WriteLevelDefinition` và `ReadLevelDefinition`.
   - `LevelDifficultyEvaluatorEditor.cs` đọc `caveFrontCount` vào `LaneSim` và cập nhật `caveFrontRemaining[]` khi chạy bot mô phỏng `SimulateEpisode`.
   - `ActionLog.cs` dùng `JsonUtility.ToJson(def)` nên `LevelHash` tự động phản ánh `caveFrontCount`.
3. **Công cụ xếp màn (`CarpFlow_LevelTool`)**:
   - `LaneBoardView` + `LaneColumnView` + `FishCardView` hiển thị đúng thứ tự gameplay thực tế: `Front` -> `CaveDivider` (kèm nút **`▲` / `▼`** gọi `ShiftLaneCavePosition`) -> `Cave (H1..HM)` -> `CaveEndDivider` -> `Back`.
   - Kéo thả thẻ cá dùng `MoveFishByDisplayOrder` để tự cập nhật lại phần Front / Cave / Back tương ứng.
   - `LevelPlaytestSimulator` lưu `CaveFrontRemaining` trong snapshot Undo và mô phỏng chuẩn từng bước trượt Hang lên đầu rãnh.
   - `LevelSolver` giải màn dựa trên `LaneSpec.BuildEffectiveReleaseOrder()`; `LevelValidator` cảnh báo nếu đàn `MagneticSchool` nằm trong Hang hoặc vắt ngang ranh giới Hang.
   - `LevelJsonSerializer` hỗ trợ `caveFrontCount` cho cả định dạng JSON Tool và Unity `.asset` YAML.

---

## 5. Quy trình quản lý nhánh Git (`Tool` & `main`)

| Nhánh | Mục đích | `ProjectSettings/EditorBuildSettings.asset` | Luồng cập nhật |
| --- | --- | --- | --- |
| `Tool` | Phát triển & build công cụ `CarpFlow_LevelTool` (Windows Standalone) | Chỉ bật `Assets/CarpFlow_LevelTool/Scenes/CarpFlow_LevelTool.unity` | Implement code, re-bake scene, chạy `LevelToolVerificationRunner.RunAutomatedLogicTests()`, commit sạch trên `Tool` |
| `main` | Game chính & phát hành Android APK/AAB | Bật `CarpFlow_Loading_V4.unity` và `CarpFlow_Main_V4.unity` | `git cherry-pick` commit từ `Tool` sang `main` (giữ nguyên `EditorBuildSettings.asset` của `main`), chuyển Build Target sang Android và build APK |
