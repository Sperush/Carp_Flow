# Machinations: bản mô hình tương tác đầu tiên

Diagram đã lưu: https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9

Sheet đầy đủ: https://docs.google.com/spreadsheets/d/1vl9kpcYaJksX-afcLUfplTUNgmwALLt0WPLMD98pKKs/edit

Đây là bản đề xuất rút gọn để hiểu luồng tài nguyên, không phải mô phỏng đầy đủ 120 màn/30 ngày. Không sửa code hoặc asset Unity.

## Cách dùng

1. Bấm Play rồi bấm node có biểu tượng bàn tay để kích hoạt một hành động. Khi đổi node, có thể cần bấm chọn node trước rồi bấm để chạy; quan sát số tài nguyên sau bước tiếp theo.
2. Ví Gem bắt đầu 200. Mua Storm mất 100 gem, nhận 1 Storm; dùng Storm tiêu 1 trong kho.
3. IAP là nguồn riêng, mỗi lần kích hoạt cấp 500 gem để minh hoạ một gói tiền thật. Đây chỉ là mô phỏng, không thực hiện giao dịch mua thật.
4. Ads Storm cấp 1 Storm. Hồi Sinh Ads cấp 1 lượt hồi sinh. Hồi Sinh Gem mất 100 gem để cấp 1 lượt hồi sinh. Chưa tự động quota/ngày hoặc tiêu lượt hồi sinh.
5. Cau Nguyen Mono lấy 30 gem và 1 cá đủ điều kiện. Gate chia 50% thành công, 50% thất bại. Thành công đưa cá sang kho hoàn tất và thưởng 20 gem; thất bại trả cá về kho thử lại, không hoàn gem. Ban đầu có 7 cá để minh hoạ.
6. Reset (mũi tên vòng ở thanh dưới) đưa trạng thái chạy về ban đầu. Params bên trái chứa các biến; thay đổi biến làm thay đổi công thức đường nối sử dụng biến đó. Phải reset lần chạy trước khi sửa cấu hình.

## Thu Nhap Game = 138,6 nghĩa là gì?

Đó là **giá trị kỳ vọng** theo hành vi mặc định trong sheet: 2 spin × 15,8 + 4 task × 13,5 + bonus hoàn tất 20 + gift kỳ vọng 15 + Bronze kỳ vọng 18 = 138,6 gem/ngày.

Nguồn này được kích hoạt thủ công để dễ nhìn. Một bước chạy không phải một ngày. Nó chưa bao gồm thưởng thắng màn, gói tháng, hay giá trị booster miễn phí. Không cộng lại quà của cùng spin/task/gift/Bronze vào nguồn này vì sẽ đếm hai lần.

## Những phần chưa dựng thành node riêng

- Thưởng thắng màn Normal/Hard/Boss/Bonus: hiện tại 15/25/50/30, đề xuất 18/28/55/33; mở cá theo tiến trình 120 màn.
- Rainbow giá 120, Vortex 150 và hai kho riêng; các quà booster từ task/gift/spin/chest; quà mở khoá booster.
- Spin trả phí 80, Silver 120 và phân phối quà ngẫu nhiên từng pool; cá hiếm của spin.
- Hồi sinh gem lần 2 giá 150, quota quảng cáo/ngày, gói tháng 100 gem/ngày và thời hạn gói.
- Các gói IAP khác ngoài gói minh hoạ 500 gem.
- Chúc phúc Bi: xác suất đề xuất 50%, phí 50, thưởng 30, chi phí ròng kỳ vọng 70 gem/cá.
- Mô phỏng ngày, hành vi mua booster thiếu hụt, so sánh trước–sau và dự báo số dư 1.014 gem. Những phần này hiện nằm trong sheet, chưa tái tạo trên diagram.

## Kiểm tra đã thực hiện trên canvas

- Không bấm hành động: ví giữ nguyên 200; cá đủ điều kiện giữ nguyên 7. Nguồn thu không tự chạy.
- Hai giao dịch Storm: ví 200 → 100 → 0; kho 0 → 1 → 2.
- Mua thêm khi ví 0: kho vẫn 2, không cấp booster miễn phí.
- Chúc phúc khi ví 0: số cá vẫn 7, không lấy cá nếu không đủ phí.
- Cấp gem bằng IAP riêng trong mô phỏng rồi thử chúc phúc: quan sát một lần thành công trừ ròng 10 gem, kho hoàn tất +1 và cá đủ điều kiện −1; lần thất bại trừ 30 gem và giữ số cá còn có thể thử lại. Những bước chờ tiếp theo không tự thưởng thêm cho cá hoàn tất.
- Hai nhánh đầu ra Gate đều cấu hình Chance 50%.

Các kiểm tra trên xác nhận giao dịch tiêu biểu; chưa phải thống kê phân phối xác suất dài hạn hoặc kiểm thử toàn bộ 7 cá. Không chạy Forecast hàng loạt và không thay đổi gói tài khoản.
