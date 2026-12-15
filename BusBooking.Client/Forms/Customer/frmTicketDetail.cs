using System.Drawing.Printing;
using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;

namespace BusBooking.Client.Forms.Customer;

public class frmTicketDetail : Form
{
    private readonly ModernButton? _btnSimulatePaid = null;

    public bool PaymentUpdated { get; private set; }

    public frmTicketDetail(AdminTicketDetailDto detail) : this(new TicketDetailDto
    {
        TicketId = detail.TicketId,
        OrderId = detail.OrderId,
        TicketCode = detail.TicketCode,
        Status = detail.Status,
        Trip = detail.Trip,
        SeatCode = detail.SeatCode,
        Passenger = detail.Passenger,
        PickupPoint = detail.PickupPoint,
        DropoffPoint = detail.DropoffPoint,
        ShuttleAddress = detail.ShuttleAddress,
        ShuttleDistanceKm = detail.ShuttleDistanceKm,
        TotalAmount = detail.TotalAmount,
        PaymentMethod = string.IsNullOrWhiteSpace(detail.PaymentMethod) ? $"Kênh: {detail.Channel}" : detail.PaymentMethod
    })
    {
    }

    public frmTicketDetail(TicketDetailDto detail)
    {
        Text = $"Chi tiết vé điện tử - {detail.TicketCode}";
#if DEBUG
        Size = new Size(560, 610);
#else
        Size = new Size(560, 585);
#endif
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
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            LeftAccentColor = AppTheme.Primary,
            Padding = new Padding(24)
        };

        var lblCode = new Label
        {
            Text = $"VÉ XE: {detail.TicketCode}",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(26, 20)
        };

        var badge = new BadgeLabel
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(340, 22)
        };
        badge.SetSemanticStatus(detail.Status);

        var picQr = new PictureBox
        {
            Location = new Point(346, 70),
            Size = new Size(124, 124),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.White,
            Image = frmPaymentQR.GenerateQrBitmap($"TICKET:{detail.TicketCode}|SEAT:{detail.SeatCode}|TRIP:{detail.Trip.TripCode}")
        };

        var btnPrint = new ModernButton
        {
            Text = "In vé",
            Icon = FontAwesome.Sharp.IconChar.Print,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Location = new Point(346, 206),
            Size = new Size(124, 34)
        };
        btnPrint.Click += (_, _) => PrintTicket(detail, picQr.Image);

        int y = 68;
        void AddInfo(string label, string value, Color? valueColor = null)
        {
            var l1 = new Label
            {
                Text = label,
                Font = AppTheme.CaptionFont,
                ForeColor = AppTheme.TextMuted,
                BackColor = AppTheme.CardSurface,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(26, y)
            };
            var l2 = new Label
            {
                Text = value,
                Font = AppTheme.BodyBoldFont,
                ForeColor = valueColor ?? AppTheme.TextPrimary,
                BackColor = AppTheme.CardSurface,
                UseMnemonic = false,
                Location = new Point(26, y + 18),
                Size = new Size(305, 22)
            };
            card.Controls.Add(l1);
            card.Controls.Add(l2);
            y += 46;
        }

        AddInfo("Tuyến xe & Mã chuyến", $"{detail.Trip.RouteName} ({detail.Trip.TripCode})");
        AddInfo("Giờ khởi hành", detail.Trip.DepartureTime.ToString("HH:mm - dd/MM/yyyy"));
        AddInfo("Biển số xe & Vị trí ghế", $"{detail.Trip.VehiclePlate}  •  Ghế {detail.SeatCode}", AppTheme.Primary);
        AddInfo("Hành khách", $"{detail.Passenger.Name} ({detail.Passenger.Phone})");
        string pickupText = !string.IsNullOrWhiteSpace(detail.ShuttleAddress)
            ? $"{detail.PickupPoint} (Trung chuyển: {detail.ShuttleAddress}" +
              (detail.ShuttleDistanceKm.HasValue ? $" - {detail.ShuttleDistanceKm.Value:0.##} km)" : ")")
            : detail.PickupPoint;
        AddInfo("Điểm đón", pickupText);
        AddInfo("Điểm trả", detail.DropoffPoint);
        AddInfo("Tổng tiền", $"{AppTheme.FormatVnd(detail.TotalAmount)}", AppTheme.Accent);

        bool isCounterStaff = SessionManager.IsInRole(UserRoles.Staff, UserRoles.Admin);
        bool canUseVietQr = SessionManager.IsInRole(UserRoles.Customer, UserRoles.Staff, UserRoles.Admin);
#if DEBUG
        bool canConfirmPayment = canUseVietQr;
#else
        bool canConfirmPayment = false;
#endif
        bool canPayPending = detail.OrderId.HasValue && detail.Status == TicketStatuses.PendingPayment;

        ModernButton? btnCashConfirm = null;
        if (isCounterStaff)
        {
            btnCashConfirm = new ModernButton
            {
                Text = "Thu tiền mặt",
                Icon = FontAwesome.Sharp.IconChar.MoneyBillWave,
                FillColor = AppTheme.Accent,
                HoverColor = AppTheme.AccentHover,
                ForeColor = Color.White,
                Location = new Point(26, 418),
                Size = new Size(146, 38),
                Enabled = canPayPending
            };
            card.Controls.Add(btnCashConfirm);
        }

        ModernButton? btnVietQr = null;
        if (canUseVietQr)
        {
            btnVietQr = new ModernButton
            {
                Text = "Thanh toán VietQR",
                Icon = FontAwesome.Sharp.IconChar.Qrcode,
                FillColor = AppTheme.VietQrBrand,
                HoverColor = Color.FromArgb(17, 94, 89),
                ForeColor = Color.White,
                Location = new Point(isCounterStaff ? 180 : 26, 418),
                Size = new Size(isCounterStaff ? 186 : 230, 38),
                Enabled = canPayPending
            };
            card.Controls.Add(btnVietQr);
        }

        _btnSimulatePaid = new ModernButton
        {
            Text = "Xác nhận thanh toán",
            Icon = FontAwesome.Sharp.IconChar.CheckCircle,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Location = new Point(26, 466),
            Size = new Size(230, 34),
            Visible = canConfirmPayment,
            Enabled = canPayPending && canConfirmPayment
        };
        _btnSimulatePaid.Click += async (_, _) => await SimulatePaymentAsync(detail, badge, btnCashConfirm, btnVietQr);
        if (btnCashConfirm != null)
            btnCashConfirm.Click += async (_, _) => await ConfirmCashAsync(detail, badge, btnCashConfirm, btnVietQr);
        if (btnVietQr != null)
            btnVietQr.Click += async (_, _) => await OpenVietQrAsync(detail, badge, btnVietQr, btnCashConfirm);
        card.Controls.Add(_btnSimulatePaid);

        void OnPaymentConfirmed(PaymentConfirmedEventDto evt)
        {
            if (detail.OrderId.HasValue && evt.OrderId == detail.OrderId.Value && evt.Status == TicketStatuses.Paid)
            {
                SignalRService.SafeInvoke(this, () =>
                {
                    detail.Status = evt.Status;
                    PaymentUpdated = true;
                    badge.SetSemanticStatus(detail.Status);
                    _btnSimulatePaid?.SetLoading(false);
                    if (_btnSimulatePaid != null) _btnSimulatePaid.Enabled = false;
                    if (btnCashConfirm != null) btnCashConfirm.Enabled = false;
                    if (btnVietQr != null) btnVietQr.Enabled = false;
                });
            }
        }
        SignalRService.Instance.PaymentConfirmed += OnPaymentConfirmed;
        FormClosed += (_, _) => SignalRService.Instance.PaymentConfirmed -= OnPaymentConfirmed;
        
        var btnClose = new ModernButton
        {
            Text = "Đóng",
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(isCounterStaff ? 374 : 350, 418),
            Size = new Size(isCounterStaff ? 96 : 120, 38)
        };
        btnClose.Click += (_, _) => Close();

        card.Controls.AddRange(new Control[] { lblCode, badge, picQr, btnPrint, btnClose });
        Controls.Add(card);
    }

    private void PrintTicket(TicketDetailDto detail, Image? qrImage)
    {
        try
        {
            using var printDoc = new PrintDocument();
            printDoc.DocumentName = $"VeXe_{detail.TicketCode}";
            printDoc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                var g = e.Graphics;
                int left = e.MarginBounds.Left;
                int top = e.MarginBounds.Top;
                int width = Math.Min(e.MarginBounds.Width, 620);

                using var titleFont = new Font("Segoe UI", 16, FontStyle.Bold);
                using var subFont = new Font("Segoe UI", 11, FontStyle.Bold);
                using var labelFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
                using var valueFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                using var primaryBrush = new SolidBrush(Color.FromArgb(55, 48, 163));
                using var textBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
                using var mutedBrush = new SolidBrush(Color.FromArgb(100, 116, 139));
                using var borderPen = new Pen(Color.FromArgb(203, 213, 225), 1.5f);

                g.DrawRectangle(borderPen, left, top, width, 460);

                int y = top + 20;
                g.DrawString("NHÀ XE BUSBOOKING - VÉ XE ĐIỆN TỬ", titleFont, primaryBrush, left + 20, y);
                y += 34;
                g.DrawString($"Mã vé: {detail.TicketCode}   |   Trạng thái: {detail.Status}", subFont, textBrush, left + 20, y);
                y += 28;
                g.DrawLine(borderPen, left + 20, y, left + width - 20, y);
                y += 16;

                if (qrImage != null)
                {
                    g.DrawImage(qrImage, left + width - 160, y, 136, 136);
                }

                void DrawRow(string label, string value, int maxTextWidth)
                {
                    g.DrawString(label, labelFont, mutedBrush, left + 20, y);
                    g.DrawString(value, valueFont, textBrush, new RectangleF(left + 20, y + 17, maxTextWidth, 24));
                    y += 42;
                }

                int narrowWidth = width - 195;
                DrawRow("Tuyến xe & Mã chuyến:", $"{detail.Trip.RouteName} ({detail.Trip.TripCode})", narrowWidth);
                DrawRow("Giờ khởi hành:", detail.Trip.DepartureTime.ToString("HH:mm - dd/MM/yyyy"), narrowWidth);
                DrawRow("Biển số xe & Ghế:", $"{detail.Trip.VehiclePlate}  •  Ghế {detail.SeatCode}", narrowWidth);
                DrawRow("Hành khách:", $"{detail.Passenger.Name} ({detail.Passenger.Phone})", width - 40);
                DrawRow("Điểm đón:", detail.PickupPoint, width - 40);
                DrawRow("Điểm trả:", detail.DropoffPoint, width - 40);
                DrawRow("Thanh toán & Tổng tiền:", $"{detail.PaymentMethod}  •  {AppTheme.FormatVnd(detail.TotalAmount)}", width - 40);
            };

            using var preview = new PrintPreviewDialog
            {
                Document = printDoc,
                Width = 820,
                Height = 640,
                StartPosition = FormStartPosition.CenterParent
            };
            preview.ShowDialog(this);
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"Không thể mở bản in vé: {ex.Message}", this);
        }
    }

    private async Task OpenVietQrAsync(
        TicketDetailDto detail,
        BadgeLabel badge,
        ModernButton btnVietQr,
        ModernButton? btnCashConfirm)
    {
        if (!detail.OrderId.HasValue) return;

        await UiHelper.RunButtonActionAsync(btnVietQr, "Đang mở QR...", async () =>
        {
            var res = await ApiClient.GetAsync<BookingResponseData>(
                $"api/bookings/orders/{detail.OrderId.Value}/payment-info");

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            var tripSummary = new TripSearchItemDto
            {
                TripId = detail.Trip.TripId,
                TripCode = detail.Trip.TripCode,
                RouteName = detail.Trip.RouteName,
                DepartureTime = detail.Trip.DepartureTime
            };
            string seatCodes = res.Data.Tickets.Count > 0
                ? string.Join(", ", res.Data.Tickets.Select(t => t.SeatCode))
                : detail.SeatCode;

            using var qrForm = new frmPaymentQR(res.Data, tripSummary, seatCodes, detail.Passenger.Name);
            qrForm.ShowDialog(this);

            if (qrForm.PaymentCompleted)
            {
                detail.Status = TicketStatuses.Paid;
                PaymentUpdated = true;
                badge.SetSemanticStatus(detail.Status);
                btnVietQr.Enabled = false;
                if (btnCashConfirm != null) btnCashConfirm.Enabled = false;
                if (_btnSimulatePaid != null) _btnSimulatePaid.Enabled = false;
            }
        }, this);
    }

    private async Task ConfirmCashAsync(TicketDetailDto detail, BadgeLabel badge, ModernButton btnCash, ModernButton? btnVietQr)
    {
        if (!detail.OrderId.HasValue) return;

        await UiHelper.RunButtonActionAsync(btnCash, "Đang thu...", async () =>
        {
            var response = await ApiClient.PostAsync<PaymentStatusResponseData>(
                $"api/payments/cash/confirm/{detail.OrderId.Value}", new { });

            if (!response.Success || response.Data == null)
            {
                UiHelper.ShowError(response.Message, this);
                return;
            }

            detail.Status = response.Data.Status;
            PaymentUpdated = true;
            badge.SetSemanticStatus(detail.Status);
            btnCash.Enabled = false;
            if (btnVietQr != null) btnVietQr.Enabled = false;
            if (_btnSimulatePaid != null) _btnSimulatePaid.Enabled = false;
            UiHelper.ShowInfo("Đã xác nhận thu tiền mặt thành công.", this);
        }, this);
    }

    private async Task SimulatePaymentAsync(TicketDetailDto detail, BadgeLabel badge, ModernButton? btnCashConfirm, ModernButton? btnVietQr)
    {
        if (!detail.OrderId.HasValue) return;

        await UiHelper.RunButtonActionAsync(_btnSimulatePaid, "Đang xử lý...", async () =>
        {
            var response = await ApiClient.PostAsync<PaymentStatusResponseData>(
                $"api/payments/simulate/{detail.OrderId.Value}", new { });

            if (!response.Success || response.Data == null)
            {
                UiHelper.ShowError(response.Message, this);
                return;
            }

            detail.Status = response.Data.Status;
            PaymentUpdated = true;
            badge.SetSemanticStatus(detail.Status);
            if (_btnSimulatePaid != null) _btnSimulatePaid.Enabled = false;
            if (btnCashConfirm != null) btnCashConfirm.Enabled = false;
            if (btnVietQr != null) btnVietQr.Enabled = false;
            UiHelper.ShowInfo("Thanh toán thành công.", this);
        }, this);
    }

}
