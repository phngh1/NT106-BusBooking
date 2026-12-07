using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Báo cáo doanh thu (formDoanhThu) - Chỉ dành cho Admin.
/// </summary>
public class formDoanhThu : Form
{
    private readonly DateTimePicker _dtpFrom;
    private readonly DateTimePicker _dtpTo;
    private readonly ModernButton _btnFilter;

    private readonly KpiCard _kpiTotal;
    private readonly KpiCard _kpiTicketsSold;

    private readonly DataGridView _dgvDetails;

    public formDoanhThu()
    {
        Text = "Báo cáo doanh thu";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var filterCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            Height = 70,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(18, 14, 18, 14)
        };

        var lblFrom = UiHelper.CreateFieldLabel("TỪ NGÀY", 18, 25);
        _dtpFrom = new DateTimePicker
        {
            Location = new Point(112, 20),
            Size = new Size(155, 32),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Font = AppTheme.BodyFont,
            Value = DateTime.Today.AddDays(-14)
        };

        var lblTo = UiHelper.CreateFieldLabel("ĐẾN NGÀY", 290, 25);
        _dtpTo = new DateTimePicker
        {
            Location = new Point(392, 20),
            Size = new Size(155, 32),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Font = AppTheme.BodyFont,
            Value = DateTime.Today
        };

        _btnFilter = new ModernButton
        {
            Text = "Xem thống kê",
            Icon = IconChar.ChartBar,
            IconSize = 14,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(180, 38)
        };
        _btnFilter.Click += async (_, _) => await UiHelper.RunButtonActionAsync(_btnFilter, "Đang tải...", LoadAsync, FindForm());

        filterCard.Resize += (_, _) =>
        {
            _btnFilter.Location = new Point(
                Math.Max(_dtpTo.Right + 16, filterCard.ClientSize.Width - _btnFilter.Width - 18),
                (filterCard.ClientSize.Height - _btnFilter.Height) / 2);
        };
        filterCard.Controls.AddRange(new Control[] { lblFrom, _dtpFrom, lblTo, _dtpTo, _btnFilter });

        var kpiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 124,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(0, 10, 0, 10)
        };
        kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        _kpiTotal = new KpiCard("TỔNG DOANH THU", "0 đ", "Vé đã thanh toán", IconChar.ChartPie, AppTheme.PrimaryDark)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0)
        };
        _kpiTicketsSold = new KpiCard("SỐ LƯỢNG VÉ ĐÃ BÁN", "0", "Tổng số vé đã bán", IconChar.TicketAlt, AppTheme.Primary)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0)
        };
        kpiRow.Controls.Add(_kpiTotal, 0, 0);
        kpiRow.Controls.Add(_kpiTicketsSold, 1, 0);

        var tableCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };
        _dgvDetails = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvDetails);
        tableCard.Controls.Add(_dgvDetails);

        Controls.Add(tableCard);
        Controls.Add(kpiRow);
        Controls.Add(filterCard);
    }

    public async Task LoadAsync()
    {
        if (_dtpFrom.Value.Date > _dtpTo.Value.Date)
        {
            UiHelper.ShowError("Chọn ngày không hợp lệ.", FindForm());
            return;
        }

        var res = await ApiClient.GetAsync<RevenueReportDto>($"api/admin/revenue?fromDate={_dtpFrom.Value:yyyy-MM-dd}&toDate={_dtpTo.Value:yyyy-MM-dd}");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        var r = res.Data;
        _kpiTotal.UpdateMetric(AppTheme.FormatVnd(r.TotalRevenue));
        _kpiTicketsSold.UpdateMetric($"{r.TicketsSold:N0}");

        _dgvDetails.DataSource = r.Details;
        if (_dgvDetails.Columns["Date"] != null) _dgvDetails.Columns["Date"].HeaderText = "Ngày";
        if (_dgvDetails.Columns["TicketsSold"] != null)
        {
            _dgvDetails.Columns["TicketsSold"].HeaderText = "Số lượng vé đã bán";
            _dgvDetails.Columns["TicketsSold"].DefaultCellStyle.Format = "N0";
        }
        if (_dgvDetails.Columns["Total"] != null)
        {
            _dgvDetails.Columns["Total"].HeaderText = "Tổng cộng (VNĐ)";
            _dgvDetails.Columns["Total"].DefaultCellStyle.Format = "N0";
        }
    }
}