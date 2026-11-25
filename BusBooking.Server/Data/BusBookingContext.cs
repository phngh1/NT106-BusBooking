using System;
using System.Collections.Generic;
using BusBooking.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Data;

public partial class BusBookingContext : DbContext
{
    public BusBookingContext()
    {
    }

    public BusBookingContext(DbContextOptions<BusBookingContext> options)
        : base(options)
    {
    }

    public virtual DbSet<MaintenanceSchedule> MaintenanceSchedules { get; set; }

    public virtual DbSet<Notification> Notifications { get; set; }

    public virtual DbSet<OtpCode> OtpCodes { get; set; }

    public virtual DbSet<Route> Routes { get; set; }

    public virtual DbSet<RoutePoint> RoutePoints { get; set; }

    public virtual DbSet<SupportMessage> SupportMessages { get; set; }

    public virtual DbSet<SupportTicket> SupportTickets { get; set; }

    public virtual DbSet<Ticket> Tickets { get; set; }

    public virtual DbSet<Trip> Trips { get; set; }

    public virtual DbSet<TripSeat> TripSeats { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Vehicle> Vehicles { get; set; }

    public virtual DbSet<VehicleType> VehicleTypes { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlServer("Name=DefaultConnection");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MaintenanceSchedule>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Maintena__3214EC0788EF5B52");

            entity.HasIndex(e => e.VehicleId, "IX_MaintenanceSchedules_VehicleId");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Note).HasMaxLength(255);

            entity.HasOne(d => d.Vehicle).WithMany(p => p.MaintenanceSchedules)
                .HasForeignKey(d => d.VehicleId)
                .HasConstraintName("FK_MaintenanceSchedules_Vehicles");
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Notifica__3214EC078790ABEC");

            entity.HasIndex(e => new { e.UserId, e.IsRead }, "IX_Notifications_UserId_IsRead");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Type).HasMaxLength(50);

            entity.HasOne(d => d.User).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("FK_Notifications_Users");
        });

        modelBuilder.Entity<OtpCode>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__OtpCodes__3214EC077D156D5F");

            entity.HasIndex(e => new { e.Email, e.Purpose, e.Code }, "IX_OtpCodes_Email_Purpose_Code");

            entity.HasIndex(e => e.TempToken, "IX_OtpCodes_TempToken");

            entity.Property(e => e.Code)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Purpose)
                .HasMaxLength(30)
                .IsUnicode(false)
                .HasDefaultValue("Register");
            entity.Property(e => e.TempToken)
                .HasMaxLength(64)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Routes__3214EC0794F0A91D");

            entity.HasIndex(e => new { e.Origin, e.Destination }, "UQ_Routes_Origin_Destination").IsUnique();

            entity.HasIndex(e => e.RouteCode, "UQ__Routes__FDC34585D2A51839").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Destination).HasMaxLength(100);
            entity.Property(e => e.DistanceKm).HasColumnType("decimal(8, 2)");
            entity.Property(e => e.Origin).HasMaxLength(100);
            entity.Property(e => e.RouteCode)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Hoạt động");
        });

        modelBuilder.Entity<RoutePoint>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__RoutePoi__3214EC0749953031");

            entity.HasIndex(e => new { e.RouteId, e.Type }, "IX_RoutePoints_RouteId_Type");

            entity.Property(e => e.Address).HasMaxLength(250);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.OrderIndex).HasDefaultValue(1);
            entity.Property(e => e.Type)
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.HasOne(d => d.Route).WithMany(p => p.RoutePoints)
                .HasForeignKey(d => d.RouteId)
                .HasConstraintName("FK_RoutePoints_Routes");
        });

        modelBuilder.Entity<SupportMessage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__SupportM__3214EC07C69FD3F6");

            entity.HasIndex(e => new { e.SupportTicketId, e.SentAt }, "IX_SupportMessages_SupportTicketId_SentAt");

            entity.Property(e => e.SenderRole).HasMaxLength(30);
            entity.Property(e => e.SentAt).HasDefaultValueSql("(getdate())");

            entity.HasOne(d => d.Sender).WithMany(p => p.SupportMessages)
                .HasForeignKey(d => d.SenderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SupportMessages_Users");

            entity.HasOne(d => d.SupportTicket).WithMany(p => p.SupportMessages)
                .HasForeignKey(d => d.SupportTicketId)
                .HasConstraintName("FK_SupportMessages_SupportTickets");
        });

        modelBuilder.Entity<SupportTicket>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__SupportT__3214EC079650F965");

            entity.HasIndex(e => e.CustomerId, "IX_SupportTickets_CustomerId");

            entity.HasIndex(e => e.Status, "IX_SupportTickets_Status");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Status)
                .HasMaxLength(50)
                .HasDefaultValue("Chờ xử lý");
            entity.Property(e => e.Title).HasMaxLength(255);
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("(getdate())");

            entity.HasOne(d => d.Customer).WithMany(p => p.SupportTicketCustomers)
                .HasForeignKey(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SupportTickets_Customer");

            entity.HasOne(d => d.Handler).WithMany(p => p.SupportTicketHandlers)
                .HasForeignKey(d => d.HandlerId)
                .HasConstraintName("FK_SupportTickets_Handler");
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Tickets__3214EC070E509600");

            entity.HasIndex(e => e.CustomerId, "IX_Tickets_CustomerId");

            entity.HasIndex(e => e.Status, "IX_Tickets_Status");

            entity.HasIndex(e => e.TripId, "IX_Tickets_TripId");

            entity.HasIndex(e => e.TicketCode, "UQ__Tickets__598CF7A3D700E625").IsUnique();

            entity.Property(e => e.Channel)
                .HasMaxLength(20)
                .HasDefaultValue("Online");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.PassengerEmail).HasMaxLength(150);
            entity.Property(e => e.PassengerName).HasMaxLength(150);
            entity.Property(e => e.PassengerPhone)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.PaymentMethod).HasMaxLength(50);
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Chờ thanh toán");
            entity.Property(e => e.TicketCode)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.Customer).WithMany(p => p.Tickets)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK_Tickets_Users");

            entity.HasOne(d => d.DropoffPoint).WithMany(p => p.TicketDropoffPoints)
                .HasForeignKey(d => d.DropoffPointId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Tickets_DropoffPoint");

            entity.HasOne(d => d.PickupPoint).WithMany(p => p.TicketPickupPoints)
                .HasForeignKey(d => d.PickupPointId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Tickets_PickupPoint");

            entity.HasOne(d => d.Seat).WithMany(p => p.Tickets)
                .HasForeignKey(d => d.SeatId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Tickets_TripSeats");

            entity.HasOne(d => d.Trip).WithMany(p => p.Tickets)
                .HasForeignKey(d => d.TripId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Tickets_Trips");
        });

        modelBuilder.Entity<Trip>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Trips__3214EC0779555E6D");

            entity.HasIndex(e => new { e.RouteId, e.DepartureTime }, "IX_Trips_RouteId_DepartureTime");

            entity.HasIndex(e => e.TripCode, "UQ__Trips__4992CD16AD8790F3").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Price).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Sắp khởi hành");
            entity.Property(e => e.Surcharge).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TripCode)
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.HasOne(d => d.Assistant).WithMany(p => p.TripAssistants)
                .HasForeignKey(d => d.AssistantId)
                .HasConstraintName("FK_Trips_Assistant");

            entity.HasOne(d => d.Driver).WithMany(p => p.TripDrivers)
                .HasForeignKey(d => d.DriverId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Driver");

            entity.HasOne(d => d.Route).WithMany(p => p.Trips)
                .HasForeignKey(d => d.RouteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Routes");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.Trips)
                .HasForeignKey(d => d.VehicleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Trips_Vehicles");
        });

        modelBuilder.Entity<TripSeat>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TripSeat__3214EC07E13610F8");

            entity.HasIndex(e => new { e.TripId, e.Status }, "IX_TripSeats_TripId_Status");

            entity.HasIndex(e => new { e.TripId, e.SeatCode }, "UQ_TripSeats_TripId_SeatCode").IsUnique();

            entity.Property(e => e.RowVersion)
                .IsRowVersion()
                .IsConcurrencyToken();
            entity.Property(e => e.SeatCode)
                .HasMaxLength(10)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Trống");

            entity.HasOne(d => d.Trip).WithMany(p => p.TripSeats)
                .HasForeignKey(d => d.TripId)
                .HasConstraintName("FK_TripSeats_Trips");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Users__3214EC0725512FAE");

            entity.HasIndex(e => e.Role, "IX_Users_Role");

            entity.HasIndex(e => e.Email, "UQ__Users__A9D10534574A55E4").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.FullName).HasMaxLength(150);
            entity.Property(e => e.PasswordHash).HasMaxLength(256);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Role)
                .HasMaxLength(20)
                .HasDefaultValue("Customer");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValue("Hoạt động");
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Vehicles__3214EC07AD32CB08");

            entity.HasIndex(e => e.LicensePlate, "UQ__Vehicles__026BC15C89748B2C").IsUnique();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.LicensePlate)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Status)
                .HasMaxLength(30)
                .HasDefaultValue("Hoạt động");

            entity.HasOne(d => d.VehicleType).WithMany(p => p.Vehicles)
                .HasForeignKey(d => d.VehicleTypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Vehicles_VehicleTypes");
        });

        modelBuilder.Entity<VehicleType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__VehicleT__3214EC074D8E0D3B");

            entity.HasIndex(e => e.Name, "UQ__VehicleT__737584F6BE68F22D").IsUnique();

            entity.Property(e => e.Description).HasMaxLength(255);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
