using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Dialogs;

/// <summary>
/// Đặt vé mới tại quầy (formDatVeMoi) với sơ đồ chọn ghế trực quan + thông tin hành khách (Kênh Trực tiếp).
/// </summary>
public class formDatVeMoi : Form
{
    private readonly int? _presetTripId;
    private readonly int? _presetSeatId;

    private readonly BusChassisControl _chassis;
    private readonly ComboBox _cbTrip;
    private readonly ComboBox _cbSeat;
    private readonly ComboBox _cbPickup;
    private readonly ComboBox _cbDropoff;
    private readonly ModernTextBox _txtName;
    private readonly ModernTextBox _txtPhone;
    private readonly ModernTextBox _txtEmail;
    private readonly ModernButton _btnCreate;
    private bool _suppressTripEvent;
    private bool _suppressSeatEvent;

    public formDatVeMoi(int? presetTripId = null, int? presetSeatId = null)
    {
        _presetTripId = presetTripId;
        _presetSeatId = presetSeatId;

        Text = "Đặt vé mới tại quầy (Trực tiếp)";
        Size = new Size(1060, 720);
        MinimumSize = new Size(980, 660);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(18);
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 14);

        var rightCard = new RoundedCardPanel
        {
            Dock = DockStyle.Right,
            Width = 380,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder
        };

        rightCard.Controls.Add(new Label
        {
            Text = "Thông tin xuất vé tại quầy",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(20, 16)
        });

        int y = 56;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("CHỌN CHUYẾN SẮP KHỞI HÀNH", 20, y));
        _cbTrip = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        _cbTrip.SelectedIndexChanged += async (_, _) =>
        {
            if (!_suppressTripEvent && _cbTrip.SelectedItem is TripSelectItem item)
                await LoadTripSeatsAsync(item.TripId);
        };
        rightCard.Controls.Add(_cbTrip);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("GHẾ ĐANG CHỌN (HOẶC NHẤN TRÊN SƠ ĐỒ)", 20, y));
        _cbSeat = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        _cbSeat.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressSeatEvent && _cbSeat.SelectedItem is SeatSelectItem item)
            {
                _suppressSeatEvent = true;
                _chassis.SetSelectedSeat(item.SeatId);
                _suppressSeatEvent = false;
            }
        };
        rightCard.Controls.Add(_cbSeat);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM ĐÓN", 20, y));
        _cbPickup = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        rightCard.Controls.Add(_cbPickup);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM TRẢ", 20, y));
        _cbDropoff = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        rightCard.Controls.Add(_cbDropoff);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("HỌ TÊN HÀNH KHÁCH", 20, y));
        _txtName = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.User };
        rightCard.Controls.Add(_txtName);

        y += 66;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("SỐ ĐIỆN THOẠI", 20, y));
        _txtPhone = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.Headset };
        rightCard.Controls.Add(_txtPhone);

        y += 66;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("EMAIL (TÙY CHỌN)", 20, y));
        _txtEmail = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.IdCard };
        rightCard.Controls.Add(_txtEmail);

        _btnCreate = new ModernButton
        {
            Text = "Xuất vé tại quầy (Tiền mặt)",
            Icon = IconChar.TicketAlt,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(20, y + 76),
            Size = new Size(336, 44)
        };
        _btnCreate.Click += async (_, _) => await CreateTicketAsync();
        rightCard.Controls.Add(_btnCreate);

        var leftCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(12)
        };
        _chassis = new BusChassisControl { Dock = DockStyle.Fill };
        _chassis.SeatSelected += (_, seat) =>
        {
            if (_suppressSeatEvent) return;
            _suppressSeatEvent = true;
            _cbSeat.SelectedValue = seat.SeatId;
            _suppressSeatEvent = false;
        };
        leftCard.Controls.Add(_chassis);

        var spacer = new Panel { Dock = DockStyle.Right, Width = 14, BackColor = AppTheme.CanvasBg };
        Controls.Add(leftCard);
        Controls.Add(spacer);
        Controls.Add(rightCard);

        Load += async (_, _) => await LoadTripsAsync();
    }

    private async Task LoadTripsAsync() => await Task.CompletedTask;

    private async Task LoadTripSeatsAsync(int tripId) => await Task.CompletedTask;

    private async Task CreateTicketAsync() => await Task.CompletedTask;

    private sealed record TripSelectItem(int TripId, string Display);
    private sealed record SeatSelectItem(int SeatId, string Display);
}

public class frmCounterBooking : formDatVeMoi
{
    public frmCounterBooking(int? presetTripId = null, int? presetSeatId = null) : base(presetTripId, presetSeatId) { }
}
