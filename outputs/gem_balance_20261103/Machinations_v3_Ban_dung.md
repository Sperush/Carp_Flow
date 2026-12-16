# Đặc tả Mô hình Machinations Carp Flow (Unity Build 15/12/2026)

Tài liệu này mô tả cấu trúc 3 phân khu **Machinations** chính thức của **Carp Flow: Fish Sort**, đồng bộ **100%** với mã nguồn C# và toàn bộ tệp `.asset` thực tế trong dự án Unity.

---

## 1. Kiến trúc 3 phân khu trên Canvas `my.machinations.io`

Canvas trực tuyến https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9 được sắp xếp thành 3 phân khu độc lập từ trái sang phải, không chồng chéo và sẵn sàng **Play** kiểm thử:

| Phân khu | Vị trí | Nội dung chính | Tệp import |
| --- | --- | --- | --- |
| 1. Core Gameplay Loop | Bên trái | 2-4 Rãnh cá, 4 chướng ngại (Mây, Hang, Khóa Tre, Nam châm), Hồ tròn 11-14 chỗ, Ripple Swipe x1.45, Converter 3:1, Dragon Pearl Fever x2.0, 3 Booster, Hồi sinh & Tim 5/5 | `CarpFlow_Machinations_CoreLoop_v3.clipboard.txt` |
| 2. Hệ thống Kinh tế & Meta | Ở giữa | 10 cụm tài nguyên: Màn chơi/IAP/Starter, Hearts 5/5, 3 Booster Shop/HUD, Lucky Spin & Bonus Chest, Daily Missions & Streak, Gift/Bronze/Silver, Hồi sinh, Chúc phúc 3 bước 100%, Koi Sanctuary Food/Aura, Dragon Pass/Theme/Challenge | `CarpFlow_Machinations_Economy_v3.clipboard.txt` |
| 3. Mô phỏng Dòng tiền 30 ngày | Bên phải | Các Register công thức tính Tổng Thu Gem, Tổng Chi Gem và Tồn dư Ví Gem theo số màn thắng/ngày và tham số người chơi | `CarpFlow_Machinations_Forecast_v3.clipboard.txt` |

---

## 2. Thông số chuẩn đã đồng bộ từ Unity Assets

1. **EconomyConfig & 120 Level Assets:** Ví khởi đầu `80 Gem`; thưởng thắng màn `Normal 8 / Bonus 15 / Hard 14 / SuperHard 25 Gem`; Hồi sinh `+3 chỗ` tối đa 2 lần (`90g` lần 1, `160g` lần 2); Mạng chơi `5 Tim` (`+2` với Pass), hồi `30p/Tim` (nhanh `2x` với Pass), nạp đầy `60 Gem`.
2. **BoosterConfig & ShopCatalog:** Booster lẻ trên HUD `80 / 100 / 120 Gem`, gói Shop x3 `200 / 250 / 290 Gem`, quà mở khóa tại `L5 / L10 / L15` là `2 / 1 / 1`, HUD Ads tối đa `2 lượt/ngày`. Starter Pack `$1.99` (`900g + 3x3 Booster + 20 Free Ads`); Dragon Pass `$4.99` (`+450g` ngay + `60g/ngày x 30`); 5 gói IAP (`180 / 1.000 / 2.150 / 3.400 / 4.800 Gem`).
3. **DailyTaskConfig & LuckySpinConfig:** `5` nhiệm vụ ngày tích `100 Sao` mở `5 Rương Mốc (5+10+10+15+20 = 60 Gem/ngày)` kèm `Win Streak Chest`. Lucky Spin 8 ô (`1 Free + 2 Ads + 5x75g`, `EV 11,75g/lượt`) kèm **Lucky Bonus Chest** lặp mỗi `6 lượt` (`EV 32,5g/rương`).
4. **FishCollectionConfig & KoiFoodConfig:** `29 loài` cá (`1` Ngũ sắc Đặc biệt `+40g` nhận ở Spin `7%`, `7` Đơn sắc, `21` Nhị sắc); Chúc phúc **3 bước chắc chắn 100%** (`60..420g`, tổng chi ròng 28 loài là `5.940 Gem`). Koi Sanctuary gồm `4` loại thức ăn (`30/80/150/280g`, Pellets miễn phí `5 + 3 Ads/ngày`) nâng **Aura Lv.1-5 (`+2%` đến `+12%` Gem thắng màn)**.
5. **ChapterMonetization & Weekly Challenge:** `3` Theme chương (`650g` ưu đãi 24h hoặc `1.000g` Shop) và **Weekly Challenge** (mở L16+, `5` ải sinh từ Seed/mã `CF1`, thưởng `100 Gem/tuần`).

---

## 3. Kết quả mô phỏng dòng tiền 30 ngày (8 màn thắng/ngày, F2P)

| Mốc mô phỏng | Số màn thắng | Tổng Thu Gem (Lũy kế) | Tổng Chi Gem (Lũy kế) | Tồn dư Ví Gem |
| --- | ---: | ---: | ---: | ---: |
| Ngày 1 | 8 | 222,54 Gem | 153,50 Gem | 149,04 Gem |
| Ngày 7 | 56 | 1.867,64 Gem | 1.394,33 Gem | 553,31 Gem |
| Ngày 15 | 120 | 4.033,83 Gem | 3.899,00 Gem | 214,83 Gem |
| Ngày 30 | 240 | 8.089,01 Gem | 6.607,13 Gem | 1.561,89 Gem |

- Ở Ngày 15 (khi người chơi mở khóa hết 28 loài cá tại L116), ví F2P giữ ngưỡng dương `214,83 Gem`, đảm bảo không âm ví ở bất kỳ ngày nào từ Ngày 1 đến Ngày 30.
- Ở Tuần 4 (Ngày 26), ví đủ tích lũy chi `650 Gem` mua 1 Theme chương và kết thúc Ngày 30 ở mức `1.561,89 Gem`.

---

## 4. Hướng dẫn kiểm thử trên `my.machinations.io`

1. Mở [CarpFlow - Gem Economy](https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9) và phóng to phân khu muốn kiểm thử.
2. Bấm **Play** để bấm các nút hành động có biểu tượng bàn tay ở Phân khu 1 & 2, hoặc bấm **EV +1 ngày / EV +30 ngày** ở Phân khu 3 để theo dõi đồ thị dòng tiền.
3. Để khôi phục về trạng thái mặc định (`Ví Gem = 80`, `EV ngày = 0`), bấm nút **Reset** trên thanh dưới.
