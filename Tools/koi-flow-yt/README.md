# Koi-Flow YouTube Local Studio

Web Dashboard chạy local trên Windows (`http://localhost:4321`) giúp bạn quản lý kênh **@Koi-Flow**, đăng hàng loạt video **YouTube Shorts** quay gameplay **Carp Flow**, theo dõi riêng **số liệu thị trường Mỹ (US) vs Toàn cầu (Global)** và tổng hợp ý kiến bình luận của người chơi.

## 1. Khởi chạy nhanh
- Chạy trực tiếp bằng double-click vào file `start.bat`
- Hoặc mở terminal tại `d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt` và chạy:
  ```powershell
  npm start
  ```
- Mặc định ứng dụng chạy ở **Demo Mode** (có sẵn dữ liệu mô phỏng cho 10 Shorts & 18 bình luận của Carp Flow) để bạn xem và thử ngay toàn bộ tính năng.

## 2. Kết nối kênh YouTube thật (@Koi-Flow)
1. Truy cập [Google Cloud Console](https://console.cloud.google.com/) và tạo 1 Project mới (miễn phí).
2. Vào **APIs & Services → Library**, bật cả 2 API:
   - **YouTube Data API v3**
   - **YouTube Analytics API**
3. Vào **OAuth consent screen**: chọn **External**, điền tên app, và thêm email quản lý kênh `@Koi-Flow` vào danh sách **Test users**.
4. Vào **Credentials → Create Credentials → OAuth client ID** → chọn **Web application**.
5. Trong **Authorized redirect URIs**, thêm chính xác:
   `http://localhost:4321/api/auth/callback`
6. Tải file `client_secret_xxx.json` về, mở tab **6. Cài đặt & Kết nối** trên web local, nạp file JSON và bấm **Đăng nhập Google & Kết nối @Koi-Flow**.

## 3. Hai lưu ý quan trọng của YouTube API
- **Video upload qua API chưa Audit mặc định ở chế độ `Private`:** Google yêu cầu app OAuth cá nhân chưa gửi duyệt (unverified app) chỉ được upload video ở trạng thái `Private`. Sau khi upload xong từ web local (đã gắn sẵn tiêu đề, mô tả, tags, playlist, thumbnail), bấm nút **Mở YouTube Studio** ngay trên hàng chờ để chuyển sang Public hoặc Schedule trong 1 click.
- **Độ trễ số liệu theo quốc gia:** YouTube Analytics API cập nhật thống kê tách theo quốc gia (`US` vs `Global`) chậm hơn realtime khoảng **24–48 giờ** (giống YouTube Studio).
- **Quota miễn phí:** 10,000 units/ngày (~6 video upload/ngày; đồng bộ số liệu & bình luận gần như không đáng kể).
