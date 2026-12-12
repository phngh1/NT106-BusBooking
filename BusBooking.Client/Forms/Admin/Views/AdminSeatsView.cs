using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Admin.Dialogs;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Quản lý sơ đồ ghế theo chuyến (formGhe) - Nhấn ghế trống để mở formDatVeMoi.
/// </summary>
public class formGhe : Form
{
    private readonly ComboBox _cbTrip;
    private readonly ModernButton _btnRefresh;
    private readonly BusChassisControl _chassis;
    private bool _suppressTripSelect;
    private int _currentTripId;

    public formGhe()
    {
        Text = "Quản lý sơ đồ ghế";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var topCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            Height = 84,
            Width = 1020,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(18, 12, 18, 12)
        };

        bool canBookAtCounter = SessionManager.CurrentUser?.Role == UserRoles.Admin ||
                                SessionManager.CurrentUser?.Role == UserRoles.Support;

        string seatHint = canBookAtCounter
            ? "CHỌN CHUYẾN XE ĐỂ XEM SƠ ĐỒ GHẾ (NHẤN GHẾ TRỐNG ĐỂ ĐẶT VÉ TẠI QUẦY)"
            : "CHỌN CHUYẾN XE ĐỂ XEM SƠ ĐỒ GHẾ (CHẾ ĐỘ CHỈ XEM)";
        topCard.Controls.Add(UiHelper.CreateFieldLabel(seatHint, 18, 12));
        _cbTrip = UiHelper.CreateStyledComboBox(18, 36, 460);
        _cbTrip.SelectedIndexChanged += async (_, _) =>
        {
            if (!_suppressTripSelect && _cbTrip.SelectedItem is TripSelectOption opt)
            {
                await LoadTripSeatsAsync(opt.TripId);
            }
        };

        _btnRefresh = new ModernButton
        {
            Text = "Làm mới",
            Icon = IconChar.SyncAlt,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(124, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(topCard.Width - 144, 32)
        };

        _btnRefresh.Click += async (_, _) => await LoadAsync();

        topCard.Controls.AddRange(new Control[] { _cbTrip, _btnRefresh });

        var chassisCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(14)
        };

        _chassis = new BusChassisControl { Dock = DockStyle.Fill };
        _chassis.SeatSelected += async (_, seat) =>
        {
            if (!canBookAtCounter)
                return;

            if (_currentTripId <= 0 || seat.Status != SeatStatuses.Available)
                return;

            using var dlg = new formDatVeMoi(_currentTripId, seat.SeatId);
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                await LoadTripSeatsAsync(_currentTripId);
            }
        };

        chassisCard.Controls.Add(_chassis);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = AppTheme.CanvasBg };
        Controls.Add(chassisCard);
        Controls.Add(spacer);
        Controls.Add(topCard);

        Load += async (_, _) => await LoadAsync();
        SignalRService.Instance.SeatsChanged += OnSeatsChanged;
        SignalRService.Instance.ConnectionStateChanged += OnSignalRStateChanged;
        Disposed += (_, _) =>
        {
            SignalRService.Instance.SeatsChanged -= OnSeatsChanged;
            SignalRService.Instance.ConnectionStateChanged -= OnSignalRStateChanged;
            if (_currentTripId > 0)
                _ = SignalRService.Instance.LeaveTripAsync(_currentTripId);
        };
    }

    public async Task LoadAsync(int? focusTripId = null)
    {
        var res = await ApiClient.GetAsync<PagedResult<AdminTripDto>>("api/admin/trips");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        var items = res.Data.Items.Select(t => new TripSelectOption(t.TripId, $"{t.TripCode} - {t.RouteName} - ({t.DepartureTime:HH:mm dd/MM}) - [{t.Status}]")).ToList();

        _suppressTripSelect = true;
        _cbTrip.DataSource = items;
        _cbTrip.DisplayMember = nameof(TripSelectOption.Display);
        _cbTrip.ValueMember = nameof(TripSelectOption.TripId);

        var targetID = focusTripId ?? (_cbTrip.SelectedIndex > 0 ? _currentTripId : items.FirstOrDefault()?.TripId);
        if (items.Any(i => i.TripId == targetID))
        {
            _cbTrip.SelectedValue = targetID;
        }
        _suppressTripSelect = false;

        if (_cbTrip.SelectedItem is TripSelectOption option)
        {
            await LoadTripSeatsAsync(option.TripId);
        }
    }

    private async Task LoadTripSeatsAsync(int tripId)
    {
        if (_currentTripId > 0 && _currentTripId != tripId)
            await SignalRService.Instance.LeaveTripAsync(_currentTripId);

        _currentTripId = tripId;
        await SignalRService.Instance.JoinTripAsync(tripId);

        var res = await ApiClient.GetAsync<AdminTripSeatsResponseData>($"api/admin/trips/{tripId}/seats");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _chassis.BindSeats(res.Data.Seats);
    }

    private void OnSeatsChanged(int tripId)
    {
        if (tripId == _currentTripId)
            SignalRService.SafeInvoke(this, () => _ = LoadTripSeatsAsync(tripId));
    }

    private void OnSignalRStateChanged(bool connected)
    {
        if (connected && _currentTripId > 0)
            _ = SignalRService.Instance.JoinTripAsync(_currentTripId);
    }

    private sealed record TripSelectOption(int TripId, string Display);
}