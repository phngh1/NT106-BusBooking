using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Data;

/// <summary>
/// Dự án không dùng EF Migrations: database được tạo bằng EnsureCreated(), mà EnsureCreated()
/// không làm gì nếu database đã tồn tại. Lớp này bổ sung các bảng/cột mới cho database cũ
/// (tạo trước khi có tính năng Đơn hàng) để không phải xóa database và mất dữ liệu.
/// Mọi câu lệnh đều có điều kiện IF ... nên chạy nhiều lần vẫn an toàn; với database mới tạo
/// thì EnsureCreated() đã tạo đủ và các lệnh dưới đây không làm gì.
/// Tên ràng buộc/chỉ mục khớp với tên EF Core tự sinh từ BusBookingDbContext.
/// </summary>
public static class DatabaseSchemaUpgrader
{
    public static async Task UpgradeAsync(BusBookingDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'[Orders]', N'U') IS NULL
BEGIN
    CREATE TABLE [Orders] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [OrderCode] NVARCHAR(30) NOT NULL,
        [TripId] INT NOT NULL,
        [CustomerId] INT NULL,
        [ContactName] NVARCHAR(150) NOT NULL,
        [ContactPhone] NVARCHAR(20) NOT NULL,
        [ContactEmail] NVARCHAR(150) NULL,
        [TotalAmount] DECIMAL(18,2) NOT NULL,
        [Channel] NVARCHAR(20) NOT NULL,
        [Status] NVARCHAR(30) NOT NULL,
        [PaymentMethod] NVARCHAR(50) NULL,
        [PaymentTransId] BIGINT NULL,
        [PaidAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_Orders_CreatedAt] DEFAULT (GETDATE()),
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Orders_Channel] CHECK ([Channel] IN ('Online', N'Trực tiếp')),
        CONSTRAINT [CK_Orders_Status] CHECK ([Status] IN (N'Chờ thanh toán', N'Đã thanh toán', N'Đã hủy')),
        CONSTRAINT [FK_Orders_Trips_TripId] FOREIGN KEY ([TripId]) REFERENCES [Trips] ([Id]),
        CONSTRAINT [FK_Orders_Users_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Users] ([Id])
    );
    CREATE UNIQUE INDEX [IX_Orders_OrderCode] ON [Orders] ([OrderCode]);
    CREATE INDEX [IX_Orders_CustomerId] ON [Orders] ([CustomerId]);
    CREATE INDEX [IX_Orders_Status] ON [Orders] ([Status]);
    CREATE INDEX [IX_Orders_TripId] ON [Orders] ([TripId]);
END", ct);

        await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH(N'Tickets', N'OrderId') IS NULL
BEGIN
    ALTER TABLE [Tickets] ADD [OrderId] INT NULL;
END", ct);

        await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'[FK_Tickets_Orders_OrderId]', N'F') IS NULL
BEGIN
    ALTER TABLE [Tickets] ADD CONSTRAINT [FK_Tickets_Orders_OrderId]
        FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]);
END
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Tickets_OrderId' AND object_id = OBJECT_ID(N'[Tickets]'))
BEGIN
    CREATE INDEX [IX_Tickets_OrderId] ON [Tickets] ([OrderId]);
END", ct);

        // Giữ ghế ngay khi khách bấm chọn: lưu khách đang giữ ghế.
        await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH(N'TripSeats', N'HeldByUserId') IS NULL
BEGIN
    ALTER TABLE [TripSeats] ADD [HeldByUserId] INT NULL;
END", ct);

        // Lưu vết hủy vé: thời điểm, người hủy, lý do.
        await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH(N'Tickets', N'CancelledAt') IS NULL
    ALTER TABLE [Tickets] ADD [CancelledAt] DATETIME2 NULL;
IF COL_LENGTH(N'Tickets', N'CancelledByUserId') IS NULL
    ALTER TABLE [Tickets] ADD [CancelledByUserId] INT NULL;
IF COL_LENGTH(N'Tickets', N'CancelledByName') IS NULL
    ALTER TABLE [Tickets] ADD [CancelledByName] NVARCHAR(200) NULL;
IF COL_LENGTH(N'Tickets', N'CancelReason') IS NULL
    ALTER TABLE [Tickets] ADD [CancelReason] NVARCHAR(500) NULL;", ct);

        // Tọa độ điểm đón/trả & thông tin đặt xe trung chuyển tận nơi theo bán kính.
        await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH(N'RoutePoints', N'Latitude') IS NULL
    ALTER TABLE [RoutePoints] ADD [Latitude] FLOAT NULL;
IF COL_LENGTH(N'RoutePoints', N'Longitude') IS NULL
    ALTER TABLE [RoutePoints] ADD [Longitude] FLOAT NULL;

IF COL_LENGTH(N'Orders', N'ShuttleAddress') IS NULL
    ALTER TABLE [Orders] ADD [ShuttleAddress] NVARCHAR(300) NULL;
IF COL_LENGTH(N'Orders', N'ShuttleLat') IS NULL
    ALTER TABLE [Orders] ADD [ShuttleLat] FLOAT NULL;
IF COL_LENGTH(N'Orders', N'ShuttleLng') IS NULL
    ALTER TABLE [Orders] ADD [ShuttleLng] FLOAT NULL;
IF COL_LENGTH(N'Orders', N'ShuttleDistanceKm') IS NULL
    ALTER TABLE [Orders] ADD [ShuttleDistanceKm] FLOAT NULL;

IF COL_LENGTH(N'Tickets', N'ShuttleAddress') IS NULL
    ALTER TABLE [Tickets] ADD [ShuttleAddress] NVARCHAR(300) NULL;
IF COL_LENGTH(N'Tickets', N'ShuttleLat') IS NULL
    ALTER TABLE [Tickets] ADD [ShuttleLat] FLOAT NULL;
IF COL_LENGTH(N'Tickets', N'ShuttleLng') IS NULL
    ALTER TABLE [Tickets] ADD [ShuttleLng] FLOAT NULL;
IF COL_LENGTH(N'Tickets', N'ShuttleDistanceKm') IS NULL
    ALTER TABLE [Tickets] ADD [ShuttleDistanceKm] FLOAT NULL;", ct);

        await db.Database.ExecuteSqlRawAsync(@"
UPDATE [RoutePoints] SET [Latitude] = 10.8794, [Longitude] = 106.8143 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Miền Đông Mới%';
UPDATE [RoutePoints] SET [Latitude] = 10.8012, [Longitude] = 106.7116 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Hàng Xanh%';
UPDATE [RoutePoints] SET [Latitude] = 10.7418, [Longitude] = 106.6184 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Miền Tây%';
UPDATE [RoutePoints] SET [Latitude] = 11.9293, [Longitude] = 108.4455 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Đà Lạt%';
UPDATE [RoutePoints] SET [Latitude] = 11.9728, [Longitude] = 108.4137 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Đa Phú%';
UPDATE [RoutePoints] SET [Latitude] = 10.3547, [Longitude] = 107.0843 WHERE [Latitude] IS NULL AND [Name] LIKE N'%Vũng Tàu%';", ct);

        // Đã bỏ trạng thái "Đã xác nhận": chuyển vé/đơn cũ về "Đã thanh toán" rồi siết lại ràng buộc CHECK.
        await db.Database.ExecuteSqlRawAsync(@"
UPDATE [Tickets] SET [Status] = N'Đã thanh toán' WHERE [Status] = N'Đã xác nhận';
UPDATE [Orders] SET [Status] = N'Đã thanh toán' WHERE [Status] = N'Đã xác nhận';

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Tickets_Status' AND definition LIKE N'%Đã xác nhận%')
BEGIN
    ALTER TABLE [Tickets] DROP CONSTRAINT [CK_Tickets_Status];
    ALTER TABLE [Tickets] ADD CONSTRAINT [CK_Tickets_Status]
        CHECK ([Status] IN (N'Chờ thanh toán', N'Đã thanh toán', N'Đã hủy'));
END
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Orders_Status' AND definition LIKE N'%Đã xác nhận%')
BEGIN
    ALTER TABLE [Orders] DROP CONSTRAINT [CK_Orders_Status];
    ALTER TABLE [Orders] ADD CONSTRAINT [CK_Orders_Status]
        CHECK ([Status] IN (N'Chờ thanh toán', N'Đã thanh toán', N'Đã hủy'));
END", ct);

        // SQL Server Express bật sẵn AUTO_CLOSE: hễ không còn kết nối là database bị đóng, request kế tiếp
        // phải chờ mở lại (có lần mất ~20 giây) khiến Client báo "quá thời gian chờ". Tắt đi nếu đang bật.
        try
        {
            await db.Database.ExecuteSqlRawAsync(@"
IF EXISTS (SELECT 1 FROM sys.databases WHERE database_id = DB_ID() AND is_auto_close_on = 1)
    ALTER DATABASE CURRENT SET AUTO_CLOSE OFF;", ct);
        }
        catch (Exception)
        {
            // Tài khoản SQL không có quyền ALTER DATABASE: bỏ qua, ứng dụng vẫn chạy bình thường.
        }
    }
}
