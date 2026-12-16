# Hồ sơ Mô hình Machinations của Carp Flow

Thư mục này tập hợp đầy đủ bộ mô hình **Machinations** của dự án **Carp Flow: Fish Sort**, đồng bộ **100%** với cấu hình thực tế của Unity Build (`15/12/2026`).

---

## 1. Liên kết trực tuyến chính thức

- **Canvas Machinations trực tuyến:**
  https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9
- **Google Sheet Khảo sát & Tab Machinations:**
  https://docs.google.com/spreadsheets/d/14GPrqb3eNFLQJlKZ1xEneGp6peNEzLMAwDuFDG8S8QU/edit

---

## 2. Ba phân khu trên Canvas Machinations

1. **Phân khu 1: Core Gameplay Loop & 6 Cơ chế màn chơi (`CarpFlow_Machinations_CoreLoop_v3.clipboard.txt`, `Machinations_CoreLoop_CarpFlow.png`)**
   - Nguồn **2-4 Rãnh cá** (12-96 cá, 7 đơn sắc và 21 nhị sắc), qua 4 cổng chướng ngại hoạt động trên 120 màn: **Mây che** (L5+, 103 màn, trần 20), **Hang ngầm** (L20+, 91 màn, đặt theo `caveFrontCount` và tự tịnh tiến), **Khóa Tre** (L30+, 46 màn), **Cá nam châm** (L35+, 82 màn, kéo đàn 3-4 cá).
   - Bộ đệm **Hồ tròn động (PondCap 11-14 chỗ)** kết hợp tương tác **Ripple Swipe** (vuốt tăng tốc `x1.45` và đảo chiều bơi), bộ khớp **Converter 3:1**, vòng phản hồi dương **Dragon Pearl Overdrive** (tích 8 cá trong `< 2.0s` kích hoạt `4.0s` Fever `x2.0` tốc độ trả về Hồ tròn), **3 Booster** (Storm `80g`, Rainbow `100g`, Vortex `120g`) và nhánh quá tải `> 1.2s` sang **Hồi sinh (`Ads` hoặc `90/160g`, `+3 chỗ`)** hoặc **Kho Tim (`5/5`, trừ 1 khi thua)**.

2. **Phân khu 2: Hệ thống Kinh tế Gem, Hearts & 10 Cụm Meta (`CarpFlow_Machinations_Economy_v3.clipboard.txt`, `Machinations_EconomyV3_CarpFlow.png`)**
   - Bố cục 3 cột (Faucets, Core Pools & Random Gates, Sinks & Phản hồi Meta) gồm **10 cụm**:
     - Ví Gem khởi đầu `80 Gem`, thắng màn `Normal 8 / Bonus 15 / Hard 14 / SuperHard 25`, Starter Pack `$1.99` (`900g + 3x3 Booster`), 5 gói IAP (`180-4.800 Gem`).
     - Hệ thống Mạng chơi **Hearts (`5/5`, `+2` với Pass, hồi 30p hoặc nạp `60g`)**.
     - Kho 3 Booster (`80/100/120g` lẻ; gói Shop x3 `200/250/290g`; quà mở L5/10/15 là `2/1/1`; HUD Ads `2/ngày`).
     - **Lucky Spin 8 ô** (`1 Free + 2 Ads + 5x75g`) kèm **Lucky Bonus Chest** lặp mỗi `6 lượt` (`EV 32,5g`).
     - **Daily Missions** (`5` nhiệm vụ tích `100 Sao` mở `5 Rương Mốc = 60 Gem/ngày`) và **Win Streak Chest**.
     - Daily Gift (`EV 8,84g`), Bronze Chest (`2 Ads/ngày`, `EV 10,6g/lần`), Silver Chest (`130 Gem`).
     - **Chúc phúc Cá 3 bước chắc chắn 100%** (29 loài, tổng chi ròng 28 loài là `5.940 Gem`).
     - **Koi Sanctuary** (`4` loại thức ăn `30/80/150/280g`, Pellets miễn phí `5 + 3 Ads/ngày`) nâng **Aura Lv.1-5 (`+2%` đến `+12%` Gem thắng màn)**.
     - Dragon Pass (`$4.99`: `+450g` + `60g/ngày x 30`), 3 Theme Chương (`650g/1.000g`), Weekly Challenge (`100g/tuần` từ Seed/mã `CF1`).

3. **Phân khu 3: Mô phỏng dòng tiền 30 ngày (`CarpFlow_Machinations_Forecast_v3.clipboard.txt`)**
   - Hồ sơ F2P chuẩn (`8 thắng/ngày`, không IAP), khởi đầu `80 Gem`, giữ dương toàn bộ `30 ngày`:
     - **Ngày 1:** Thu `222,54g` ; Chi `153,50g` ; Tồn dư Ví = `149,04 Gem`
     - **Ngày 7:** Thu `1.867,64g` ; Chi `1.394,33g` ; Tồn dư Ví = `553,31 Gem`
     - **Ngày 15:** Thu `4.033,83g` ; Chi `3.899,00g` ; Tồn dư Ví = `214,83 Gem`
     - **Ngày 30:** Thu `8.089,01g` ; Chi `6.607,13g` ; Tồn dư Ví = `1.561,89 Gem` (đã bao gồm `650g` mở 1 Theme ở Tuần 4).

---

## 3. Danh mục 8 tệp trong thư mục Machinations (Drive)

| Tệp | Vai trò |
| --- | --- |
| `Machinations_CoreLoop_CarpFlow.png` | Sơ đồ Machinations Core Loop & 6 cơ chế màn chơi (1920x1080) |
| `Machinations_EconomyV3_CarpFlow.png` | Sơ đồ Machinations 10 cụm Meta Economy & Dòng tiền 30 ngày (1920x1080) |
| `Machinations_native_preview.png` | Ảnh chụp thực tế canvas 3 phân khu trên `my.machinations.io` |
| `Machinations_v3_Ban_dung.md` | Đặc tả chi tiết 3 phân khu, bảng mô phỏng 30 ngày và hướng dẫn vận hành |
| `CarpFlow_Machinations_CoreLoop_v3.clipboard.txt` | Dữ liệu clipboard import Phân khu 1 (Core Gameplay Loop) |
| `CarpFlow_Machinations_Economy_v3.clipboard.txt` | Dữ liệu clipboard import Phân khu 2 (10 cụm Meta Economy) |
| `CarpFlow_Machinations_Forecast_v3.clipboard.txt` | Dữ liệu clipboard import Phân khu 3 (Mô phỏng dòng tiền 30 ngày) |
| `README_Machinations.md` | Tệp tổng hợp liên kết và mục lục thư mục |
