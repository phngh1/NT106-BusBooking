using System.Diagnostics;
using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using FontAwesome.Sharp;
using QRCoder;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Màn hình Thanh toán VietQR: hiển thị thông tin vé, tải/sinh mã QR, nút giả lập/kiểm tra fallback và tự động xác nhận qua SignalR.
/// </summary>
public class frmPaymentQR : Form
{
    private readonly BookingResponseData _booking;
    private readonly PictureBox _picQr;
    private readonly BadgeLabel _statusBadge;
    private readonly Label _lblHint;
    private readonly ModernButton _btnSimulatePaid;
    private readonly ModernButton _btnCheckStatus;
    private readonly bool _isRemoteQrUrl;
    private bool _isPaid;

    public bool PaymentCompleted => _isPaid;

    public frmPaymentQR(
        BookingResponseData booking,
        TripSearchItemDto? trip = null,
        string? seatCode = null,
        string? passengerName = null)
    {
        _booking = booking;
        string qrPayload = GetQrPayload();
        _isRemoteQrUrl = IsHttpUrl(qrPayload);

        Text = $"Thanh toán VietQR - Đơn {booking.OrderCode}";
        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Size = new Size(600, Math.Min(700, Math.Max(560, workArea.Height - 24)));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22);
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 14);

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(24)
        };

        var qrHeader = new RoundedCardPanel
        {
            Location = new Point(24, 20),
            Size = new Size(492, 64),
            CornerRadius = 12,
            SurfaceColor = AppTheme.VietQrBrand,
            BorderThickness = 0,
            Padding = new Padding(16, 10, 16, 10)
        };

        var iconQr = new IconPictureBox
        {
            IconChar = IconChar.Qrcode,
            IconSize = 28,
            IconColor = Color.White,
            BackColor = AppTheme.VietQrBrand,
            Location = new Point(16, 16),
            Size = new Size(32, 32),
            SizeMode = PictureBoxSizeMode.CenterImage
        };

        var lblHeaderTitle = new Label
        {
            Text = "CHUYỂN KHOẢN NGÂN HÀNG VIETQR",
            Font = AppTheme.CardTitleFont,
            ForeColor = Color.White,
            BackColor = AppTheme.VietQrBrand,
            AutoSize = true,
            Location = new Point(58, 12)
        };

        var lblOrder = new Label
        {
            Text = $"Mã vé: {booking.OrderCode}  •  Đơn: {booking.Payment?.OrderId ?? booking.OrderCode}",
            Font = AppTheme.CaptionFont,
            ForeColor = Color.FromArgb(204, 251, 241),
            BackColor = AppTheme.VietQrBrand,
            AutoSize = false,
            Size = new Size(450, 24),
            Location = new Point(58, 36)
        };
        qrHeader.Controls.AddRange(new Control[] { iconQr, lblHeaderTitle, lblOrder });

        // Tóm tắt thông tin vé
        var ticketSummary = new RoundedCardPanel
        {
            Location = new Point(24, 94),
            Size = new Size(492, 56),
            CornerRadius = 10,
            SurfaceColor = AppTheme.SubtleBg,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(12, 8, 12, 8)
        };
        string summaryLine1 = trip != null
            ? $"{trip.Origin} → {trip.Destination} ({trip.DepartureTime:HH:mm dd/MM})"
            : $"Vé đặt chỗ #{booking.OrderCode}";
        string summaryLine2 = $"Ghế: {seatCode ?? "--"}   •   Hành khách: {passengerName ?? SessionManager.CurrentUser?.FullName ?? "--"}";

        ticketSummary.Controls.Add(new Label
        {
            Text = summaryLine1,
            Font = AppTheme.CaptionBoldFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.SubtleBg,
            AutoSize = true,
            Location = new Point(12, 8)
        });
        ticketSummary.Controls.Add(new Label
        {
            Text = summaryLine2,
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = AppTheme.SubtleBg,
            AutoSize = true,
            Location = new Point(12, 29)
        });

        var lblAmount = new Label
        {
            Text = AppTheme.FormatVnd(booking.TotalAmount),
            Font = new Font("Segoe UI", 21f, FontStyle.Bold),
            ForeColor = AppTheme.Accent,
            BackColor = AppTheme.CardSurface,
            Location = new Point(24, 156),
            Size = new Size(492, 38),
            TextAlign = ContentAlignment.MiddleCenter
        };

        _statusBadge = new BadgeLabel
        {
            Location = new Point(165, 198),
            Size = new Size(210, 28)
        };
        _statusBadge.SetSemanticStatus(booking.Status);

        var qrFrame = new RoundedCardPanel
        {
            Size = new Size(210, 210),
            Location = new Point(165, 236),
            CornerRadius = 12,
            SurfaceColor = Color.White,
            BorderColor = AppTheme.VietQrBrand,
            BorderThickness = 2,
            Padding = new Padding(10)
        };

        _picQr = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            Image = _isRemoteQrUrl ? null : GenerateQrBitmap(qrPayload)
        };
        qrFrame.Controls.Add(_picQr);

        _lblHint = new Label
        {
            Text = _isRemoteQrUrl
                ? "Đang tải mã VietQR..."
                : "Quét mã VietQR bằng ứng dụng Ngân hàng hoặc nhấn nút bên dưới.",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            UseMnemonic = false,
            Location = new Point(24, 456),
            Size = new Size(492, 36),
            TextAlign = ContentAlignment.MiddleCenter
        };

        _btnSimulatePaid = new ModernButton
        {
            Text = "Xác nhận thanh toán",
            Icon = IconChar.CheckCircle,
            FillColor = AppTheme.VietQrBrand,
            HoverColor = Color.FromArgb(17, 94, 89),
            ForeColor = Color.White,
            Location = new Point(24, 502),
            Size = new Size(238, 40)
        };
        _btnSimulatePaid.Click += async (_, _) => await SimulatePaymentAsync(); // goi ham gia de mo phong thanh toan
#if !DEBUG
        _btnSimulatePaid.Visible = false;
        _btnSimulatePaid.Enabled = false;
#endif
        // Check trang thai thanh toan
        _btnCheckStatus = new ModernButton
        {
            Text = "Kiểm tra trạng thái",
            Icon = IconChar.SyncAlt,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            BorderColor = AppTheme.Primary,
            BorderWidth = 1,
#if DEBUG
            Location = new Point(278, 502),
            Size = new Size(238, 40)
#else
            Location = new Point(120, 502),
            Size = new Size(300, 40)
#endif
        };
        _btnCheckStatus.Click += async (_, _) => await CheckPaymentStatusAsync();

        // Hien bang
        card.Controls.AddRange(new Control[]
        {
            qrHeader, ticketSummary, lblAmount, _statusBadge,
            qrFrame, _lblHint,
             _btnCheckStatus, _btnSimulatePaid // Them vao nut gia lap
        });

        Controls.Add(card);
        SignalRService.Instance.PaymentConfirmed += OnRealtimePaymentConfirmed;
        SignalRService.Instance.ConnectionStateChanged += OnSignalRStateChanged;
        Load += async (_, _) =>
        {
            await SignalRService.Instance.JoinOrderAsync(_booking.OrderId);
            if (_isRemoteQrUrl)
                await TryLoadRemoteQrImageAsync();
        };
        FormClosed += (_, _) =>
        {
            SignalRService.Instance.PaymentConfirmed -= OnRealtimePaymentConfirmed;
            SignalRService.Instance.ConnectionStateChanged -= OnSignalRStateChanged;
            _ = SignalRService.Instance.LeaveOrderAsync(_booking.OrderId);
            _picQr.Image?.Dispose();
        };
    }

    private static bool IsHttpUrl(string value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void OnSignalRStateChanged(bool connected)
    {
        if (connected && _booking.OrderId > 0)
            _ = SignalRService.Instance.JoinOrderAsync(_booking.OrderId);
    }

    private string GetQrPayload()
    {
        if (!string.IsNullOrWhiteSpace(_booking.Payment?.QrCodeUrl))
            return _booking.Payment.QrCodeUrl;
        if (!string.IsNullOrWhiteSpace(_booking.Payment?.PayUrl))
            return _booking.Payment.PayUrl;
        return $"VIETQR|{_booking.OrderCode}|{(long)_booking.TotalAmount}";
    }

    private async Task TryLoadRemoteQrImageAsync()
    {
        string qrUrl = GetQrPayload();
        if (!IsHttpUrl(qrUrl))
            return;

        byte[]? bytes = await ApiClient.DownloadBytesAsync(qrUrl);
        if (IsDisposed)
            return;

        if (bytes != null && bytes.Length > 0)
        {
            try
            {
                using var ms = new MemoryStream(bytes);
                using var img = Image.FromStream(ms);
                var loaded = new Bitmap(img);
                var old = _picQr.Image;
                _picQr.Image = loaded;
                old?.Dispose();
                if (!_isPaid)
                {
                    _lblHint.Text = "Quét mã VietQR bằng ứng dụng Ngân hàng (tự động xác nhận) hoặc nhấn nút bên dưới.";
                }
                return;
            }
            catch
            {
                // Ảnh tải về không hợp lệ -> fallback về QRCoder
            }
        }

        var fallbackOld = _picQr.Image;
        _picQr.Image = GenerateQrBitmap(qrUrl);
        fallbackOld?.Dispose();
        if (!_isPaid)
        {
            _lblHint.Text = "Không tải được ảnh VietQR, hiển thị mã QR dự phòng.";
        }
    }

    private void OnRealtimePaymentConfirmed(PaymentConfirmedEventDto evt)
    {
        // Kiem tra thong bao vua bay toi co dung voi ID order ko
        if (evt.OrderId != _booking.OrderId &&
            !string.Equals(evt.OrderCode, _booking.OrderCode, StringComparison.OrdinalIgnoreCase))
            return;
        // Check dung don hang da paid chuyen luong du lieu len giao dien UI
        if (evt.Status == TicketStatuses.Paid)
            SignalRService.SafeInvoke(this, () => MarkPaymentCompleted(evt.Status)); // Dung safeinvoke
    }
    // Ham xu ly thong bao xac nhan hay dang cho thanh toan
    private async Task CheckPaymentStatusAsync()
    {
        if (_isPaid) return;

        await UiHelper.RunButtonActionAsync(_btnCheckStatus, "Đang kiểm tra...", async () =>
        {
            var res = await ApiClient.GetAsync<PaymentStatusResponseData>(
                $"api/bookings/orders/{_booking.OrderId}/payment-status");

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            if (res.Data.Status == TicketStatuses.Paid)
                MarkPaymentCompleted(res.Data.Status);
            else
                UiHelper.ShowInfo($"Đơn {_booking.OrderCode} hiện đang ở trạng thái: {res.Data.Status}", this);
        }, this);
    }
    // Ham xu ly khi thanh toan
    private async Task SimulatePaymentAsync()
    {
        if (_isPaid) return;

        await UiHelper.RunButtonActionAsync(_btnSimulatePaid, "Đang xử lý...", async () =>
        {
            var res = await ApiClient.PostAsync<PaymentStatusResponseData>(
                $"api/payments/simulate/{_booking.OrderId}");

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            if (res.Data.Status == TicketStatuses.Paid)
                MarkPaymentCompleted(res.Data.Status);
        }, this);
    }
    // Ham nay dung de cap nhat giao dien sang trang thai thanh cong, thong bao cho nguoi dung va dong cua so thanh toan
    private void MarkPaymentCompleted(string status)
    {
        if (_isPaid || IsDisposed) return;

        _isPaid = true;
        _statusBadge.SetSemanticStatus(status);
        CenterBadge();
        _btnSimulatePaid.Enabled = false;
        _btnCheckStatus.Enabled = false;
        _lblHint.Text = "Thanh toán thành công! Vé của bạn đã được xác nhận.";
        _lblHint.ForeColor = AppTheme.SuccessFg;

        UiHelper.ShowInfo($"Thanh toán thành công cho đơn {_booking.OrderCode}!", this);
        DialogResult = DialogResult.OK;
        Close();
    }
    // Ham can chinh chu 
    private void CenterBadge()
    {
        if (_statusBadge.Parent != null)
            _statusBadge.Location = new Point((_statusBadge.Parent.ClientSize.Width - _statusBadge.Width) / 2, 198);
    }

    public static Image GenerateQrBitmap(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(
            string.IsNullOrWhiteSpace(payload) ? "BusBooking-VietQR" : payload,
            QRCodeGenerator.ECCLevel.Q);
        using var pngQr = new PngByteQRCode(data);
        byte[] bytes = pngQr.GetGraphic(10);
        using var ms = new MemoryStream(bytes);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }
}
