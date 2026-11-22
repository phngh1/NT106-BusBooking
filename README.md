<div align="center">

# 🚌 BusBooking - Ứng dụng Đặt vé xe trực tuyến

### BusBooking

![License](https://img.shields.io/badge/License-MIT-brightgreen?logo=opensourceinitiative&logoColor=white)
![Backend](https://img.shields.io/badge/Backend-ASP.NET%20Core%20Web%20API%20%7C%20.NET%208-512BD4?logo=dotnet&logoColor=white)
![Client](https://img.shields.io/badge/Client-WinForms%20%7C%20.NET%208-0078D6?logo=windows&logoColor=white)
![Database](https://img.shields.io/badge/Database-MS%20SQL%20Server-CC2927?logo=microsoftsqlserver&logoColor=white)
![Status](https://img.shields.io/badge/Status-Work%20in%20Progress-orange)

**Mục tiêu:** Hệ thống đặt vé xe khách trực tuyến gồm `BusBooking.Server` (ASP.NET Core Web API .NET 8, Entity Framework Core, MS SQL Server, JWT & SignalR), `BusBooking.Client` (Giao diện desktop C# Windows Forms .NET 8) và `BusBooking.Shared` (Thư viện DTOs, Models, Enums dùng chung).

</div>

---

## 1. Kiến trúc hệ thống

- **`BusBooking.Server`**: ASP.NET Core Web API (.NET 8), Entity Framework Core, MS SQL Server, JWT & SignalR.
- **`BusBooking.Client`**: Giao diện desktop C# Windows Forms (.NET 8).
- **`BusBooking.Shared`**: Thư viện DTOs, Models và Enums dùng chung.

---

## 2. Yêu cầu cài đặt trên máy

1. **.NET 8 SDK** (tải tại trang chủ Microsoft .NET).
2. **MS SQL Server**:
   - Mặc định dùng **SQL Server LocalDB** (`(localdb)\MSSQLLocalDB`, thường có sẵn khi cài Visual Studio hoặc cài riêng gói `SqlLocalDB.msi`).
   - Nếu máy bạn dùng SQL Server bản khác (`SQLEXPRESS`, `MSSQLSERVER`...), xem mục **Cấu hình SQL Server** bên dưới.

---

## 3. Cấu hình SQL Server (nếu không dùng LocalDB)

Mở file `BusBooking.Server/appsettings.json` và sửa giá trị `DefaultConnection` cho khớp với SQL Server trên máy bạn:

- **Dùng SQL Server Express (`SQLEXPRESS`)**:
```json
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=BusBookingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;"
```

- **Dùng SQL Server với tài khoản `sa`**:
```json
"DefaultConnection": "Server=localhost;Database=BusBookingDb;User Id=sa;Password=MatKhauCuaBan;MultipleActiveResultSets=true;TrustServerCertificate=True;"
```