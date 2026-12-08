# Sperush SDK Initializer

EditorWindow để tự động khởi tạo Sperush SDK environment trong Unity.

## Tính năng

### 1. Thêm Scoped Registries
EditorWindow sẽ tự động thêm các scoped registries sau vào Package Manager:

- **Sperush SDK**
  - URL: https://publishing.sperushglobal.com/
  - Scopes: com.sperush

- **OpenUPM**
  - URL: https://package.openupm.com
  - Scopes: com.google, com.adjust.sdk

- **AppLovin MAX Unity**
  - URL: https://unity.packages.applovin.com
  - Scopes: com.applovin.mediation

### 2. Cài Packages
Sau khi thêm scopes, EditorWindow sẽ cài các package sau:

- com.sperush.core

## Cách sử dụng

1. Mở EditorWindow:
   - Menu: `Window > Sperush SDK > Initializer`

2. Nhấn nút `Init` để bắt đầu quá trình khởi tạo

3. Theo dõi quá trình khởi tạo qua statusMessage

## Cấu trúc Files

```
Assets/Editor/SperushSdkInitializer/
├── SperushSdkInitializerWindow.cs      # EditorWindow chính
├── ScopedRegistryConfig.cs           # Cấu hình scopes và packages
└── SperushSdkInitializer.asmdef        # Assembly Definition
```

## Tệp cấu hình

### ScopedRegistryConfig.cs
Chứa cấu hình các scopes và packages cần cài. Để thêm hoặc sửa scopes/packages, hãy chỉnh sửa các phương thức:
- `GetRequiredScopes()` - Danh sách scopes
- `GetPackagesToAdd()` - Danh sách packages

## Export .unitypackage

Để export EditorWindow này thành `.unitypackage`:

1. Trong Project window, nhấp chuột phải trên folder `Assets/Editor/SperushSdkInitializer`
2. Chọn `Export Package...`
3. Chọn các files cần export (nên bao gồm tất cả)
4. Đặt tên file và chọn đích lưu
5. Nhấn `Export`

## Ghi chú

- EditorWindow sử dụng Unity Package Manager API để thêm scopes và cài packages
- Quá trình cài packages có thể mất một vài giây
- Tất cả thông báo sẽ hiển thị trong EditorWindow và Console
