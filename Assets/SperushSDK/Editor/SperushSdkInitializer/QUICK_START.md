# SperushSdkInitializer - Quick Start Guide

## 🎯 Mục đích

**SperushSdkInitializer EditorWindow** tự động hóa quá trình thiết lập Sperush SDK bằng cách:
1. ✅ Thêm 3 scoped registries vào Package Manager
2. ✅ Cài đặt package `com.sperush.core`

Tiết kiệm thời gian và giảm lỗi khi setup SDK.

---

## 📦 Cấu trúc Folders

```
Assets/Editor/SperushSdkInitializer/
├── SperushSdkInitializerWindow.cs      # EditorWindow UI và logic chính
├── ScopedRegistryConfig.cs           # Cấu hình scopes & packages
├── SperushSdkSettings.cs               # ScriptableObject settings
├── SperushSdkInitializer.asmdef        # Assembly Definition
├── README.md                          # Mô tả ngắn gọn
├── USAGE_GUIDE.md                     # Hướng dẫn chi tiết
└── (Meta files)                       # Tất cả .meta files
```

---

## 🚀 Cách sử dụng (1 bước)

1. **Mở EditorWindow**: `Window > Sperush SDK > Initializer`
2. **Nhấn nút Init** và chờ hoàn thành ✓

---

## 📋 Scopes sẽ được thêm

| # | Registry | URL | Scopes |
|---|----------|-----|--------|
| 1 | Sperush SDK | `https://publishing.sperushglobal.com/` | `com.sperush` |
| 2 | OpenUPM | `https://package.openupm.com` | `com.google`, `com.adjust.sdk` |
| 3 | AppLovin MAX | `https://unity.packages.applovin.com` | `com.applovin.mediation` |

---

## 📦 Packages sẽ được cài

- `com.sperush.core` - Sperush SDK Core

---

## 📝 File chính - SperushSdkInitializerWindow.cs

```csharp
[MenuItem("Window/Sperush SDK/Initializer")]
public static void ShowWindow() { ... }
```

**Chức năng:**
- Hiển thị EditorWindow UI với thông tin scopes & packages
- Nút "Init" để khởi tạo
- Hiển thị trạng thái real-time (Trắng → Xanh → Hoàn thành)

**Quy trình:**
```
Nhấn Init
  ↓
Thêm tất cả scopes (3 cái)
  ↓
Cài packages (1 cái)
  ↓
Hoàn thành ✓
```

---

## ⚙️ Tùy chỉnh

### Thêm Registry mới

Chỉnh sửa `ScopedRegistryConfig.cs`:

```csharp
public static List<ScopedRegistry> GetRequiredScopes()
{
    return new List<ScopedRegistry>
    {
        // Existing...
        new ScopedRegistry("My Registry", "https://my-registry.com", new[] { "com.my.package" })
    };
}
```

### Thêm Package mới

Chỉnh sửa `ScopedRegistryConfig.cs`:

```csharp
public static string[] GetPackagesToAdd()
{
    return new[] { 
        "com.sperush.core",
        "com.my.new.package"  // ← Thêm vào đây
    };
}
```

---

## 📤 Export .unitypackage

Chuẩn bị export để chia sẻ:

1. Right-click `Assets/Editor/SperushSdkInitializer/`
2. Chọn `Export Package...`
3. ✓ Tất cả files (auto-selected)
4. Chọn tên & vị trí lưu
5. Nhấn `Export`

**File exported**: `SperushSdkInitializer.unitypackage`

---

## 📥 Import .unitypackage

Khi nhận file từ người khác:

1. Mở Unity Project
2. `Assets > Import Package > Custom Package...`
3. Chọn `SperushSdkInitializer.unitypackage`
4. ✓ Chọn files (hoặc Import All)
5. Nhấn `Import`

**Kết quả**: EditorWindow sẵn sàng dùng!

---

## 🔍 Kiểm tra hoạt động

### Trong EditorWindow
- Nhìn thấy danh sách 3 scopes ✓
- Nhìn thấy danh sách package cài đặt ✓
- Nút "Init" hoạt động ✓

### Trong Console
- Xem log: `Đã thêm scope: ...` ✓
- Xem log: `Đã cài package: ...` ✓

### Trong Package Manager
- Cửa sổ Package Manager sẽ update
- Scopes mới nhất sẽ hiển thị ✓
- Package `com.sperush.core` sẽ hiện trong Project ✓

---

## ⚠️ Xử lý lỗi phổ biến

| Lỗi | Nguyên nhân | Giải pháp |
|-----|------------|----------|
| EditorWindow không hiện | Script compile error | Check Console, reload Unity |
| Scopes không được thêm | URL sai hoặc offline | Kiểm tra internet, URL |
| Package cài thất bại | Registry không có package | Kiểm tra URL registry & tên package |
| "Package already installed" | Package đã tồn tại | Bỏ qua, không ảnh hưởng |

---

## 💡 Tips & Tricks

- **Real-time status**: Màu xanh = thành công, đỏ = lỗi
- **Logs chi tiết**: Mở Console (`Window > General > Console`) để xem tất cả logs
- **Offline use**: Scopes cần internet lần đầu, sau đó có thể dùng offline
- **Team sharing**: Export .unitypackage rồi share file `.unitypackage` cho team

---

## 📚 Files liên quan

| File | Mục đích |
|------|---------|
| `README.md` | Mô tả ngắn gọn |
| `USAGE_GUIDE.md` | Hướng dẫn chi tiết hoàn chỉnh |
| `SperushSdkSettings.cs` | Settings (chưa sử dụng, chuẩn bị cho future) |

---

## ✅ Checklist trước khi export

- [ ] Tất cả files có .meta
- [ ] Không có compile errors (Console)
- [ ] EditorWindow mở được (`Window > Sperush SDK > Initializer`)
- [ ] Nút "Init" hoạt động
- [ ] Scopes & packages hiển thị đúng
- [ ] Logs chi tiết trong Console

---

## 📞 Support

Nếu gặp vấn đề:
1. Kiểm tra Console logs
2. Xem USAGE_GUIDE.md phần Troubleshooting
3. Liên hệ team development

---

**Version**: 1.0
**Ngày tạo**: 11/03/2026
**Tương thích**: Unity 2020.3 LTS+
