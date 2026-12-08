# SperushSdkInitializer - Architecture & Flow Diagrams

## 📊 System Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                    Unity Editor                                  │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐  │
│  │           SperushSdkInitializerWindow (EditorWindow)       │  │
│  │                                                          │  │
│  │  ┌─────────────────────────────────────────────────┐   │  │
│  │  │ UI Layout:                                      │   │  │
│  │  │ • Title: "Sperush SDK Initializer"               │   │  │
│  │  │ • Section: Scopes Package Manager              │   │  │
│  │  │ • Section: Packages to Add                     │   │  │
│  │  │ • Status: Real-time messages                   │   │  │
│  │  │ • Button: "Init" (40px height)                 │   │  │
│  │  └─────────────────────────────────────────────────┘   │  │
│  │                          ↓                              │  │
│  │  ┌─────────────────────────────────────────────────┐   │  │
│  │  │ On Init Button Click:                           │   │  │
│  │  │ • StartInitialization()                         │   │  │
│  │  │ • AddAllScopes()                                │   │  │
│  │  │ • StartAddingPackages()                         │   │  │
│  │  └─────────────────────────────────────────────────┘   │  │
│  └──────────────────────────────────────────────────────────┘  │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐  │
│  │       ScopedRegistryConfig (Static Configuration)        │  │
│  │                                                          │  │
│  │  • GetRequiredScopes()  → List of 3 registries          │  │
│  │  • GetPackagesToAdd()   → Array of 1 package            │  │
│  └──────────────────────────────────────────────────────────┘  │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐  │
│  │        SperushSdkSettings (Optional ScriptableObject)      │  │
│  │                                                          │  │
│  │  • Enable/Disable registries (future use)               │  │
│  │  • Enable/Disable packages (future use)                 │  │
│  └──────────────────────────────────────────────────────────┘  │
└─────────────────────────────────────────────────────────────────┘
                            ↓
┌─────────────────────────────────────────────────────────────────┐
│            Unity Package Manager API                            │
│                                                                  │
│  • Client.AddScoped(url, scopes)   - Thêm scoped registry      │
│  • Client.Add(packageName)          - Cài package              │
│  • AddRequest / StatusCode         - Async operations          │
└─────────────────────────────────────────────────────────────────┘
                            ↓
┌─────────────────────────────────────────────────────────────────┐
│              Package Manager (Manifest.json)                    │
│                                                                  │
│  • Add 3 scoped registries                                      │
│  • Install 1 package (com.sperush.core)                           │
└─────────────────────────────────────────────────────────────────┘
```

---

## 🔄 Initialization Flow

```
START
  ↓
User Opens EditorWindow
  │ Window > Sperush SDK > Initializer
  ↓
Display Initial UI
  │ • Show 3 registries
  │ • Show 1 package
  │ • Show "Init" button
  ↓
User Clicks "Init"
  ↓
StartInitialization()
  ├─ Set isInitializing = true
  ├─ Get required scopes from ScopedRegistryConfig
  └─ Call AddAllScopes()
  ↓
AddAllScopes()
  ├─ Loop through each scope (3 times)
  │ ├─ Sperush SDK
  │ │  └─ Client.AddScoped(url, ["com.sperush"])
  │ ├─ OpenUPM
  │ │  └─ Client.AddScoped(url, ["com.google", "com.adjust.sdk"])
  │ └─ AppLovin MAX
  │    └─ Client.AddScoped(url, ["com.applovin.mediation"])
  └─ Schedule StartAddingPackages()
  ↓
StartAddingPackages()
  ├─ Get packages from ScopedRegistryConfig
  ├─ Queue packages (1 item: com.sperush.core)
  └─ Call AddNextPackage()
  ↓
AddNextPackage()
  ├─ Get first package from queue
  ├─ Update status message
  ├─ Call Client.Add(package)
  └─ Register CheckAddProgress() callback
  ↓
CheckAddProgress() [Async Callback]
  ├─ Is request completed?
  │ ├─ YES:
  │ │ ├─ Is success?
  │ │ │ ├─ YES: Update status to ✓ green
  │ │ │ └─ NO:  Update status to ✗ red
  │ │ ├─ More packages in queue?
  │ │ │ ├─ YES: Schedule AddNextPackage()
  │ │ │ └─ NO:  Call FinishInitialization()
  │ └─ NO: Wait for next frame
  ↓
FinishInitialization()
  ├─ Set isInitializing = false
  ├─ Update status: "✓ Khởi tạo thành công!"
  ├─ Set status color to green
  └─ Repaint window
  ↓
Display Final UI
  └─ Status: "✓ Khởi tạo thành công!"
  ↓
END
```

---

## 📦 Scopes Being Added

```
┌─────────────────────────────────────────────────────────────┐
│ Scoped Registry 1: Sperush SDK                                │
├─────────────────────────────────────────────────────────────┤
│ URL: https://publishing.sperushglobal.com/                   │
│ Scopes: com.sperush                                          │
│ Packages Available: com.sperush.*, com.sperush.core, etc       │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│ Scoped Registry 2: OpenUPM                                  │
├─────────────────────────────────────────────────────────────┤
│ URL: https://package.openupm.com                           │
│ Scopes: com.google, com.adjust.sdk                         │
│ Packages Available:                                         │
│ • com.google.firebase.*                                    │
│ • com.adjust.sdk                                           │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│ Scoped Registry 3: AppLovin MAX Unity                       │
├─────────────────────────────────────────────────────────────┤
│ URL: https://unity.packages.applovin.com                   │
│ Scopes: com.applovin.mediation                             │
│ Packages Available: com.applovin.mediation                 │
└─────────────────────────────────────────────────────────────┘
```

---

## 📥 Packages Being Installed

```
┌─────────────────────────────────────────────────────────────┐
│ Package: com.sperush.core                                     │
├─────────────────────────────────────────────────────────────┤
│ Source: Sperush SDK Registry                                  │
│ Version: Latest                                             │
│ Dependencies:                                               │
│ • May depend on other com.sperush.* packages                 │
│ • May depend on com.google.firebase.*                      │
│ • May depend on com.adjust.sdk                             │
│ • May depend on com.applovin.mediation                     │
└─────────────────────────────────────────────────────────────┘
```

---

## 🗂️ File Structure & Dependencies

```
Assets/Editor/SperushSdkInitializer/
│
├── SperushSdkInitializerWindow.cs          [Main EditorWindow]
│   ├─ Uses: ScopedRegistryConfig
│   ├─ Uses: UnityEditor.PackageManager API
│   └─ Displays UI & handles button clicks
│
├── ScopedRegistryConfig.cs               [Configuration]
│   ├─ Static class (no dependencies)
│   ├─ GetRequiredScopes() → List<ScopedRegistry>
│   └─ GetPackagesToAdd() → string[]
│
├── SperushSdkSettings.cs                   [Optional Settings]
│   ├─ ScriptableObject (no dependencies)
│   └─ For future enhancements
│
├── SperushSdkInitializer.asmdef            [Assembly Definition]
│   ├─ Editor-only
│   └─ No external dependencies
│
└── Documentation/
    ├── README.md
    ├── USAGE_GUIDE.md
    ├── QUICK_START.md
    └── IMPLEMENTATION_SUMMARY.md
```

---

## 🎨 UI Mockup (Text Based)

```
┌────────────────────────────────────────────────────────────┐
│ Sperush SDK Initializer                                      │ ← Title
├────────────────────────────────────────────────────────────┤
│                                                            │
│ Scopes Package Manager                              [Bold] │
│                                                            │
│ Sperush SDK                                            [Mini] │
│ URL: https://publishing.sperushglobal.com/             [Mini] │
│ Scopes: com.sperush                                    [Mini] │
│                                                            │
│ OpenUPM                                              [Mini] │
│ URL: https://package.openupm.com                    [Mini] │
│ Scopes: com.google, com.adjust.sdk                 [Mini] │
│                                                            │
│ AppLovin MAX Unity                                   [Mini] │
│ URL: https://unity.packages.applovin.com            [Mini] │
│ Scopes: com.applovin.mediation                      [Mini] │
│                                                            │
│ Packages to Add                                      [Bold] │
│ + com.sperush.core                                     [Mini] │
│                                                            │
│ ┌──────────────────────────────────────────────────┐      │
│ │ [Green/White/Red text depending on status]       │      │
│ │ Sẵn sàng để khởi tạo / Đang khởi tạo / ✓ Hoàn  │ HelpBox
│ │                                                  │      │
│ └──────────────────────────────────────────────────┘      │
│                                                            │
│                 ┌─────────────────┐                        │
│                 │      Init       │                        │ Button
│                 │   (40px height) │                        │
│                 └─────────────────┘                        │
│                                                            │
│ ┌────────────────────────────────────────────────────┐    │
│ │ Đang khởi tạo...                                   │    │ HelpBox
│ └────────────────────────────────────────────────────┘    │
│                                                            │
└────────────────────────────────────────────────────────────┘
```

---

## 🔄 Async Operation Sequence

```
Frame N:
  • User clicks "Init"
  • StartInitialization() called
  • AddAllScopes() called immediately
  • Client.AddScoped() called 3 times
  • Status: "Bắt đầu khởi tạo..."
  
Frame N+1:
  • Package Manager processes scopes
  • EditorApplication.delayCall scheduled
  
Frame N+2:
  • StartAddingPackages() called
  • Client.Add("com.sperush.core") called
  • EditorApplication.update += CheckAddProgress registered
  • Status: "Đang cài package: com.sperush.core"

Frame N+3 to N+50:
  • CheckAddProgress() called every frame
  • Checking addRequest.IsCompleted
  • Waiting for download...

Frame N+51 (Example - when complete):
  • addRequest.IsCompleted == true
  • StatusCode checked (Success/Failure)
  • Status updated with result
  • FinishInitialization() called
  • Status: "✓ Khởi tạo thành công!"
  • isInitializing = false
  • Window repainted
```

---

## 📊 Status Message State Machine

```
                    START
                      ↓
         "Sẵn sàng để khởi tạo"
              (White color)
                      ↓
         [User clicks Init button]
                      ↓
         "Bắt đầu khởi tạo..."
              (White color)
                      ↓
         "Đang thêm scope: ..."
              (White color)
         (repeated for each scope)
                      ↓
   "Tất cả scopes đã được thêm.
    Đang cài package..."
              (White color)
                      ↓
         "Đang cài package: ..."
              (White color)
                      ↓
          ┌──────────────────┐
          │  Package Success?  │
          └──────────────────┘
           /                 \
         YES                  NO
         /                     \
   "✓ Đã cài..."          "✗ Lỗi: ..."
    (Green)                 (Red)
         |                     |
    More packages?         ← ──┤
        /  \
      NO   YES
      /      \
    END   Next package
          (loop)
      |
      ↓
"✓ Khởi tạo thành công!"
    (Green color)
      |
      ↓
    IDLE
```

---

**Version**: 1.0
**Date**: 11/03/2026
