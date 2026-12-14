# Hướng dẫn cấu hình & Deploy BusBooking lên Azure

Tài liệu này dành cho người phụ trách hạ tầng Azure để cấu hình **Azure App Service**, **Azure SQL Database** và **SePay Webhook** cho `BusBooking.Server`.

Code đã được cấu hình sẵn để khi `push` lên nhánh `main`, GitHub Actions (`.github/workflows/main_busbooking.yml`) tự động build và deploy lên App Service `busbooking` (`https://busbooking-h8b8b2b4embvgqe8.eastasia-01.azurewebsites.net`). Trong `BusBooking.Server/appsettings.json` cố tình để trống toàn bộ khóa bí mật, nên cần điền đầy đủ các biến môi trường dưới đây trên **Azure Portal** trước khi chạy.

---

## 1. Azure App Service → *Settings* → *Environment variables*

### 1.1. Tab **App settings**

> Lưu ý: Trong Azure App Service (Windows/Linux), dấu `:` trong `appsettings.json` được thay bằng hai dấu gạch dưới `__`.

| Name | Value (Ví dụ / Hướng dẫn) | Bắt buộc | Ghi chú |
|---|---|:---:|---|
| `Jwt__SecretKey` | Chuỗi bí mật ngẫu nhiên **≥ 32 ký tự** | ✅ | Server sẽ báo lỗi khởi động nếu thiếu hoặc ngắn hơn 32 ký tự |
| `SeedAdmin__Email` | Email Admin gốc (vd: `admin@nhaxe.vn`) | ✅ | Tự tạo 1 tài khoản `Admin` duy nhất khi bảng `Users` chưa có Admin nào |
| `SeedAdmin__Password` | Mật khẩu mạnh cho tài khoản Admin gốc | ✅ | Dùng để đăng nhập lần đầu vào WinForms Client |
| `Smtp__User` | Email Gmail dùng gửi OTP & hóa đơn | ✅ | Bắt buộc vì `Smtp:EnableFallbackLog` đang tắt (`false`) ở Production |
| `Smtp__Pass` | **App Password** (16 ký tự) của Gmail | ✅ | Tạo tại Google Account → *Security* → *App passwords* |
| `VietQr__BankId` | Mã ngân hàng (mặc định: `MB`) | ✅ | Vd: `MB`, `VCB`, `TCB`, `ACB`, `BIDV`, `VPB`... |
| `VietQr__AccountNo` | Số tài khoản ngân hàng nhận tiền vé | ✅ | Dùng tạo Quick Link QR thật từ `img.vietqr.io` |
| `VietQr__AccountName` | Tên chủ tài khoản (không dấu, in hoa) | ✅ | Hiển thị trên ảnh VietQR |
| `VietQr__Template` | `compact2` | Tùy chọn | Mặc định trong `appsettings.json` là `compact2` |
| `VietQr__Enabled` | `true` | Tùy chọn | Mặc định trong `appsettings.json` là `true` |
| `SePay__ApiKey` | API Key lấy từ trang quản trị SePay | ✅ | Dùng xác thực webhook (`Authorization: Apikey <key>`) |
| `WEBSITE_TIME_ZONE` | `SE Asia Standard Time` | ✅ | Đồng bộ `DateTime.Now` trên Azure App Service theo giờ Việt Nam (`UTC+7`), tránh lệch 7 tiếng so với Client |

> **Dọn biến cũ:** Tích hợp MoMo đã được gỡ bỏ khỏi source code. Nếu trên Azure Portal còn các biến `Momo__*` cũ, có thể xóa đi cho gọn.

### 1.2. Tab **Connection strings**

*(Hoặc thêm vào App settings với tên `ConnectionStrings__DefaultConnection`)*

| Name | Value | Type |
|---|---|---|
| `DefaultConnection` | `Server=tcp:<ten-server>.database.windows.net,1433;Initial Catalog=<ten-db>;Persist Security Info=False;User ID=<user>;Password=<password>;MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;` | `SQLAzure` |

> Ở môi trường Production (`Database:SeedDemoData = false`), khi khởi động lần đầu Server sẽ tự chạy `EnsureCreated()` + `DatabaseSchemaUpgrader.UpgradeAsync()` để tạo bảng và chỉ tạo 1 tài khoản Admin gốc từ `SeedAdmin__*`, **không** bơm dữ liệu mẫu.

---

## 2. Cấu hình dịch vụ trên Azure Portal

### 2.1. Azure App Service → *Settings* → *Configuration* → *General settings*
- **Web sockets**: **On** *(bắt buộc để SignalR Hub `/hubs/support` hoạt động realtime cho sơ đồ ghế, chat hỗ trợ và tự đóng màn hình QR khi thanh toán thành công)*.
- **HTTPS Only**: **On** *(WinForms Client bản Release gọi trực tiếp qua `https://`)*.
- **Always On**: **On** *(nếu dùng gói Basic trở lên, giúp hạn chế cold start và giữ job nền `SeatLockCleanupService` tự dọn ghế hết hạn mỗi phút)*.

### 2.2. Azure SQL Server → *Security* → *Networking*
- Bật **Allow Azure services and resources to access this server** (hoặc thêm Outbound IP của App Service vào Firewall Rules) để `BusBooking.Server` kết nối được tới Azure SQL Database.

---

## 3. Cấu hình Webhook trên SePay (`my.sepay.vn`)

Vào trang quản trị SePay, cấu hình Webhook cho tài khoản ngân hàng đã khai báo ở mục `VietQr__*`:

- **Webhook URL:**
  ```text
  https://busbooking-h8b8b2b4embvgqe8.eastasia-01.azurewebsites.net/api/payments/sepay/webhook
  ```
- **Kiểu chứng thực (Authentication):** `API Key`
- **API Key:** Nhập đúng giá trị đã điền cho `SePay__ApiKey` trên Azure Portal (SePay sẽ gửi kèm header `Authorization: Apikey <key>`).
- **Sự kiện kích hoạt:** Chỉ cần nhận giao dịch tiền vào (`transferType = "in"`).
- **Quy tắc đối soát trên Server:** Tìm đơn hàng đang ở trạng thái `Chờ thanh toán` có `OrderCode` xuất hiện trong nội dung chuyển khoản (`content`, không phân biệt hoa thường) và `transferAmount >= TotalAmount`, sau đó tự động chốt vé, gửi email hóa đơn và bắn SignalR `PaymentConfirmed` về Client.

---

## 4. Kiểm tra sau khi Deploy

1. Đảm bảo code mới nhất đã được `push` lên nhánh `main` và workflow GitHub Actions chạy thành công (xanh cả 2 job `build` và `deploy`).
2. Sau khi lưu các biến môi trường ở Mục 1, bấm **Restart** App Service trên Azure Portal (hoặc Apply/Save sẽ tự restart).
3. Truy cập kiểm tra endpoint sức khỏe hệ thống:
   ```text
   https://busbooking-h8b8b2b4embvgqe8.eastasia-01.azurewebsites.net/api/health
   ```
   Kết quả mong đợi: `status: "Healthy"` và `databaseConnected: true`.
4. Kiểm tra kết nối từ **WinForms Client (`BusBooking.Client`)**:
   - Build ở chế độ **Release** sẽ dùng `BusBooking.Client/appsettings.json` (trỏ sẵn về `https://busbooking-h8b8b2b4embvgqe8.eastasia-01.azurewebsites.net`).
   - Đăng nhập bằng tài khoản `SeedAdmin__Email` / `SeedAdmin__Password` vừa cấu hình, sau đó tạo các tuyến xe, xe và tài khoản `Staff` / `Support` thật để vận hành.
