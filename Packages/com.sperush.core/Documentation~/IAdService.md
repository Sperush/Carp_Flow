# Tài Liệu Hướng Dẫn IAdService

## Giới thiệu

`IAdService` là interface chính để quản lý và hiển thị quảng cáo trong ứng dụng Unity sử dụng Zego SDK. Interface này cung cấp các phương thức để hiển thị các loại quảng cáo khác nhau như interstitial, rewarded video và banner.

## Các loại quảng cáo hỗ trợ

IAdService hỗ trợ 3 loại quảng cáo chính:

1. **Interstitial (Quảng cáo xen kẽ)**: Quảng cáo toàn màn hình xuất hiện giữa các màn chơi hoặc chuyển cảnh.
2. **Rewarded Video (Quảng cáo có thưởng)**: Quảng cáo video mà người dùng xem để nhận phần thưởng trong game.
3. **Banner (Quảng cáo biểu ngữ)**: Quảng cáo nhỏ hiển thị ở cạnh màn hình, thường là ở dưới cùng.

## Các phương thức và thuộc tính

### Phương thức khởi tạo

```csharp
void Init();
```
Khởi tạo dịch vụ quảng cáo. Cần gọi phương thức này trước khi sử dụng bất kỳ tính năng nào khác của IAdService.

### Interstitial Ads

```csharp
bool IsInterstitialReady { get; }
```
Kiểm tra xem quảng cáo interstitial đã sẵn sàng để hiển thị hay chưa.

```csharp
void ShowInterstitial(string placement, Action onClose, Action succeededEvent, Action failedEvent);
```
Hiển thị quảng cáo interstitial.
- `placement`: Định danh vị trí hiển thị quảng cáo.
- `onClose`: Callback được gọi khi quảng cáo bị đóng.
- `succeededEvent`: Callback được gọi khi quảng cáo hiển thị thành công.
- `failedEvent`: Callback được gọi khi quảng cáo không hiển thị được.

### Rewarded Video Ads

```csharp
bool IsRewardedVideoReady { get; }
```
Kiểm tra xem quảng cáo video có thưởng đã sẵn sàng để hiển thị hay chưa.

```csharp
void ShowRewardedVideo(string placement, Action onReceive);
```
Hiển thị quảng cáo video có thưởng.
- `placement`: Định danh vị trí hiển thị quảng cáo.
- `onReceive`: Callback được gọi khi người dùng nhận được phần thưởng.

### Banner Ads

```csharp
bool IsBannerShowing { get; }
```
Kiểm tra xem quảng cáo banner hiện có đang hiển thị hay không.

```csharp
void ShowBanner();
```
Hiển thị quảng cáo banner.

```csharp
void HideBanner();
```
Ẩn quảng cáo banner hiện tại.

```csharp
void DestroyBanner();
```
Hủy quảng cáo banner hiện tại.

## Lưu ý quan trọng khi sử dụng

1. **Khởi tạo SDK**: Luôn gọi phương thức `Init()` trước khi sử dụng các tính năng quảng cáo.
2. **Kiểm tra trạng thái sẵn sàng**: Luôn kiểm tra `IsInterstitialReady` hoặc `IsRewardedVideoReady` trước khi hiển thị quảng cáo tương ứng.
3. **Xử lý callback**: Đảm bảo xử lý tất cả các callback (onClose, succeededEvent, failedEvent, onReceive) để ứng dụng phản hồi đúng với các sự kiện quảng cáo.
4. **Vị trí hiển thị (Placement)**: Sử dụng các placement ID nhất quán trong toàn bộ ứng dụng để dễ dàng theo dõi và phân tích hiệu suất quảng cáo.

## Enum liên quan

```csharp
public enum EAdFormat
{
    Interstitial,
    RewardedVideo,
    Banner,
}
```

## Ví dụ sử dụng

Xem file ví dụ `AdServiceSample.cs` để biết cách triển khai và sử dụng IAdService trong dự án của bạn. 