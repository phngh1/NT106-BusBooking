using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Hubs;
using BusBooking.Server.Middleware;
using BusBooking.Server.Services;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Database (Entity Framework Core + MS SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Chưa cấu hình ConnectionStrings:DefaultConnection trong appsettings.json hoặc biến môi trường.");

builder.Services.AddDbContext<BusBookingDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));

// Application Services (Auth, Email SMTP, Token Revocation, Booking & VietQR)
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<ITokenRevocationService, MemoryTokenRevocationService>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddSingleton<ISeatBroadcaster, SeatBroadcaster>();
builder.Services.AddScoped<ISeatLockService, SeatLockService>();
builder.Services.AddScoped<IVietQrService, VietQrService>();
builder.Services.AddScoped<IPaymentConfirmationService, PaymentConfirmationService>();
builder.Services.AddScoped<IAiSupportService, AiSupportService>();
builder.Services.AddScoped<IShuttleLocationService, ShuttleLocationService>();
builder.Services.AddHostedService<SeatLockCleanupService>();

// 2. Controllers & chuẩn hóa JSON camelCase + Validation error response thống nhất
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Dữ liệu không hợp lệ" : e.ErrorMessage)
            .ToList();

        string message = errors.Count > 0 ? string.Join("; ", errors) : "Dữ liệu gửi lên thiếu hoặc sai định dạng";
        return new BadRequestObjectResult(ApiResponse.Fail(message));
    };
});

// 3. JWT Bearer Authentication
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtSecret = jwtSection["SecretKey"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException(
        "Chưa cấu hình Jwt:SecretKey (tối thiểu 32 ký tự). " +
        "Môi trường Development dùng appsettings.Development.json; " +
        "môi trường thật hãy đặt biến môi trường Jwt__SecretKey hoặc dùng 'dotnet user-secrets'.");
}
var jwtIssuer = jwtSection["Issuer"] ?? "BusBooking.Server";
var jwtAudience = jwtSection["Audience"] ?? "BusBooking.Client";
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = signingKey,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var revocationService = context.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
            string? jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (!string.IsNullOrWhiteSpace(jti) && revocationService.IsTokenRevoked(jti))
            {
                context.Fail("Token đã bị thu hồi sau khi đăng xuất");
                return;
            }
    
            // Token vẫn còn hạn nhưng tài khoản đã bị khóa (hoặc không còn tồn tại) thì chặn ngay,
            // không đợi token hết hạn 24 giờ. Áp dụng cho cả REST API lẫn kết nối SignalR.
            string? rawId = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                            ?? context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!int.TryParse(rawId, out int userId))
            {
                context.Fail("Token không chứa mã người dùng hợp lệ");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<BusBookingDbContext>();
            string? status = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Status)
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (status == null)
            {
                context.Fail("Tài khoản không còn tồn tại");
            }
            else if (status == AccountStatuses.Locked)
            {
                context.HttpContext.Items[AccountLockedItemKey] = true;
                context.Fail("Tài khoản đã bị khóa");
            }
        },
        OnChallenge = async context =>
        {
            context.HandleResponse();
            bool locked = context.HttpContext.Items.ContainsKey(AccountLockedItemKey);
            await ExceptionHandlingMiddleware.WriteErrorResponseAsync(
                context.HttpContext,
                locked ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized,
                locked ? "Tài khoản của bạn đã bị khóa" : "Token thiếu hoặc không hợp lệ");
        },
        OnForbidden = async context =>
        {
            await ExceptionHandlingMiddleware.WriteErrorResponseAsync(
                context.HttpContext,
                HttpStatusCode.Forbidden,
                "Không đủ quyền truy cập");
        }
    };
});

builder.Services.AddAuthorization();

// 3b. Rate Limiting chống spam đăng nhập / gửi OTP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, _) =>
    {
        await ExceptionHandlingMiddleware.WriteErrorResponseAsync(
            context.HttpContext,
            HttpStatusCode.TooManyRequests,
            "Bạn thao tác quá nhanh, vui lòng thử lại sau ít phút.");
    };

    options.AddPolicy("auth-strict", httpContext =>
    {
        string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});

// 4. SignalR (WebSocket Real-time)
builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

// 5. CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()
              .SetIsOriginAllowed(origin =>
              {
                  if (allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
                      return true;
                  return builder.Environment.IsDevelopment()
                         && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                         && (uri.Host == "localhost" || uri.Host == "127.0.0.1");
              });
    });
});

// 6. Swagger / OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "BusBooking API - Hệ thống Đặt vé xe trực tuyến",
        Version = "v1",
        Description = "ASP.NET Core Web API (.NET 8) cho hệ thống đặt vé xe trực tuyến"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Nhập JWT token theo định dạng: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Nhận diện đúng HTTPS/IP thật đứng sau Reverse Proxy của Azure App Service
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

// Global exception handler (luôn trả chuẩn { success, message, data })
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(ApiResponse.Ok(new
{
    system = "Hệ thống Đặt vé xe trực tuyến (BusBooking)",
    version = "1.0.0",
    status = "Online",
    signalRHub = "/hubs/support",
    healthCheck = "/api/health"
}, "BusBooking Server đang hoạt động")));

app.MapControllers();
app.MapHub<SupportHub>("/hubs/support");

// Khởi tạo Database & Seed Data tự động
var autoInit = app.Configuration.GetValue("Database:AutoInitialize", true);
if (autoInit)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<BusBookingDbContext>();

    try
    {
        var pendingMigrations = await db.Database.GetPendingMigrationsAsync();
        if (pendingMigrations.Any())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        // Bổ sung bảng Orders / cột Tickets.OrderId cho database tạo từ phiên bản cũ.
        await DatabaseSchemaUpgrader.UpgradeAsync(db);

        // CHỈ nạp dữ liệu mẫu (DbSeeding) ở môi trường Development (tránh bơm dữ liệu ảo lên Azure)
        bool shouldSeedDemo = app.Configuration.GetValue("Database:SeedDemoData", app.Environment.IsDevelopment());
        if (shouldSeedDemo)
        {
            await DbSeeder.SeedAsync(db);

            if (app.Configuration.GetValue("Database:AutoRefreshDemoTrips", true))
            {
                int added = await DbSeeder.EnsureUpcomingDemoTripsAsync(db);
                if (added > 0)
                    logger.LogInformation("Đã tạo thêm {Count} chuyến xe mẫu sắp khởi hành.", added);
            }
            logger.LogInformation("Database BusBookingDb đã sẵn sàng và hoàn tất Seed Data mẫu.");
        }
        else
        {
            // Ở Production (Azure): chỉ tạo duy nhất 1 tài khoản Admin gốc nếu chưa có Admin nào
            if (!await db.Users.AnyAsync(u => u.Role == UserRoles.Admin))
            {
                string? adminEmail = app.Configuration["SeedAdmin:Email"]?.Trim().ToLowerInvariant();
                string? adminPass = app.Configuration["SeedAdmin:Password"];

                if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPass))
                {
                    db.Users.Add(new User
                    {
                        FullName = "Quản trị viên hệ thống",
                        Email = adminEmail,
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPass),
                        Role = UserRoles.Admin,
                        Status = AccountStatuses.Active,
                        CreatedAt = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                    logger.LogInformation("Đã khởi tạo tài khoản Admin gốc: {Email}", adminEmail);
                }
            }
            if (!await db.VehicleTypes.AnyAsync())
            {
                db.VehicleTypes.AddRange(
                    new VehicleType
                    {
                        Name = "Giường nằm 40 chỗ",
                        SeatCount = 40,
                        Description = "Xe giường nằm 2 tầng cao cấp, điều hòa, wifi, cổng sạc USB"
                    },
                    new VehicleType
                    {
                        Name = "Limousine 9 chỗ",
                        SeatCount = 9,
                        Description = "Xe Limousine VIP 9 ghế massage hạng thương gia"
                    });
                await db.SaveChangesAsync();
                logger.LogInformation("Đã khởi tạo danh mục loại xe mặc định.");
            }

            logger.LogInformation("Database BusBookingDb đã sẵn sàng (chế độ Production - không nạp dữ liệu mẫu).");
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Không thể tự động khởi tạo/kết nối MS SQL Server khi khởi động. Vui lòng kiểm tra ConnectionString hoặc dịch vụ SQL Server.");
    }
}

app.Run();

public partial class Program
{
    /// <summary>Đánh dấu trong HttpContext.Items khi token hợp lệ nhưng tài khoản đã bị khóa.</summary>
    internal const string AccountLockedItemKey = "__account_locked";
}