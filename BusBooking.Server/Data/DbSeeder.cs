using BusBooking.Server.Entities;
using BusBooking.Server.Helpers;
using BusBooking.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Route = BusBooking.Server.Entities.Route;

namespace BusBooking.Server.Data;

public static class DbSeeder
{
    /// <summary>
    /// Khởi tạo dữ liệu mẫu idempotent khi Database mới được tạo hoặc chưa có người dùng.
    /// Mật khẩu mặc định của tất cả tài khoản mẫu: Matkhau@123
    /// </summary>
    public static async Task SeedAsync(BusBookingDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        var now = DateTime.Now;
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Matkhau@123");

        // 1. Tài khoản mẫu cho 4 vai trò (Admin, Staff, Support, Customer). Danh sách đầy đủ: TAI_KHOAN.md
        var admin = new User
        {
            FullName = "Quản Trị Viên Hệ Thống",
            Email = "admin@nhaxe.vn",
            Phone = "0901000001",
            PasswordHash = passwordHash,
            Role = UserRoles.Admin,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        var staff = new User
        {
            FullName = "Trần Văn B",
            Email = "staff@nhaxe.vn",
            Phone = "0901000002",
            PasswordHash = passwordHash,
            Role = UserRoles.Staff,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        // Tài xế thứ hai: chuyến Vũng Tàu chạy cùng giờ với chuyến Đà Lạt nên không thể dùng chung tài xế.
        var staff2 = new User
        {
            FullName = "Lê Văn C",
            Email = "driver2@nhaxe.vn",
            Phone = "0901000004",
            PasswordHash = passwordHash,
            Role = UserRoles.Staff,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        var support = new User
        {
            FullName = "Phạm Thị Hỗ Trợ",
            Email = "support@nhaxe.vn",
            Phone = "0901000003",
            PasswordHash = passwordHash,
            Role = UserRoles.Support,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        var customer = new User
        {
            FullName = "Nguyễn Văn A",
            Email = "nguyenvana@gmail.com",
            Phone = "0901234567",
            PasswordHash = passwordHash,
            Role = UserRoles.Customer,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        // Thêm nhân viên điều hành (tài xế / phụ xe), hỗ trợ viên và khách hàng để dữ liệu demo phong phú hơn.
        User NewUser(string fullName, string email, string phone, string role) => new()
        {
            FullName = fullName,
            Email = email,
            Phone = phone,
            PasswordHash = passwordHash,
            Role = role,
            Status = AccountStatuses.Active,
            CreatedAt = now
        };

        var admin2 = NewUser("Đỗ Minh Quản Lý", "quanly@nhaxe.vn", "0901000005", UserRoles.Admin);

        var driver3 = NewUser("Hoàng Văn Dũng", "driver3@nhaxe.vn", "0901000006", UserRoles.Staff);
        var driver4 = NewUser("Võ Thanh Tùng", "driver4@nhaxe.vn", "0901000007", UserRoles.Staff);
        var assistant1 = NewUser("Ngô Văn Phúc", "phuxe1@nhaxe.vn", "0901000008", UserRoles.Staff);
        var assistant2 = NewUser("Bùi Quốc Huy", "phuxe2@nhaxe.vn", "0901000009", UserRoles.Staff);

        var support2 = NewUser("Trịnh Thu Hà", "support2@nhaxe.vn", "0901000010", UserRoles.Support);

        var customer2 = NewUser("Trần Thị Bình", "tranthibinh@gmail.com", "0912345678", UserRoles.Customer);
        var customer3 = NewUser("Lê Hoàng Cường", "lehoangcuong@gmail.com", "0923456789", UserRoles.Customer);
        var customer4 = NewUser("Phạm Ngọc Dung", "phamngocdung@gmail.com", "0934567890", UserRoles.Customer);
        var customer5 = NewUser("Đặng Quốc Em", "dangquocem@gmail.com", "0945678901", UserRoles.Customer);

        db.Users.AddRange(
            admin, admin2,
            staff, staff2, driver3, driver4, assistant1, assistant2,
            support, support2,
            customer, customer2, customer3, customer4, customer5);
        await db.SaveChangesAsync();

        // 2. Loại xe (40 chỗ & Limousine 9 chỗ)
        var sleeper40 = new VehicleType
        {
            Name = "Giường nằm 40 chỗ",
            SeatCount = 40,
            Description = "Xe giường nằm 2 tầng cao cấp, điều hòa, wifi, cổng sạc USB"
        };

        var limousine9 = new VehicleType
        {
            Name = "Limousine 9 chỗ",
            SeatCount = 9,
            Description = "Xe Limousine VIP 9 ghế massage hạng thương gia"
        };

        db.VehicleTypes.AddRange(sleeper40, limousine9);
        await db.SaveChangesAsync();

        // 3. Đội xe & Lịch bảo trì
        var bus40A = new Vehicle
        {
            LicensePlate = "51B-123.45",
            VehicleTypeId = sleeper40.Id,
            Status = VehicleStatuses.Active,
            CreatedAt = now
        };

        var bus40B = new Vehicle
        {
            LicensePlate = "51B-246.80",
            VehicleTypeId = sleeper40.Id,
            Status = VehicleStatuses.Active,
            CreatedAt = now
        };

        var busLimo = new Vehicle
        {
            LicensePlate = "51B-678.90",
            VehicleTypeId = limousine9.Id,
            Status = VehicleStatuses.Active,
            CreatedAt = now
        };

        var busMaint = new Vehicle
        {
            LicensePlate = "51B-999.99",
            VehicleTypeId = sleeper40.Id,
            Status = VehicleStatuses.Maintenance,
            CreatedAt = now
        };

        db.Vehicles.AddRange(bus40A, bus40B, busLimo, busMaint);
        await db.SaveChangesAsync();

        db.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            VehicleId = busMaint.Id,
            StartDate = DateTime.Today.AddDays(-1),
            EndDate = DateTime.Today.AddDays(3),
            Note = "Bảo dưỡng định kỳ phanh, lốp và hệ thống điều hòa",
            CreatedAt = now
        });

        // 4. Tuyến xe (TP.HCM - Đà Lạt, TP.HCM - Vũng Tàu, Đà Lạt - TP.HCM)
        var routeDalat = new Route
        {
            RouteCode = "T001",
            Origin = "TP.HCM",
            Destination = "Đà Lạt",
            DistanceKm = 308,
            DurationMinutes = 450,
            Status = RouteStatuses.Active,
            CreatedAt = now
        };

        var routeVungTau = new Route
        {
            RouteCode = "T002",
            Origin = "TP.HCM",
            Destination = "Vũng Tàu",
            DistanceKm = 105,
            DurationMinutes = 150,
            Status = RouteStatuses.Active,
            CreatedAt = now
        };

        var routeReturn = new Route
        {
            RouteCode = "T003",
            Origin = "Đà Lạt",
            Destination = "TP.HCM",
            DistanceKm = 308,
            DurationMinutes = 450,
            Status = RouteStatuses.Active,
            CreatedAt = now
        };

        db.Routes.AddRange(routeDalat, routeVungTau, routeReturn);
        await db.SaveChangesAsync();

        // 5. Điểm đón / Điểm trả của từng tuyến
        var dlPickup1 = new RoutePoint { RouteId = routeDalat.Id, Type = RoutePointTypes.Pickup, Name = "Bến xe Miền Đông Mới", Address = "501 Hoàng Hữu Nam, TP. Thủ Đức, TP.HCM", Latitude = 10.8794, Longitude = 106.8143, OrderIndex = 1 };
        var dlPickup2 = new RoutePoint { RouteId = routeDalat.Id, Type = RoutePointTypes.Pickup, Name = "Văn phòng Hàng Xanh", Address = "486 Điện Biên Phủ, Bình Thạnh, TP.HCM", Latitude = 10.8012, Longitude = 106.7116, OrderIndex = 2 };
        var dlDropoff1 = new RoutePoint { RouteId = routeDalat.Id, Type = RoutePointTypes.Dropoff, Name = "Bến xe Liên tỉnh Đà Lạt", Address = "01 Tô Hiến Thành, Phường 3, Đà Lạt", Latitude = 11.9293, Longitude = 108.4455, OrderIndex = 1 };
        var dlDropoff2 = new RoutePoint { RouteId = routeDalat.Id, Type = RoutePointTypes.Dropoff, Name = "Ngã 3 Đa Phú", Address = "Đường Ankroet, Phường 7, Đà Lạt", Latitude = 11.9728, Longitude = 108.4137, OrderIndex = 2 };

        var vtPickup1 = new RoutePoint { RouteId = routeVungTau.Id, Type = RoutePointTypes.Pickup, Name = "Bến xe Miền Tây", Address = "395 Kinh Dương Vương, Bình Tân, TP.HCM", Latitude = 10.7418, Longitude = 106.6184, OrderIndex = 1 };
        var vtPickup2 = new RoutePoint { RouteId = routeVungTau.Id, Type = RoutePointTypes.Pickup, Name = "Trạm Hàng Xanh", Address = "486 Điện Biên Phủ, Bình Thạnh, TP.HCM", Latitude = 10.8012, Longitude = 106.7116, OrderIndex = 2 };
        var vtDropoff1 = new RoutePoint { RouteId = routeVungTau.Id, Type = RoutePointTypes.Dropoff, Name = "Bến xe Vũng Tàu", Address = "192 Nam Kỳ Khởi Nghĩa, TP. Vũng Tàu", Latitude = 10.3547, Longitude = 107.0843, OrderIndex = 1 };

        var rtPickup1 = new RoutePoint { RouteId = routeReturn.Id, Type = RoutePointTypes.Pickup, Name = "Bến xe Liên tỉnh Đà Lạt", Address = "01 Tô Hiến Thành, Phường 3, Đà Lạt", Latitude = 11.9293, Longitude = 108.4455, OrderIndex = 1 };
        var rtDropoff1 = new RoutePoint { RouteId = routeReturn.Id, Type = RoutePointTypes.Dropoff, Name = "Bến xe Miền Đông Mới", Address = "501 Hoàng Hữu Nam, TP. Thủ Đức, TP.HCM", Latitude = 10.8794, Longitude = 106.8143, OrderIndex = 1 };

        db.RoutePoints.AddRange(
            dlPickup1, dlPickup2, dlDropoff1, dlDropoff2,
            vtPickup1, vtPickup2, vtDropoff1,
            rtPickup1, rtDropoff1
        );
        await db.SaveChangesAsync();

        // 6. Các chuyến xe sắp khởi hành (ngày mai & ngày kia)
        var tomorrow = DateTime.Today.AddDays(1);
        var dayAfter = DateTime.Today.AddDays(2);

        var trip1 = new Trip
        {
            TripCode = "CH0101",
            RouteId = routeDalat.Id,
            VehicleId = bus40A.Id,
            DriverId = staff.Id,
            AssistantId = assistant1.Id,
            DepartureTime = tomorrow.AddHours(8),
            EstimatedArrival = tomorrow.AddHours(15).AddMinutes(30),
            Price = 280000,
            Surcharge = 0,
            Status = TripStatuses.Upcoming,
            CreatedAt = now
        };

        var trip2 = new Trip
        {
            TripCode = "CH0102",
            RouteId = routeDalat.Id,
            VehicleId = bus40B.Id,
            // Tài xế khác: Trần Văn B vừa chạy CH0101 tới Đà Lạt lúc 15:30, không kịp về TP.HCM chạy chuyến 20:00.
            DriverId = driver3.Id,
            AssistantId = assistant2.Id,
            DepartureTime = tomorrow.AddHours(20),
            EstimatedArrival = dayAfter.AddHours(3).AddMinutes(30),
            Price = 300000,
            Surcharge = 0,
            Status = TripStatuses.Upcoming,
            CreatedAt = now
        };

        var trip3 = new Trip
        {
            TripCode = "CH0201",
            RouteId = routeVungTau.Id,
            VehicleId = busLimo.Id,
            DriverId = staff2.Id,
            AssistantId = null,
            DepartureTime = tomorrow.AddHours(9),
            EstimatedArrival = tomorrow.AddHours(11).AddMinutes(30),
            Price = 180000,
            Surcharge = 0,
            Status = TripStatuses.Upcoming,
            CreatedAt = now
        };

        var trip4 = new Trip
        {
            TripCode = "CH0301",
            RouteId = routeReturn.Id,
            VehicleId = bus40A.Id,
            DriverId = staff.Id,
            AssistantId = assistant1.Id,
            DepartureTime = dayAfter.AddHours(10),
            EstimatedArrival = dayAfter.AddHours(17).AddMinutes(30),
            Price = 280000,
            Surcharge = 0,
            Status = TripStatuses.Upcoming,
            CreatedAt = now
        };

        db.Trips.AddRange(trip1, trip2, trip3, trip4);
        await db.SaveChangesAsync();

        // 7. Sinh đầy đủ ghế cho cả 4 chuyến
        var seatsTrip1 = GenerateSeatsForTrip(trip1.Id, sleeper40.SeatCount);
        var seatsTrip2 = GenerateSeatsForTrip(trip2.Id, sleeper40.SeatCount);
        var seatsTrip3 = GenerateSeatsForTrip(trip3.Id, limousine9.SeatCount);
        var seatsTrip4 = GenerateSeatsForTrip(trip4.Id, sleeper40.SeatCount);

        // Đánh dấu 1 ghế mẫu đã đặt trên chuyến CH0101 (A01)
        seatsTrip1[0].Status = SeatStatuses.Booked;

        db.TripSeats.AddRange(seatsTrip1);
        db.TripSeats.AddRange(seatsTrip2);
        db.TripSeats.AddRange(seatsTrip3);
        db.TripSeats.AddRange(seatsTrip4);
        await db.SaveChangesAsync();

        // 8. Vé mẫu đã thanh toán cho Customer
        var sampleTicket = new Ticket
        {
            TicketCode = $"VE{now:yyyyMMdd}0001",
            TripId = trip1.Id,
            SeatId = seatsTrip1[0].Id,
            CustomerId = customer.Id,
            PassengerName = customer.FullName,
            PassengerPhone = customer.Phone ?? "0901234567",
            PassengerEmail = customer.Email,
            PickupPointId = dlPickup1.Id,
            DropoffPointId = dlDropoff1.Id,
            TotalAmount = trip1.Price + trip1.Surcharge,
            Channel = BookingChannels.Online,
            Status = TicketStatuses.Paid,
            PaymentMethod = PaymentMethods.VietQR,
            PaymentTransId = 4088878653,
            PaidAt = now.AddHours(-1),
            CreatedAt = now.AddHours(-1)
        };
        db.Tickets.Add(sampleTicket);

        // 9. Thông báo mẫu
        db.Notifications.AddRange(
            new Notification
            {
                UserId = customer.Id,
                Type = NotificationTypes.PaymentConfirmed,
                Title = "Thanh toán thành công",
                Content = $"Vé {sampleTicket.TicketCode} tuyến TP.HCM - Đà Lạt đã được thanh toán qua VietQR.",
                IsRead = false,
                CreatedAt = now.AddHours(-1)
            },
            new Notification
            {
                UserId = customer.Id,
                Type = NotificationTypes.TripReminder,
                Title = "Nhắc nhở giờ khởi hành",
                Content = "Chuyến xe CH0101 sẽ khởi hành lúc 08:00 ngày mai tại Bến xe Miền Đông Mới.",
                IsRead = false,
                CreatedAt = now.AddMinutes(-30)
            }
        );

        // 10. Ticket hỗ trợ & tin nhắn mẫu
        var supportTicket = new SupportTicket
        {
            CustomerId = customer.Id,
            Title = "Hỏi về điểm đón chuyến TP.HCM - Đà Lạt 08:00",
            Status = SupportTicketStatuses.Processing,
            HandlerId = support.Id,
            CreatedAt = now.AddMinutes(-25),
            UpdatedAt = now.AddMinutes(-15)
        };
        db.SupportTickets.Add(supportTicket);
        await db.SaveChangesAsync();

        db.SupportMessages.AddRange(
            new SupportMessage
            {
                SupportTicketId = supportTicket.Id,
                SenderId = customer.Id,
                SenderRole = UserRoles.Customer,
                Content = "Chào nhà xe, cho mình hỏi chuyến 8h sáng mai có đón ở Hàng Xanh không ạ?",
                SentAt = now.AddMinutes(-25)
            },
            new SupportMessage
            {
                SupportTicketId = supportTicket.Id,
                SenderId = support.Id,
                SenderRole = UserRoles.Support,
                Content = "Chào bạn, chuyến CH0101 có điểm đón tại Văn phòng Hàng Xanh (486 Điện Biên Phủ) ạ.",
                SentAt = now.AddMinutes(-15)
            }
        );

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Dữ liệu mẫu chỉ được tạo một lần, nên sau vài ngày các chuyến mẫu đều đã khởi hành và khách
    /// không còn chuyến nào để đặt. Hàm này chạy mỗi khi Server khởi động: với mỗi tuyến đang hoạt động
    /// mà không còn chuyến "Sắp khởi hành" nào từ ngày mai trở đi (màn hình tìm chuyến mặc định chọn
    /// ngày mai), sao chép các chuyến của ngày gần nhất trên tuyến đó sang ngày mai (giữ giờ chạy, xe,
    /// tài xế, giá vé) và sinh sơ đồ ghế trống. Bỏ qua bản sao nào làm xe bị trùng lịch.
    /// Tắt bằng cấu hình Database:AutoRefreshDemoTrips = false.
    /// </summary>
    public static async Task<int> EnsureUpcomingDemoTripsAsync(BusBookingDbContext db, CancellationToken ct = default)
    {
        var tomorrow = DateTime.Today.AddDays(1);

        var routesNeedingTrips = await db.Routes
            .Where(r => r.Status == RouteStatuses.Active
                        && r.Trips.Any()
                        && !r.Trips.Any(t => t.Status == TripStatuses.Upcoming && t.DepartureTime >= tomorrow))
            .Select(r => r.Id)
            .ToListAsync(ct);

        if (routesNeedingTrips.Count == 0)
            return 0;

        // Mẫu = các chuyến (không bị hủy) thuộc ngày chạy gần nhất của mỗi tuyến cần bổ sung.
        var candidates = await db.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle).ThenInclude(v => v.VehicleType)
            .Where(t => routesNeedingTrips.Contains(t.RouteId) && t.Status != TripStatuses.Cancelled)
            .ToListAsync(ct);

        var templates = candidates
            .GroupBy(t => t.RouteId)
            .SelectMany(g =>
            {
                var latestDay = g.Max(t => t.DepartureTime.Date);
                int routeShiftDays = Math.Max(1, (tomorrow - latestDay).Days);
                return g.Where(t => t.DepartureTime.Date == latestDay)
                        .Select(t => new { Trip = t, ShiftDays = routeShiftDays });
            })
            .OrderBy(x => x.Trip.DepartureTime)
            .ToList();

        if (templates.Count == 0)
            return 0;

        // Lịch hiện có (để bản sao không làm một xe / tài xế / phụ xe chạy 2 chuyến cùng lúc,
        // kể cả thời gian nghỉ bắt buộc giữa hai chuyến).
        var windowFrom = tomorrow.AddMinutes(-ScheduleRules.TurnaroundMinutes);
        var schedule = (await db.Trips
            .AsNoTracking()
            .Where(t => t.Status != TripStatuses.Cancelled && t.EstimatedArrival >= windowFrom)
            .Select(t => new { t.VehicleId, t.DriverId, t.AssistantId, t.DepartureTime, t.EstimatedArrival })
            .ToListAsync(ct))
            .Select(w => (w.VehicleId, w.DriverId, w.AssistantId, Start: w.DepartureTime, End: w.EstimatedArrival))
            .ToList();

        bool SharesResource((int VehicleId, int DriverId, int? AssistantId, DateTime Start, DateTime End) s, Trip t)
        {
            var people = new[] { t.DriverId, t.AssistantId ?? -1 };
            return s.VehicleId == t.VehicleId
                   || people.Contains(s.DriverId)
                   || (s.AssistantId.HasValue && people.Contains(s.AssistantId.Value));
        }

        int nextSeq = (await db.Trips.MaxAsync(t => (int?)t.Id, ct) ?? 0) + 1;
        var now = DateTime.Now;
        var created = new List<(Trip Trip, int SeatCount)>();

        foreach (var item in templates)
        {
            var template = item.Trip;
            var departure = template.DepartureTime.AddDays(item.ShiftDays);
            var arrival = template.EstimatedArrival.AddDays(item.ShiftDays);
            bool busy = schedule.Any(s => SharesResource(s, template)
                                          && ScheduleRules.Clashes(s.Start, s.End, departure, arrival));
            if (busy)
                continue;
            schedule.Add((template.VehicleId, template.DriverId, template.AssistantId, departure, arrival));

            string code;
            do
            {
                code = $"CH{nextSeq:D4}";
                nextSeq++;
            }
            while (await db.Trips.AnyAsync(t => t.TripCode == code, ct));

            var trip = new Trip
            {
                TripCode = code,
                RouteId = template.RouteId,
                VehicleId = template.VehicleId,
                DriverId = template.DriverId,
                AssistantId = template.AssistantId,
                DepartureTime = departure,
                EstimatedArrival = arrival,
                Price = template.Price,
                Surcharge = template.Surcharge,
                Status = TripStatuses.Upcoming,
                CreatedAt = now
            };
            db.Trips.Add(trip);
            created.Add((trip, template.Vehicle.VehicleType.SeatCount));
        }

        if (created.Count == 0)
            return 0;

        await db.SaveChangesAsync(ct);

        foreach (var (trip, seatCount) in created)
        {
            db.TripSeats.AddRange(GenerateSeatsForTrip(trip.Id, seatCount));
        }
        await db.SaveChangesAsync(ct);

        return created.Count;
    }

    public static List<TripSeat> GenerateSeatsForTrip(int tripId, int seatCount)
    {
        var seats = new List<TripSeat>(seatCount);
        if (seatCount <= 9)
        {
            for (int i = 1; i <= seatCount; i++)
            {
                seats.Add(new TripSeat
                {
                    TripId = tripId,
                    SeatCode = $"VIP{i:D2}",
                    Status = SeatStatuses.Available
                });
            }
        }
        else
        {
            int half = seatCount / 2;
            for (int i = 1; i <= half; i++)
            {
                seats.Add(new TripSeat
                {
                    TripId = tripId,
                    SeatCode = $"A{i:D2}",
                    Status = SeatStatuses.Available
                });
            }
            for (int i = 1; i <= seatCount - half; i++)
            {
                seats.Add(new TripSeat
                {
                    TripId = tripId,
                    SeatCode = $"B{i:D2}",
                    Status = SeatStatuses.Available
                });
            }
        }

        return seats;
    }
}
