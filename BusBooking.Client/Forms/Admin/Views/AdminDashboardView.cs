using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Màn hình Tổng quan (formTongQuan): 3 thẻ KPI hôm nay và bảng chuyến sắp khởi hành.
/// </summary>
public class formTongQuan : Form
{
    private readonly KpiCard _kpiTickets;
    private readonly KpiCard _kpiTrips;
    private readonly KpiCard _kpiRevenue;

    private readonly DataGridView _dgvUpcoming;

    public formTongQuan()
    {
        Text = "Tổng quan hệ thống";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        // 1. 3 thẻ thống kê KPI theo đặc tả (Số vé hôm nay, Số chuyến hôm nay, Doanh thu hôm nay)
        var kpiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 122,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.CanvasBg,
            Margin = new Padding(0, 0, 0, 14)
        };
        for (int i = 0; i < 3; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

        _kpiTickets = new KpiCard("SỐ VÉ BÁN HÔM NAY", "0", "Vé đã thanh toán & xác nhận", IconChar.TicketAlt, AppTheme.Primary)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 8)
        };
        _kpiTrips = new KpiCard("SỐ CHUYẾN HÔM NAY", "0", "Chuyến khai thác trong ngày", IconChar.Bus, AppTheme.PrimaryDark)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 6, 8)
        };
        _kpiRevenue = new KpiCard("DOANH THU HÔM NAY", "0 đ", "Tổng thu", IconChar.ChartBar, AppTheme.Accent)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 8)
        };

        kpiRow.Controls.Add(_kpiTickets, 0, 0);
        kpiRow.Controls.Add(_kpiTrips, 1, 0);
        kpiRow.Controls.Add(_kpiRevenue, 2, 0);

        // 2. Bảng chuyến sắp khởi hành
        var tripsCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(18)
        };

        var tripsHeader = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            Width = 600,
            BackColor = AppTheme.CardSurface
        };
        tripsHeader.Controls.Add(new Label
        {
            Text = "Danh sách chuyến xe sắp khởi hành",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(0, 0)
        });

        _dgvUpcoming = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvUpcoming);

        tripsCard.Controls.Add(_dgvUpcoming);
        tripsCard.Controls.Add(tripsHeader);

        Controls.Add(tripsCard);
        Controls.Add(kpiRow);
    }

    public async Task LoadAsync()
    {
        var res = await ApiClient.GetAsync<DashboardStatsDto>("api/admin/dashboard/stats");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        var stats = res.Data;
        _kpiRevenue.UpdateMetric(AppTheme.FormatVnd(stats.RevenueToday));
        _kpiTickets.UpdateMetric(stats.TicketsToday.ToString("N0"));
        _kpiTrips.UpdateMetric(stats.TripsToday.ToString("N0"));

        _dgvUpcoming.DataSource = stats.UpcomingTrips;
        if (_dgvUpcoming.Columns["TripId"] != null) _dgvUpcoming.Columns["TripId"].Visible = false;
        if (_dgvUpcoming.Columns["TripCode"] != null) _dgvUpcoming.Columns["TripCode"].HeaderText = "Mã chuyến";
        if (_dgvUpcoming.Columns["RouteName"] != null) _dgvUpcoming.Columns["RouteName"].HeaderText = "Tuyến xe";
        if (_dgvUpcoming.Columns["DepartureTime"] != null)
        {
            _dgvUpcoming.Columns["DepartureTime"].HeaderText = "Khởi hành";
            _dgvUpcoming.Columns["DepartureTime"].DefaultCellStyle.Format = "HH:mm dd/MM";
        }
        if (_dgvUpcoming.Columns["BookedSeats"] != null) _dgvUpcoming.Columns["BookedSeats"].HeaderText = "Đã đặt";
        if (_dgvUpcoming.Columns["TotalSeats"] != null) _dgvUpcoming.Columns["TotalSeats"].HeaderText = "Tổng ghế";
    }
}