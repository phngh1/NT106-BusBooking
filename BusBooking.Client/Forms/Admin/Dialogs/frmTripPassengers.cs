using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Dialogs;

/// <summary>
/// Danh sách hành khách trên chuyến xe cho Tài xế / Phụ xe / Điều hành.
/// </summary>
public class frmTripPassengers : Form
{
    private readonly AdminTripDto _trip;
    private readonly DataGridView _dgv;
    private readonly Label _lblSummary;
    private List<TripPassengerDto> _allPassengers = new();

    public frmTripPassengers(AdminTripDto trip)
    {
        _trip = trip;

        Text = $"Danh sách hành khách - {trip.TripCode}";
        Size = new Size(980, 580);
        MinimumSize = new Size(840, 480);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(14),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(18)
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = AppTheme.CardSurface };
        header.Controls.Add(new Label
        {
            Text = $"Hành khách chuyến {trip.TripCode} • {trip.RouteName} ({trip.DepartureTime:HH:mm dd/MM/yyyy})",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.PrimaryDark,
            Location = new Point(0, 2),
            AutoSize = true
        });

        _lblSummary = new Label
        {
            Text = "Đang tải danh sách...",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            Location = new Point(0, 34),
            AutoSize = true
        };

        header.Controls.Add(_lblSummary);

        _dgv = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgv, "Status");

        card.Controls.Add(_dgv);
        card.Controls.Add(header);
        Controls.Add(card);

        Load += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var res = await ApiClient.GetAsync<List<TripPassengerDto>>($"api/admin/trips/{_trip.TripId}/passengers");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, this);
            return;
        }

        _allPassengers = res.Data;
        BindGrid();
    }

    private void BindGrid()
    {
        _lblSummary.Text = $"Tổng: {_allPassengers.Count} hành khách";

        _dgv.DataSource = _allPassengers.Select(p => new
        {
            p.SeatCode,
            p.TicketCode,
            p.PassengerName,
            p.PassengerPhone,
            p.PickupPoint,
            p.DropoffPoint,
            p.Status
        }).ToList();

        if (_dgv.Columns["SeatCode"] != null) { _dgv.Columns["SeatCode"].HeaderText = "Ghế"; _dgv.Columns["SeatCode"].FillWeight = 55; }
        if (_dgv.Columns["TicketCode"] != null) { _dgv.Columns["TicketCode"].HeaderText = "Mã vé"; _dgv.Columns["TicketCode"].FillWeight = 95; }
        if (_dgv.Columns["PassengerName"] != null) { _dgv.Columns["PassengerName"].HeaderText = "Hành khách"; _dgv.Columns["PassengerName"].FillWeight = 135; }
        if (_dgv.Columns["PassengerPhone"] != null) { _dgv.Columns["PassengerPhone"].HeaderText = "SĐT"; _dgv.Columns["PassengerPhone"].FillWeight = 95; }
        if (_dgv.Columns["PickupPoint"] != null) { _dgv.Columns["PickupPoint"].HeaderText = "Điểm đón"; _dgv.Columns["PickupPoint"].FillWeight = 140; }
        if (_dgv.Columns["DropoffPoint"] != null) { _dgv.Columns["DropoffPoint"].HeaderText = "Điểm trả"; _dgv.Columns["DropoffPoint"].FillWeight = 140; }
        if (_dgv.Columns["Status"] != null) { _dgv.Columns["Status"].HeaderText = "Trạng thái"; _dgv.Columns["Status"].FillWeight = 95; }
    }
}
