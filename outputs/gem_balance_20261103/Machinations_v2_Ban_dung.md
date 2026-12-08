# Bản dựng Machinations v2

Hai cụm v2 đã được lưu trên [CarpFlow – Gem Economy](https://my.machinations.io/d/carpflow---gem-economy/62438dadd81c11f189880abc5ce0dcc9). Bấm Fit to screen để tìm ghi chú vàng **CARPFLOW • ĐỀ XUẤT V2** bên phải và **SO SÁNH 30 NGÀY** bên trái. Phóng to cụm cần xem rồi bấm **Play**. Cụm Mono nhỏ phía trên là bản thử trước đây.

`CarpFlow_Machinations_v2.clipboard.txt` là bản sao dùng để dựng cụm tương tác. `build-machinations-clipboard.py` tạo lại từ cấu trúc đã lấy ở editor. Ví v2 và các kho v2 độc lập với cụm thử cũ.

| Nhóm | Có trên canvas | Cách kiểm tra |
|---|---|---|
| Màn và IAP | Thắng Normal/Hard/Boss/Bonus cộng 18/28/55/33 và tăng tiến trình. Năm gói IAP từ 500 đến 16.000 gem | Chọn loại màn bằng tay trong chế độ tương tác. Xác nhận một lần bấm chỉ cộng đúng một thưởng và một màn. |
| Booster | Kho Storm, Rainbow, Vortex riêng. Mua 100/120/150. Dùng một lượt. Quà mốc 5/10/15 nhận 3 mỗi loại một lần | Thử thiếu gem, thử dùng kho trống và nhận lại quà. Ads HUD dùng hạn mức chung 1/ngày. Điều kiện kho trống và đã mở hiện do người thử kiểm soát. |
| Lucky Spin | Tám ô 30/17/20/13/8/9/2/1%. Hạn mức miễn phí 1, ads 1, trả phí 3/ngày với giá 80 | Một lần ra một món. Cá hiếm có kho riêng. Cách xử lý cá trùng chưa chốt. |
| Daily Task và Gift | Bốn task ngẫu nhiên, thưởng 20 gem khi claim đủ bốn. Một Gift/ngày | Thử claim lần thứ năm, nhận bonus hai lần, và sang ngày khi đã claim ít hơn bốn. |
| Bronze và Silver | Bronze qua ads 1/ngày. Silver giá 120. Hai bảng kết quả riêng | Thử thiếu gem, chỉ nhận một món, sau đó kiểm tra reset lượt Bronze. |
| Hồi sinh | Ads cho lượt tiếp tục. Gem lần một 100, lần hai 150. Nút bắt đầu lượt màn mới cấp lại quyền lần một | Kiểm tra lần hai cần lần một, không thể dùng lần ba và nút lượt màn mới xóa quyền lần hai cũ. |
| Chúc phúc | Mono 30 gem, thưởng 20. Bi 50 gem, thưởng 30. Cả hai xác suất 50% | Thất bại mất phí và giữ cá để thử lại. Thành công chuyển cá sang kho hoàn tất. Bản tương tác nạp sẵn 7 Mono và 21 Bi. |
| Pass và No Ads | Pass nhận 100 gem mỗi ngày khi còn hạn, tối đa 30 ngày mỗi lần kích hoạt. No Ads là một quyền | Thử claim trước khi kích hoạt, claim hai lần trong ngày và claim sau khi hết hạn. |

## Đối chiếu 30 ngày

`CarpFlow_Machinations_forecast_formulas.json` chứa tham số và 70 công thức Register của hai cấu hình. Công thức đã đối chiếu riêng cho ví gem và cả ba kho booster tại mọi ngày từ 0 đến 30. Dữ liệu tiến trình gồm đủ 120 file level. Từ màn 121, mô hình lặp template 31–50 theo sheet.

Trong Machinations, bấm **EV +1 ngày** để xem từng mốc hoặc **EV +30 ngày** để xem kết quả tháng. Các Register kết quả giới hạn ở ngày 30. Các ô tham số ở đầu cụm cho phép thử thay đổi số màn thắng, tỷ lệ chúc phúc, mức dùng booster, spin, Silver, pass, IAP 500 và dòng gem mới. Bấm Reset trước khi sửa công thức một tham số.

| Hồ sơ 8 màn thắng/ngày | Ngày 1 | Ngày 30 |
|---|---:|---:|
| Hiện tại | 830,88 gem | 10.612,75 gem |
| Đề xuất | 292,60 gem | 1.014,00 gem |

Ngày 1 đã hiện 830,88 và 292,6 trong bảng Results trên Machinations. Tại mốc ngày 30, bảng hiển thị dạng rút gọn 10,6K và 1K. Cụm tương tác đã thử một lượt quay miễn phí, chặn lượt miễn phí tiếp theo, quay 80 gem trúng ô 10 gem, cấp lại lượt khi sang ngày, và thắng Normal tăng một màn cùng 18 gem. Các nhánh còn lại trong bảng là các kịch bản kiểm tra riêng.

[Sheet kinh tế v2](https://docs.google.com/spreadsheets/d/1vl9kpcYaJksX-afcLUfplTUNgmwALLt0WPLMD98pKKs/edit) là nguồn đối chiếu hành vi, phân phối thưởng và giá. Bảng trên dùng kỳ vọng trung bình và giả định không mua IAP. Bản tương tác cho kết quả ngẫu nhiên từng lượt. Mọi tệp trong đợt này nằm trong thư mục đầu ra phục vụ duyệt mô hình.
