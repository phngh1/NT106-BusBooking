<div align="center">

# 🚌 BusBooking

### BusBooking - Online Bus Ticket Booking Application

![License](https://img.shields.io/badge/License-MIT-brightgreen?logo=opensourceinitiative&logoColor=white)
![Backend](https://img.shields.io/badge/Backend-ASP.NET%20Core%20Web%20API%20%7C%20.NET%208-512BD4?logo=dotnet&logoColor=white)
![Client](https://img.shields.io/badge/Client-WinForms%20%7C%20.NET%208-0078D6?logo=windows&logoColor=white)
![Database](https://img.shields.io/badge/Database-MS%20SQL%20Server-CC2927?logo=microsoftsqlserver&logoColor=white)
![Status](https://img.shields.io/badge/Status-Completed-Green)

[English](README_en.md) | [Tiếng Việt](README.md)

</div>

---

## 1. System Architecture

- **`BusBooking.Server`**: ASP.NET Core Web API (.NET 8), Entity Framework Core, MS SQL Server, JWT & SignalR.
- **`BusBooking.Client`**: C# Windows Forms (.NET 8) desktop interface.
- **`BusBooking.Shared`**: Shared DTOs, Models, and Enums library.

---

## 2. Prerequisites

1. **.NET 8 SDK** (download from the official Microsoft .NET website).
2. **MS SQL Server**:
  - Uses **SQL Server LocalDB** by default (`(localdb)\MSSQLLocalDB`, typically included with Visual Studio or available via the standalone `SqlLocalDB.msi` installer).
  - If your machine uses a different SQL Server instance (`SQLEXPRESS`, `MSSQLSERVER`, etc.), see the **SQL Server Configuration** section below.

---

## 3. SQL Server Configuration (if not using LocalDB)

Open `BusBooking.Server/appsettings.json` and update the `DefaultConnection` value to match your local SQL Server instance:

- **Using SQL Server Express (`SQLEXPRESS`)**:
```json
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=BusBookingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;"
```

- **Using SQL Server with the `sa` account**:
```json
"DefaultConnection": "Server=localhost;Database=BusBookingDb;User Id=sa;Password=YourPassword;MultipleActiveResultSets=true;TrustServerCertificate=True;"
```

## 4. Quick Start (Release):
1. Open the project root directory (containing `run_release.bat` and the `BusBooking.Server`, `BusBooking.Client`, `BusBooking.Shared`, etc. folders).
2. Double-click `run_release.bat` to run the application.
>**Note**: <br>
>**Do not close the `BusBooking.Server` window**: This window maintains the API connection for the Client application. If you close this window, the Client will lose connection. <br>
>**First run**: Compiling in Release mode may take a while. Please wait. 

## 5. License
This project is licensed under the **MIT** License - see [LICENSE](LICENSE.txt) for more details.
