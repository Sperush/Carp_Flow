# Tài Liệu Hướng Dẫn và Mẫu Cho IAdService

## Giới thiệu

Thư mục này chứa tài liệu hướng dẫn và mã mẫu cho việc sử dụng `IAdService` của Zego SDK. Các tài liệu và mã mẫu này sẽ giúp bạn dễ dàng tích hợp và sử dụng dịch vụ quảng cáo trong dự án Unity của mình.

## Cấu trúc thư mục

- **Documentation/**
  - `IAdService.md` - Tài liệu chính giải thích về IAdService, các phương thức và thuộc tính của nó
  - `README.md` - File này, cung cấp hướng dẫn tổng quan

- **Samples/**
  - `AdServiceSample.cs` - Mã mẫu minh họa cách sử dụng IAdService

## Hướng dẫn sử dụng

### 1. Đọc tài liệu

Đầu tiên, hãy đọc tài liệu `IAdService.md` để hiểu về:
- Các loại quảng cáo hỗ trợ
- Các phương thức và thuộc tính
- Lưu ý quan trọng khi sử dụng

### 2. Tích hợp mẫu

1. Sao chép file `AdServiceSample.cs` vào dự án Unity của bạn
2. Gắn component `AdServiceSample` vào một GameObject trong scene
3. Tùy chỉnh các placement ID theo nhu cầu của dự án

### 3. Gọi các phương thức quảng cáo

Bạn có thể gọi các phương thức quảng cáo tại các điểm phù hợp trong game:

```csharp
// Tham chiếu đến component AdServiceSample
private AdServiceSample _adService;

// Hiển thị quảng cáo xen kẽ sau khi hoàn thành cấp độ
public void OnLevelComplete()
{
    _adService.ShowInterstitialAd();
}

// Hiển thị quảng cáo có thưởng khi người chơi muốn nhận thêm vàng
public void OnExtraCoinsButtonClicked()
{
    _adService.ShowRewardedVideoAd();
}
```

## Tích hợp với UI

Bạn có thể kết nối các phương thức của `AdServiceSample` với các button trong UI:

1. Chọn Button trong Unity Inspector
2. Trong phần OnClick()
3. Kéo GameObject có component `AdServiceSample` vào slot
4. Chọn phương thức phù hợp như `ShowRewardedVideoAd`

## Điều chỉnh theo yêu cầu

Bạn có thể mở rộng hoặc sửa đổi mã mẫu `AdServiceSample.cs` để phù hợp với yêu cầu cụ thể của dự án:

- Thêm các phương thức theo dõi thống kê
- Điều chỉnh logic phần thưởng
- Thêm các placement khác nhau cho các tình huống khác nhau trong game

## Hỗ trợ

Nếu bạn có bất kỳ câu hỏi hoặc vấn đề nào, vui lòng tham khảo tài liệu Zego SDK đầy đủ hoặc liên hệ với đội ngũ hỗ trợ của Zego. 