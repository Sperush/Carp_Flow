# 📖 Hướng Dẫn Sử Dụng GitLab Remote Build Window

**Phiên bản:** 2.0  
**Ngày cập nhật:** 2025-10-17

---

## 📋 Mục Lục

1. [Cài Đặt Ban Đầu](#cài-đặt-ban-đầu)
2. [Hướng Dẫn Sử Dụng](#hướng-dẫn-sử-dụng)
3. [Troubleshooting](#troubleshooting)


## ⚙️ Cài Đặt Ban Đầu

### Bước 1: Cấu Hình GitLab Connection Settings

#### 1.1. GitLab URL
```
https://gitlab.sperushglobal.com
```
- Đây là URL của GitLab server
- Thường không cần thay đổi

#### 1.2. Project ID
```
Ví dụ: 123
```
- Tìm Project ID:
  1. Mở project trên GitLab web
  2. Vào **Settings → General**
  3. Copy số **Project ID**

#### 1.3. Access Token (API)
```
Ví dụ: sperush-xxxxxxxxxxxxxxxxxxxx
```

**Cách tạo Access Token:**

1. Vào GitLab → Click avatar (góc phải trên) → **Edit Profile**
2. Sidebar trái → **Access Tokens**
3. Click **Add new token**
4. Điền thông tin:
   - **Token name**: `Unity Remote Build`
   - **Expiration date**: Chọn ngày hết hạn (hoặc để trống)
   - **Select scopes**: Chọn các quyền sau:
     - ✅ `api` - Full API access
     - ✅ `read_api` - Read API
     - ✅ `read_repository` - Read repository
     - ✅ `write_repository` - Write repository (để tạo tags)
5. Click **Create personal access token**
6. **QUAN TRỌNG:** Copy token ngay (chỉ hiển thị 1 lần!)
7. Paste vào field **Access Token** trong Unity

> ⚠️ **Lưu ý:** Token chỉ hiển thị 1 lần khi tạo. Nếu mất token, phải tạo token mới.

#### 1.4. Default Branch
```
Ví dụ: develop
```
- Branch mặc định để trigger builds
- Click **🔍 Auto-detect** để tự động lấy current branch từ Git

#### 1.5. Personal Access Token (HTTPS Push)
```
Ví dụ: glpat-yyyyyyyyyyyyyyyyyyyy
```

**Mục đích:** Dùng để push Git tags qua HTTPS (không cần SSH key)

**Cách tạo:**
1. Tương tự Access Token (API) ở trên
2. **Select scopes**:
   - ✅ `write_repository` - Write repository
3. Copy token và click button **🔑 Set Token** trong Unity
4. Paste token vào dialog

> 💡 **Tip:** Có thể dùng cùng 1 token cho cả API và HTTPS push (nếu token có đủ quyền).

#### 1.6. Pipeline Trigger Token
```
Ví dụ: glptt-xxxxxxxxxxxxxxxxxxxx
```

**Mục đích:** Dùng để trigger pipelines qua API

**Cách tạo:**
1. Vào GitLab project → **Settings → CI/CD**
2. Expand section **Pipeline triggers**
3. Click **Add trigger**
4. Điền **Description**: `Unity Remote Build`
5. Click **Add trigger**
6. Copy **Token** và click button **🔑 Set Token** trong Unity
7. Paste token vào dialog

#### 1.7. Slack User ID (Optional)
```
Ví dụ: john.doe
```
- Chỉ cần thiết cho **Self Test** builds
- Slack sẽ notify bạn khi build xong

---

### Bước 2: Test Connection

1. Click button **🔗 Test Connection**
2. Nếu thành công, sẽ thấy:
   ```
   ✅ Connection successful!
   Project: YourProjectName
   ```
3. Nếu lỗi, xem [Troubleshooting](#troubleshooting)

---

### Bước 3: Save Settings

1. Click button **💾 Save Settings**
2. Settings sẽ được lưu vào EditorPrefs (persistent)

---

## 📱 Hướng Dẫn Sử Dụng

### 1. Git Repository Status

#### 1.1. Kiểm Tra Git Status

Section này hiển thị:
- **Current Branch**: Branch hiện tại
- **Latest Commit**: Commit mới nhất (SHA, message, author, time)
- **Repository Status**: 
  - ✅ Working directory clean / ❌ Has uncommitted changes
  - ✅ All commits pushed / ❌ Has unpushed commits

**Actions:**
- **🔄 Refresh**: Cập nhật Git status
- **👤 Configure Git User**: Cấu hình Git user name và email

> ⚠️ **Quan trọng:** Nên commit và push tất cả changes trước khi trigger build!

#### 1.2. Configure Git User

Nếu chưa cấu hình Git user, click **👤 Configure Git User**:
1. Nhập **Git User Name**: Tên của bạn (ví dụ: `John Doe`)
2. Nhập **Git User Email**: Email của bạn (ví dụ: `john.doe@company.com`)
3. Click **Save**

---

### 2. Build Configuration

#### 2.1. Job Type

Chọn loại build:

| Job Type | Mô Tả | Tag Pattern |
|----------|-------|-------------|
| **🏷️ APK By Tag** | Development APK build | `develop/ver_X.Y/build_N_MMDD` |
| **📦 AAB** | Release AAB (Google Play) | `release/bundle_X.Y/build_N_MMDD` |
| **🧪 Self Test** | Personal test build | `self_test_<SlackUserID>` |

#### 2.2. Platform

Chọn platform:
- **Android** (mặc định)
- **iOS** (nếu có)

#### 2.3. Tag Message

Nhập message cho Git tag (changelog):
```
Ví dụ: Fix login bug, Add new feature X
```

> 💡 **Tip:** Message này sẽ được dùng cho tất cả tags được tạo.

#### 2.4. Build Number

- **APK By Tag / AAB**: Nhập build number (ví dụ: `1017`)
- **Self Test**: Không cần (auto-generate)

---

### 3. Trigger Build

#### 3.1. APK By Tag Build

**Workflow:**
1. Chọn **Job Type**: `🏷️ APK By Tag`
2. Nhập **Tag Message**: Changelog
3. Nhập **Build Number**: Ví dụ `1017`
4. Tag format sẽ hiển thị: `develop/ver_1.114/build_1017_0927`
5. Click **🏷️ Push Tag & Trigger**
6. Tool sẽ:
   - ✅ Tạo Git tag với format hierarchical
   - ✅ Push tag lên GitLab
   - ✅ Trigger pipeline tự động

**Tag Format:**
```
develop/ver_<MAJOR.MINOR>/build_<BUILD_NUMBER>_<MMDD>
```

**Ví dụ:**
```
develop/ver_1.114/build_1017_0927
```
- Version: `1.114` (lấy từ PlayerSettings)
- Build number: `1017`
- Date: `09/27` (tháng/ngày hiện tại)

#### 3.2. AAB Build

**Workflow:**
1. Chọn **Job Type**: `📦 AAB`
2. Nhập **Tag Message**: Changelog
3. Nhập **Build Number**: Ví dụ `1017`
4. Tag format: `release/bundle_1.114/build_1017_0927`
5. Click **🏷️ Push Tag & Trigger**

> ⚠️ **Lưu ý:** AAB builds dùng cho Google Play Store release.

#### 3.3. Self Test Build

**Workflow:**
1. Chọn **Job Type**: `🧪 Self Test`
2. Nhập **Tag Message**: Changelog
3. Tag format: `self_test_<SlackUserID>`
4. Click **🏷️ Push Tag & Trigger**
5. Build xong sẽ notify qua Slack

> 💡 **Tip:** Self Test builds dùng để test nhanh, không cần build number.

---

### 4. Monitor Pipeline

#### 4.1. Pipeline History

Section **📊 Pipeline History** hiển thị:
- **Recent Pipelines**: 10 pipelines gần nhất
- **Status**: running / success / failed / canceled
- **Branch/Tag**: Branch hoặc tag trigger pipeline
- **Duration**: Thời gian chạy
- **Actions**:
  - **🌐 Open**: Mở pipeline trên GitLab web
  - **❌ Cancel**: Cancel pipeline đang chạy

#### 4.2. Real-time Status

Pipeline status tự động refresh mỗi 10 giây khi có pipeline đang chạy.

**Status icons:**
- 🔄 **Running**: Đang chạy
- ✅ **Success**: Thành công
- ❌ **Failed**: Thất bại
- ⏸️ **Canceled**: Đã cancel

---

### 5. Download Artifacts

#### 5.1. Artifact Manager

Section **📦 Artifact Manager** hiển thị:
- **Downloaded Artifacts**: Danh sách artifacts đã download
- **Storage**: Tổng dung lượng
- **Actions**:
  - **📁 Open**: Mở folder chứa artifact
  - **📋 Copy Path**: Copy đường dẫn
  - **🗑️ Delete**: Xóa artifact

#### 5.2. Download từ Pipeline

1. Vào section **📊 Pipeline History**
2. Tìm pipeline đã **success**
3. Click **📥 Download** để download artifacts
4. Artifacts sẽ được lưu vào: `<ProjectRoot>/GitLabBuilds/`

> 💡 **Tip:** Có thể download artifacts từ pipeline đang chạy (nếu job đã complete).

---

## 🔧 Troubleshooting

### Lỗi Connection

#### ❌ "401 Unauthorized"

**Nguyên nhân:** Access Token sai hoặc hết hạn

**Giải pháp:**
1. Kiểm tra Access Token đã paste đúng chưa
2. Kiểm tra token chưa hết hạn trên GitLab
3. Tạo token mới nếu cần

---

#### ❌ "403 Forbidden"

**Nguyên nhân:** Token thiếu quyền

**Giải pháp:**
1. Vào GitLab → Access Tokens
2. Kiểm tra token có đủ scopes:
   - ✅ `api`
   - ✅ `read_repository`
   - ✅ `write_repository`
3. Nếu thiếu, tạo token mới với đủ quyền

---

#### ❌ "404 Not Found"

**Nguyên nhân:** Project ID sai hoặc GitLab URL sai

**Giải pháp:**
1. Kiểm tra **GitLab URL**: `https://gitlab.sperushglobal.com`
2. Kiểm tra **Project ID**:
   - Vào GitLab project → Settings → General
   - Copy đúng Project ID

---

### Lỗi Git

#### ❌ "Git user not configured"

**Nguyên nhân:** Chưa cấu hình Git user

**Giải pháp:**
1. Click **👤 Configure Git User**
2. Nhập Git user name và email
3. Click **Save**

---

#### ❌ "Repository has uncommitted changes"

**Nguyên nhân:** Có files chưa commit

**Giải pháp:**
1. Commit tất cả changes:
   ```bash
   git add .
   git commit -m "Your message"
   ```
2. Push lên GitLab:
   ```bash
   git push
   ```
3. Click **🔄 Refresh** trong Unity

---

#### ❌ "Failed to push tag"

**Nguyên nhân:**
- Personal Access Token chưa set
- Token thiếu quyền `write_repository`
- Remote URL không phải HTTPS

**Giải pháp:**
1. Set Personal Access Token:
   - Click **🔑 Set Token** trong section **Personal Access Token**
   - Paste token có quyền `write_repository`
2. Kiểm tra remote URL:
   ```bash
   git remote -v
   ```
   - Nếu dùng SSH (`git@gitlab...`), click **🔄 Convert to HTTPS**

---

### Lỗi Pipeline

#### ❌ "Pipeline not triggered"

**Nguyên nhân:**
- Tag pattern không match CI/CD rules
- Pipeline trigger token sai

**Giải pháp:**
1. Kiểm tra tag format đúng pattern:
   - APK: `develop/ver_X.Y/build_N_MMDD`
   - AAB: `release/bundle_X.Y/build_N_MMDD`
   - Self Test: `self_test_<SlackUserID>`
2. Kiểm tra Pipeline Trigger Token đã set đúng

---

#### ❌ "Pipeline failed"

**Nguyên nhân:** Build error trên GitLab CI/CD

**Giải pháp:**
1. Click **🌐 Open** để mở pipeline trên GitLab web
2. Xem logs để tìm lỗi
3. Fix lỗi và trigger lại

---

## 📚 Tài Liệu Tham Khảo

### GitLab Documentation
- [Personal Access Tokens](https://docs.gitlab.com/ee/user/profile/personal_access_tokens.html)
- [Pipeline Triggers](https://docs.gitlab.com/ee/ci/triggers/)
- [CI/CD Variables](https://docs.gitlab.com/ee/ci/variables/)

### Unity Documentation
- [PlayerSettings](https://docs.unity3d.com/ScriptReference/PlayerSettings.html)
- [EditorWindow](https://docs.unity3d.com/ScriptReference/EditorWindow.html)

---

## 💡 Tips & Best Practices

### 1. Version Management
- ✅ Luôn commit và push trước khi trigger build
- ✅ Sử dụng semantic versioning (MAJOR.MINOR.PATCH)
- ✅ Build number nên tăng dần (không duplicate)

### 2. Tag Management
- ✅ Tag message nên rõ ràng, mô tả changes
- ✅ Không force push tags (trừ Self Test)
- ✅ Xóa tags cũ không dùng để giữ repository clean

### 3. Security
- ✅ Không share Access Tokens
- ✅ Set expiration date cho tokens
- ✅ Revoke tokens cũ không dùng

### 4. Performance
- ✅ Download artifacts chỉ khi cần
- ✅ Cleanup old artifacts định kỳ
- ✅ Cancel pipelines không cần thiết

---

## 📞 Hỗ Trợ

Nếu gặp vấn đề không giải quyết được:

1. **Check logs**: Unity Console → Filter by "GitLab"
2. **Check GitLab**: Mở pipeline trên GitLab web để xem chi tiết
3. **Contact team**: Liên hệ thanhtq@sperushglobal.com để được hỗ trợ

---

**Chúc bạn build thành công! 🚀**

