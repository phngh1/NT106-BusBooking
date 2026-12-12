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
        TicketCode = detail.TicketCode,
        Status = detail.Status,
        Trip = detail.Trip,
        SeatCode = detail.SeatCode,
        Passenger = detail.Passenger,
        PickupPoint = detail.PickupPoint,
        DropoffPoint = detail.DropoffPoint,
        TotalAmount = detail.TotalAmount,
        PaymentMethod = $"Kênh: {detail.Channel}"
    })
    {
    }

    public frmTicketDetail(TicketDetailDto detail)
    {
        Text = $"Chi tiết vé điện tử - {detail.TicketCode}";
        Size = new Size(560, 585);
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
        AddInfo("Điểm đón", detail.PickupPoint);
        AddInfo("Điểm trả", detail.DropoffPoint);
        AddInfo("Tổng tiền", $"{AppTheme.FormatVnd(detail.TotalAmount)}", AppTheme.Accent);

        _btnSimulatePaid = new ModernButton
        {
            Text = "Xác nhận thanh toán",
            Icon = FontAwesome.Sharp.IconChar.CheckCircle,
            FillColor = AppTheme.MomoBrand,
            HoverColor = Color.FromArgb(131, 24, 67),
            ForeColor = Color.White,
            Location = new Point(90, 424),
            Size = new Size(250, 38),
            Enabled = detail.OrderId.HasValue && detail.Status == TicketStatuses.PendingPayment
        };
        _btnSimulatePaid.Click += async (_, _) => await SimulatePaymentAsync(detail, badge);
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
            Location = new Point(350, 424),
            Size = new Size(120, 38)
        };
        btnClose.Click += (_, _) => Close();

        card.Controls.AddRange(new Control[] { lblCode, badge, picQr, _btnSimulatePaid, btnClose });
        Controls.Add(card);
    }

    private async Task SimulatePaymentAsync(TicketDetailDto detail, BadgeLabel badge)
    {
        if (!detail.OrderId.HasValue) return;

        await UiHelper.RunButtonActionAsync(_btnSimulatePaid, "Đang xử lý...", async () =>
        {
            var response = await ApiClient.PostAsync<PaymentStatusResponseData>(
                $"api/payments/momo/simulate/{detail.OrderId.Value}", new { });

            if (!response.Success || response.Data == null)
            {
                UiHelper.ShowError(response.Message, this);
                return;
            }

            detail.Status = response.Data.Status;
            PaymentUpdated = true;
            badge.SetSemanticStatus(detail.Status);
            _btnSimulatePaid.Enabled = false;
            UiHelper.ShowInfo("Thanh toán thành công.", this);
        }, this);
    }

}
