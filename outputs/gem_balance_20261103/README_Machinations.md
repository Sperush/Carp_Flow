# Hồ sơ Mô hình Machinations của Carp Flow

Thư mục này tập hợp đầy đủ 2 tầng mô hình **Machinations** phục vụ cân bằng cơ chế màn chơi và hệ thống kinh tế Gem + Booster cho dự án **Carp Flow: Fish Sort**.

---

## 1. Liên kết trực tuyến chính thức

- **Canvas Machinations tương tác (Gem Economy v2)**:
  https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9
- **Google Sheet Kinh tế v2 (120 màn / mô phỏng 30 ngày)**:
  https://docs.google.com/spreadsheets/d/1vl9kpcYaJksX-afcLUfplTUNgmwALLt0WPLMD98pKKs/edit

---

## 2. Hai tầng mô hình trong bộ tài liệu

1. **Tầng 1: Core Gameplay Loop & 6 Cơ chế màn chơi** (`Machinations_CoreLoop_CarpFlow.png`)
   - Mô hình hóa luồng cá từ **2-4 Rãnh dọc** (`Source`, 12-96 cá) qua 4 cổng chướng ngại trên rãnh (`Mây che`, `Hang ngầm` tự tịnh tiến theo `caveFrontCount`, `Khóa Tre` mở theo Task, `Cá nam châm` kéo đàn 3-4 cá) vào **Hồ tròn động** (`Pool`, 11-14 chỗ).
   - Thể hiện bộ chuyển đổi **Khớp 3 cá cùng màu (`Converter` 3:1)**, điều kiện thua (`Drain`: đầy hồ quá 1.2 giây), vòng phản hồi dương (`Dragon Pearl Overdrive` x2 tốc độ), `State Trigger` mở Khóa Tre / trượt Hang ngầm, và điểm nối thưởng màn + hồi sinh sang tầng kinh tế Gem v2.

2. **Tầng 2: Hệ thống Kinh tế Gem & Booster v2 (30 ngày)** (`Machinations_native_preview.png`, `Machinations_v2_Ban_dung.md`)
   - Xây dựng trực tiếp trên canvas **CarpFlow - Gem Economy** gồm 8 cụm cơ chế: Thắng màn (Normal/Hard/SuperHard/Bonus) & 5 gói IAP, Kho 3 Booster (Storm 100 / Rainbow 120 / Vortex 150), Lucky Spin 8 ô (1 miễn phí + 1 ads + 3 trả phí 80 Gem/ngày), Daily Task & Gift, Rương Bronze/Silver, Hồi sinh Ads & Gem (100/150 Gem), Chúc phúc cá (7 Mono & 21 Bi), Dragon Pass & No Ads.
   - Đã chạy đối chiếu mô phỏng 30 ngày (hồ sơ 8 màn thắng/ngày, không tính IAP) giữa cấu hình **Hiện tại** và **Đề xuất**:
     - Ngày 1: `830,88` Gem (Hiện tại) so với `292,60` Gem (Đề xuất)
     - Ngày 30: `10.612,75` Gem (Hiện tại) so với `1.014,00` Gem (Đề xuất, giảm `90,4%` tồn dư lạm phát gem).

---

## 3. Danh mục tệp trong thư mục Machinations

| Tệp | Mục đích sử dụng |
| --- | --- |
| `Machinations_CoreLoop_CarpFlow.png` | Sơ đồ Machinations Core Loop & 6 chướng ngại màn chơi (1920x1080) |
| `Machinations_native_preview.png` | Ảnh chụp thực tế canvas tương tác trên `my.machinations.io` |
| `Machinations_v2_Ban_dung.md` | Đặc tả các cụm đã dựng trên canvas v2 và bảng kết quả đối chiếu 30 ngày |
| `Machinations_Carp_Flow_Blueprint.md` | Tài liệu thiết kế tổng thể node, gate, converter và công thức kinh tế |
| `CarpFlow_Machinations_v2.clipboard.txt` | Dữ liệu clipboard để dán tái tạo cụm tương tác vào Machinations Editor |
| `CarpFlow_Machinations_forecast.clipboard.txt` | Dữ liệu clipboard cụm đối chiếu 30 ngày (70 Register công thức) |
| `Carp_Flow_Economy_Manager.xlsx` | Bảng tính mô phỏng kinh tế 120 màn và cân bằng 30 ngày |
| `README_Machinations.md` | Tệp tổng hợp hướng dẫn và liên kết nhanh |
