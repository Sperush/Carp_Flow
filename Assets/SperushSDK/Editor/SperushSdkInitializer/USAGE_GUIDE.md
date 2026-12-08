# Hướng dẫn sử dụng SperushSdkInitializer EditorWindow

## Tổng quan

**SperushSdkInitializer EditorWindow** là công cụ tự động hóa quá trình thiết lập môi trường phát triển Sperush SDK trong Unity. Nó sẽ tự động thêm các scoped registries vào Package Manager và cài đặt các packages cần thiết.

## Tính năng

### 1. Thêm Scoped Registries tự động
EditorWindow sẽ thêm 3 scoped registries chính:

| Tên | URL | Scopes |
|-----|-----|--------|
| **Sperush SDK** | https://publishing.sperushglobal.com/ | com.sperush |
| **OpenUPM** | https://package.openupm.com | com.google, com.adjust.sdk |
| **AppLovin MAX Unity** | https://unity.packages.applovin.com | com.applovin.mediation |

### 2. Cài đặt Packages tự động
Sau khi thêm scopes xong, EditorWindow sẽ cài đặt:
- **com.sperush.core** - Sperush SDK Core Package

## Hướng dẫn sử dụng

### Bước 1: Mở EditorWindow
Có 2 cách để mở EditorWindow:

**Cách 1: Sử dụng Menu**
- Nhấp vào menu `Window` trong thanh menu
- Tìm và nhấp vào `Sperush SDK > Initializer`

**Cách 2: Sử dụng Shortcut (nếu cấu hình)**
- Mở Command Palette (Ctrl+K hoặc Cmd+K)
- Tìm `SperushSdkInitializer` và chọn

### Bước 2: Xem thông tin
EditorWindow sẽ hiển thị:
- Danh sách các scoped registries sẽ được thêm
- Danh sách các packages sẽ được cài
- Trạng thái hiện tại của quá trình

### Bước 3: Nhấn nút Init
- Nhấn nút `Init` (nút màu lớn)
- EditorWindow sẽ bắt đầu quá trình khởi tạo

### Bước 4: Theo dõi quá trình
- EditorWindow sẽ hiển thị thông báo trạng thái:
  - `Bắt đầu khởi tạo...` - Đang bắt đầu
  - `Đang thêm scope: [Tên]` - Đang thêm scoped registry
  - `Tất cả scopes đã được thêm. Đang cài package...` - Đang cài packages
  - `Đang cài package: [Tên]` - Đang cài package cụ thể
  - `✓ Đã cài [Package ID]` - Cài thành công
  - `✗ Lỗi: [Thông báo lỗi]` - Có lỗi xảy ra
  - `✓ Khởi tạo thành công!` - Hoàn thành

### Bước 5: Kiểm tra logs
Tất cả chi tiết được log trong Unity Console:
- Mở `Window > General > Console`
- Xem chi tiết từng bước khởi tạo

## Thông báo màu sắc

- **Trắng**: Thông báo bình thường
- **Xanh lá cây**: Thao tác thành công
- **Đỏ**: Có lỗi xảy ra

## Mã lỗi phổ biến

### Lỗi: "Package already exists"
Nguyên nhân: Package đã được cài đặt
Giải pháp: Bỏ qua, không ảnh hưởng

### Lỗi: "Failed to add scoped registry"
Nguyên nhân: Không kết nối được đến URL
Giải pháp: Kiểm tra kết nối internet, URL registry

### Lỗi: "Network error"
Nguyên nhân: Kết nối mạng không ổn định
Giải pháp: Kiểm tra internet, thử lại

## Tùy chỉnh

### Thêm Registry mới
Chỉnh sửa file `ScopedRegistryConfig.cs`:

```csharp
public static List<ScopedRegistry> GetRequiredScopes()
{
    return new List<ScopedRegistry>
    {
        // Thêm dòng mới ở đây
        new ScopedRegistry(
            "Registry Name",
            "https://registry.url",
            new[] { "com.scope1", "com.scope2" }
        )
    };
}
```

### Thêm Package mới
Chỉnh sửa file `ScopedRegistryConfig.cs`:

```csharp
public static string[] GetPackagesToAdd()
{
    return new[] { 
        "com.sperush.core",
        "com.sperush.ads",  // Thêm package mới
        "com.sperush.analytics"  // Thêm package mới
    };
}
```

## Export thành .unitypackage

Để export EditorWindow này để chia sẻ với team khác:

1. Mở **Project** window
2. Nhấp chuột phải trên folder `Assets/Editor/SperushSdkInitializer`
3. Chọn `Export Package...`
4. Đảm bảo tất cả files được chọn:
   - `SperushSdkInitializerWindow.cs`
   - `ScopedRegistryConfig.cs`
   - `SperushSdkInitializer.asmdef`
   - `README.md`
5. Nhấp `Export`
6. Chọn vị trí lưu file `.unitypackage`

## Import .unitypackage

Khi nhận được `.unitypackage`:

1. Mở project Unity
2. Chọn `Assets > Import Package > Custom Package...`
3. Chọn file `.unitypackage` đã tải về
4. Chọn các files cần import (hoặc tất cả)
5. Nhấp `Import`

## Cấu trúc Files

```
Assets/Editor/SperushSdkInitializer/
├── SperushSdkInitializerWindow.cs        # EditorWindow chính
├── SperushSdkInitializerWindow.cs.meta   # Meta file
├── ScopedRegistryConfig.cs             # Cấu hình scopes/packages
├── ScopedRegistryConfig.cs.meta        # Meta file
├── SperushSdkInitializer.asmdef          # Assembly Definition
├── SperushSdkInitializer.asmdef.meta     # Meta file
└── README.md                            # Tài liệu này
```

## Yêu cầu

- **Unity 2020.3 LTS** hoặc mới hơn
- Kết nối internet để tải packages từ registries

## Troubleshooting

### EditorWindow không hiện
- Kiểm tra script có lỗi compile không (Console tab)
- Thử reload Unity
- Kiểm tra menu `Window > Sperush SDK > Initializer`

### Packages không cài được
- Kiểm tra kết nối internet
- Xem chi tiết lỗi trong Console
- Thử cài package từ Package Manager thủ công

### Scopes không được thêm
- Đảm bảo URL registry đúng
- Kiểm tra internet connection
- Thử thêm scopes từ Package Manager thủ công

## Hỗ trợ

Nếu gặp vấn đề:
1. Kiểm tra Console logs để xem chi tiết lỗi
2. Xem troubleshooting phía trên
3. Liên hệ team development

## Phiên bản

- v1.0 - Initial release
- Tương thích: Unity 2020.3+
