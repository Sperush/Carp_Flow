# Carp Flow: bản thiết kế mô hình Machinations

Trạng thái: bản thiết kế phạm vi đầy đủ; file này không phải định dạng import trực tiếp. Ngày 04/11/2026 đã lưu một bản native tương tác rút gọn lên Machinations. Xem `Machinations_Huong_dan.md` cùng thư mục để biết link, phạm vi đã dựng, kiểm tra thực tế và phần còn thiếu; không coi toàn bộ blueprint dưới đây là đã triển khai.

Nguồn: Google Sheet kinh tế v2, snapshot Unity ngày 03/11/2026. Hai cấu hình Hiện tại và Đề xuất phải được giữ riêng. Không thay đổi code/asset Unity trong công việc này.

## 1. Ba câu hỏi cần nhìn thấy trên canvas

1. Gem đến từ những nguồn nào và nguồn nào tạo dư quá nhiều?
2. Gem được đổi thành lợi ích gì: booster, hồi sinh, quay hoặc rương?
3. Booster miễn phí và chúc phúc ngẫu nhiên thay đổi số gem còn lại như thế nào?

Không vẽ mỗi cột trong spreadsheet thành một node. Chỉ đưa các cơ chế và tài nguyên thực sự lên canvas, thêm các tham số điều khiển bên cạnh cơ chế tương ứng.

## 2. Chia thành ba sơ đồ để dễ đọc

### Sơ đồ A: tổng quan, tương tác bằng từng hành động

Ví gem ở giữa. Bên trái là thắng màn, task/gift, quảng cáo và IAP. Bên phải là mua booster, hồi sinh, Silver và lượt quay mua. Phía dưới là ba kho booster và đường tiêu khi dùng. Chúc phúc là một module riêng.

Mỗi lần bấm là một hành động; không gọi một lần bấm là một ngày. Sơ đồ này dùng để học và kiểm tra dòng tài nguyên.

### Sơ đồ B: chi tiết thưởng ngẫu nhiên và chúc phúc

Hiện rõ Random Gate, từng nhánh xác suất và phần thưởng. Chạy từng bước để thấy một lần quay chỉ nhận một món, còn chúc phúc thất bại vẫn mất phí.

### Sơ đồ C: mô phỏng 30 ngày và so trước–sau

Dùng một bộ điều phối ngày; các hành động trong ngày được xử lý theo thứ tự xác định. Đừng giả định tất cả Sources tự chạy đồng thời là đúng cùng thứ tự với spreadsheet.

Hai lựa chọn cần ghi rõ trong model:

- Bản EV để đối chiếu spreadsheet: có thể dùng số lẻ, tham số phải cho phép tài nguyên thập phân khi cần. Một ngày là một chu kỳ đã hoàn thành các pha nhận/dùng/mua. Kiểm tra thời điểm cập nhật node bằng chạy từng bước.
- Bản ngẫu nhiên: dùng lượt hành động nguyên và Random Gate. Thống kê nhiều lần chạy; không ép một lần chạy phải bằng 1.014 gem.

Không trộn EV 15,8 gem/spin và thưởng ngẫu nhiên của chính lượt quay đó: nếu cộng cả hai thì nhân đôi phần thưởng.

## 3. Sơ đồ khái niệm

```mermaid
flowchart LR
  WIN[Thắng màn] --> GEM((Ví gem: 200))
  TASK[Task và Daily Gift] --> GEM
  IAP[IAP: tiền thật đổi gem] --> GEM
  ADS[Xem quảng cáo] --> RND{Quà theo pool}
  RND --> GEM
  RND --> INV[Kho 3 loại booster]
  GEM --> BUY[Đổi gem lấy booster]
  BUY --> INV
  INV --> USE[Tiêu khi dùng booster]
  GEM --> REV[Hồi sinh bằng gem]
  GEM --> SPIN[Quay / mở Silver]
  SPIN --> RND
  GEM --> BLESS[Trả phí chúc phúc]
  BLESS --> CHANCE{Thành công?}
  CHANCE -->|Có| CLAIM[Thưởng gem một lần và cá hoàn tất]
  CLAIM --> GEM
  CHANCE -->|Không| RETRY[Cá còn có thể thử lại]
  RETRY -.-> BLESS
```

Sơ đồ trên chỉ chỉ ra quan hệ. Các pool Spin, Bronze, Silver, Task và Gift là các Random Gate riêng, không dùng một gate chung trong mô hình chạy thật.

## 4. Quy ước node khi dựng

| Thành phần | Loại node dự kiến | Ý nghĩa |
|---|---|---|
| Ví gem | Pool | Bắt đầu 200 gem. Các giao dịch thu phí phải lấy gem ở đây. |
| Kho Storm / Rainbow / Vortex | 3 Pool riêng | Mỗi token là một lần dùng booster. |
| Tặng gem cố định | Source | Chỉ được kích hoạt khi sự kiện tương ứng thành công/đã claim. |
| Dùng booster | Drain | Lấy 1 booster từ đúng kho. |
| Mua booster | Converter | Lấy đủ giá gem và một yêu cầu mua, tạo đúng 1 booster. |
| Chọn quà ngẫu nhiên | Random Gate | Một lượt vào một nhánh; trọng số không bị hiểu là giá trị quà. |
| Đổi vé kết quả thành quà | Converter | Một vé thắng -> số lượng gem/booster đã cấu hình. |
| Giá, quota, số màn, tỷ trọng | Register / Custom Variable | Tham số và bộ đếm; cần liên kết đúng biến trong formula của node đích. |
| Cá chưa chúc phúc / đã hoàn tất | Pool riêng | Đảm bảo một cá chỉ nhận thưởng một lần. |
| Nhu cầu bị chặn do thiếu gem | Counter / Pool theo dõi | Đo giao dịch muốn mua nhưng chưa thanh toán được. |

Các lựa chọn trigger/action cụ thể phải được kiểm tra trong giao diện phiên bản Machinations đang dùng. Không coi tên node trong tài liệu này là một schema import được xác thực.

## 5. Tham số quan trọng trước–sau

| Cơ chế | Hiện tại | Đề xuất trong sheet |
|---|---|---|
| Gem ban đầu | 200 | 200 |
| Normal / Hard / Boss / Bonus theo ý đồ | 15 / 25 / 50 / 30 | 18 / 28 / 55 / 33 |
| Giá Shop: Storm / Rainbow / Vortex | 100 / 120 / 150 | 100 / 120 / 150 |
| Giá mua trên HUD | 100 cho mọi loại | Theo từng loại như Shop |
| Quà mở khóa booster | 3 mỗi loại tại ngưỡng 5 / 10 / 15 | Giữ nguyên |
| Bonus đủ 4 daily task | 200 gem | 20 gem |
| Free spin / ngày | 1 | 1 |
| Spin ads tối đa / ngày | 3 | 1 |
| Spin mua gem | Chưa có | 80 gem/lượt, tối đa 3/ngày |
| Bronze ads tối đa / ngày | 3 | 1 |
| Silver Chest | 300 gem, một booster ngẫu nhiên | 120 gem, một món trong pool mới |
| HUD booster ads | Chưa có cap trong nhánh code đã đọc | Tổng tối đa 1 booster/ngày, chỉ khi thiếu |
| Hồi sinh gem lần 1 / lần 2 | Chưa có | 100 / 150 gem |
| Hồi sinh quảng cáo | Có, không trừ gem | Giữ luồng riêng, không tự thu phí gem |
| Dragon Pass | 100 gem/ngày, code chưa có expiry | 100 gem/ngày, dự kiến 30 ngày |
| Chúc phúc đơn sắc | 50%, phí 20, thưởng 20 | 50%, phí 30, thưởng 20 |
| Chúc phúc nhị sắc | 40%, phí 30, thưởng 30 | 50%, phí 50, thưởng 30 |

“Đề xuất” không có nghĩa các cơ chế mới đã được triển khai trong game.

## 6. Module Random Gate

Các bảng sau dùng chung một kiểu biểu diễn: 1 vé hành động -> Random Gate -> 1 vé kết quả -> Converter phát đúng phần thưởng. Không cho vé quay chảy thẳng vào ví gem theo tỷ lệ 1:1.

### Spin đề xuất

| Kết quả | Trọng số | Xác suất | Quà khi trúng |
|---|---:|---:|---:|
| Gem nhỏ | 30 | 30% | 10 gem |
| Storm | 17 | 17% | 1 |
| Gem vừa | 20 | 20% | 30 gem |
| Rainbow booster | 13 | 13% | 1 |
| Gem lớn | 8 | 8% | 60 gem |
| Vortex | 9 | 9% | 1 |
| Gem jackpot | 2 | 2% | 100 gem |
| Cá hiếm | 1 | 1% | 1 cá sưu tập |

EV gem = 10×30% + 30×20% + 60×8% + 100×2% = 15,8.

EV booster = 0,17 Storm + 0,13 Rainbow + 0,09 Vortex mỗi lượt. Cá hiếm không được tự quy đổi thành gem. Cần chốt cách xử lý cá trùng.

Pool hiện tại vẫn có 8 ô nhưng là 5 ô gem và 3 ô booster; phải dùng đúng cấu hình cũ khi dựng baseline.

### Các pool đề xuất khác

| Pool | Các nhánh |
|---|---|
| Task | 20 gem:25%; 30 gem:20%; 50 gem:5%; Storm:17%; Rainbow:17%; Vortex:16% |
| Gift | 30 gem:50%; Storm:17%; Rainbow:17%; Vortex:16% |
| Bronze | 30 gem:60%; Storm:40% |
| Silver | Storm:30%; Rainbow:25%; Vortex:15%; 20 gem:30% |

Task baseline khác đề xuất: chọn 4 trong 7 template không lặp, reward gắn với template. Bản ngẫu nhiên chính xác phải mô phỏng chọn template không lặp và điều kiện hoàn tất. Bản EV có thể dùng 360/7 gem cho mỗi task claim, với giả định các template được claim không bị thiên lệch.

## 7. Module chúc phúc: không thưởng vô hạn

Mỗi nhóm đơn sắc/nhị sắc có pool cá chưa hoàn tất riêng.

1. Khi thắng màn mở cá, đưa đúng cá mới đủ điều kiện vào pool. Tổng 7 đơn sắc và 21 nhị sắc.
2. Một lần thử cần đủ giá gem và 1 cá chưa hoàn tất. Dùng giao dịch có đủ cả hai đầu vào rồi mới tạo vé thử.
3. Random Gate rẽ theo tỷ lệ thành công tương ứng.
4. Nhánh thất bại đưa cá về pool có thể thử lại. Gem đã trả không hoàn lại.
5. Nhánh thành công tiêu vé thành công, cộng thưởng gem đúng một lần và đưa 1 token vào pool cá hoàn tất. Cá đó không quay lại pool có thể thử.

Ví dụ đề xuất đơn sắc: phí30, xác suất50%, thưởng20. Chi phí trung bình gộp là30/0,5=60; net tiêu40gem/cá. Một người chơi cụ thể có thể mất30,60,90... trước thưởng.

Trong bản chạy ngẫu nhiên, giữ danh tính/tier cá và không nhầm token một lần thử với token một cá.

## 8. IAP và quảng cáo

- IAP là hành động mua bằng tiền thật tạo 500 / 1.200 / 3.200 / 7.000 / 16.000 gem tùy gói. Trong sơ đồ tổng quan, dùng kích hoạt tương tác để không tự nạp mỗi ngày.
- Nếu cần dự báo, nhập lịch ngày mua riêng. Bình quân1/30gói/ngày chỉ phù hợp đối chiếu EV, không thể hiện đúng dòng tiền trước/sau ngày nạp.
- Quảng cáo có thể trả gem gián tiếp qua spin/chest, hoặc trả booster. Không tạo một Source gem cố định cho mọi ads.
- Revive ads là quyền tiếp tục chơi, không phải tiền gem; theo dõi ở đường gameplay riêng.
- No Ads là entitlement, chưa có phần thưởng gem trực tiếp trong catalog.
- Doanh thu tiền thật từ IAP/ads của nhà phát hành là một mô hình khác; chưa có đủ eCPM, fill rate và số lượt ads thật để tính.

## 9. Kiểm tra mô hình sau khi dựng

1. Bắt đầu chỉ với ví200, bấm mua1Storm: còn100gem và có1Storm. Dùng1Storm: kho về0, ví không mất thêm100.
2. Ví0: yêu cầu muaStorm không được tạoStorm. Ghi nhận nhu cầu không trả được, không tự cho ví âm.
3. Bronze cũ: mỗi lượt ra50gem hoặc1Storm, không ra cả hai. Trung bình nhiều lượt phải gần25gem/lượt.
4. Silver cũ giá300: mỗi lượt chỉ ra1 trong3booster, không ra cả3.
5. Spin mới: phân bố gần30/17/20/13/8/9/2/1% khi chạy đủ nhiều lượt. Không kết luận từ vài lượt đầu.
6. Chúc phúc: mỗi lần thử đều trừ phí; thành công chỉ claim1lần/cá. Thất bại được thử lại khi còn gem.
7. Quà mở khóa: chỉ tặng3booster đúng một lần/loại; không chạy lại mỗi ngày sau unlock.
8. Quota ads: reset đúng đầu ngày, không tích lũy quota chưa dùng thành lượt vô hạn.
9. Gói tháng: chỉ claim khi đã mua, có chặn claim lặp và hạn dùng phù hợp cấu hình đang kiểm tra.
10. Bản EV đối chiếu sheet theo từng thành phần, không chỉ kiểm tra số cuối. Bản có chặn thiếu gem hoặc RNG có thể khác1.014gem do giả định thực thi đã thay đổi.

## 10. Chỉ số cần biểu đồ

- Gem hiện có và tổng thu/chi gem.
- Tồn kho từng loại booster.
- Số yêu cầu mua/revive bị chặn vì thiếu gem.
- Số cá mới mở, số lần thử chúc phúc, số cá đã hoàn tất.
- Lượt ads đã xem, lượt quay mua và gói IAP đã mua.

## Nguồn

- Sheet: https://docs.google.com/spreadsheets/d/1vl9kpcYaJksX-afcLUfplTUNgmwALLt0WPLMD98pKKs/edit
- Gates: https://machinations.io/docs/gates
- Registers: https://machinations.io/docs/registers
- Framework: https://machinations.io/docs/framework-basics
- Google Drive import/export: https://machinations.io/docs/google-sheets

Sheet kinh tế hiện có không tự trở thành diagram Machinations khi import. Luồng import chính thức dùng bảng thành phần do Machinations export ra; cần một diagram/native template được xác minh trước khi tạo file tương thích.
