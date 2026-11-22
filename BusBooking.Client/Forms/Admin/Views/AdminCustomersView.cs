using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Tra cứu khách hàng và lịch sử vé của khách (formTraCuuKhachHang).
/// </summary>
public class formTraCuuKhachHang : Form
{
    private readonly ModernTextBox _txtName;
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtPhone;
    private readonly ModernButton _btnSearch;
    private readonly DataGridView _dgvCustomers;
    private readonly DataGridView _dgvCustomerTickets;
    private readonly Label _lblDetailHeader;
    private readonly ModernButton _btnPrev;
    private readonly ModernButton _btnNext;
    private readonly Label _lblPage;

    private int _page = 1;
    private int _totalPages = 1;

    public formTraCuuKhachHang()
    {
        Text = "Tra cứu khách hàng";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.CanvasBg
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

        var leftCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        var searchBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Width = 540,
            BackColor = AppTheme.CardSurface
        };

        _txtName = new ModernTextBox { Location = new Point(0, 8), Size = new Size(130, 38), Icon = IconChar.User, PlaceholderText = "Họ tên" };
        _txtEmail = new ModernTextBox { Location = new Point(138, 8), Size = new Size(140, 38), Icon = IconChar.IdCard, PlaceholderText = "Email" };
        _txtPhone = new ModernTextBox { Location = new Point(286, 8), Size = new Size(116, 38), Icon = IconChar.Headset, PlaceholderText = "SĐT" };
        _btnSearch = new ModernButton
        {
            Text = "Tìm",
            Icon = IconChar.Search,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(410, 8),
            Size = new Size(76, 38)
        };

        var pager = new DoubleBufferedPanel { Dock = DockStyle.Bottom, Height = 44, BackColor = AppTheme.CardSurface };
        _btnPrev = new ModernButton
        {
            Text = "Trước",
            Icon = IconChar.ChevronLeft,
            IconSize = 12,
            FillColor = AppTheme.SubtleBg,
            HoverColor = AppTheme.CardBorder,
            ForeColor = AppTheme.TextSecondary,
            Size = new Size(88, 32),
            Location = new Point(0, 8)
        };
        _btnNext = new ModernButton
        {
            Text = "Sau",
            FillColor = AppTheme.SubtleBg,
            HoverColor = AppTheme.CardBorder,
            ForeColor = AppTheme.TextSecondary,
            Size = new Size(76, 32),
            Location = new Point(96, 8)
        };
        _lblPage = new Label
        {
            Text = "Trang 1/1",
            Font = AppTheme.CaptionBoldFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(186, 15)
        };

        _dgvCustomers = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvCustomers);
        _dgvCustomers.SelectionChanged += async (_, _) =>
        {
            if (_dgvCustomers.CurrentRow?.DataBoundItem is AdminCustomerDto c)
                await LoadCustomerDetailAsync(c.CustomerId);
        };

        leftCard.Controls.Add(_dgvCustomers);
        leftCard.Controls.Add(pager);
        leftCard.Controls.Add(searchBar);

        var rightCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        _lblDetailHeader = new Label
        {
            Text = "Chọn khách hàng để xem lịch sử vé",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            Dock = DockStyle.Top,
            Height = 46
        };

        _dgvCustomerTickets = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvCustomerTickets, "Status");

        rightCard.Controls.Add(_dgvCustomerTickets);
        rightCard.Controls.Add(_lblDetailHeader);

        split.Controls.Add(leftCard, 0, 0);
        split.Controls.Add(rightCard, 1, 0);
        Controls.Add(split);
    }

    public async Task LoadAsync() => await Task.CompletedTask;

    private async Task LoadCustomerDetailAsync(int customerId) => await Task.CompletedTask;
}

public class AdminCustomersView : formTraCuuKhachHang
{
}
