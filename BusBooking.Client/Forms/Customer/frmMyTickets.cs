using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Form Vé của tôi - Xem danh sách vé đã đặt và mở chi tiết vé.
/// </summary>
public class frmMyTickets : Form
{
    private readonly ComboBox _cbStatus;
    private readonly ModernButton _btnRefresh;
    private readonly ModernButton _btnDetail;
    private readonly DataGridView _dgvTickets;

    public frmMyTickets()
    {
        Text = "Vé của tôi";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(20)
        };

        var header = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Width = 900,
            BackColor = AppTheme.CardSurface
        };

        var lblTitle = new Label
        {
            Text = "Danh sách vé đã đặt",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(0, 10)
        };

        _cbStatus = UiHelper.CreateStyledComboBox(240, 10, 190);
        _cbStatus.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            TicketStatuses.PendingPayment,
            TicketStatuses.Paid,
            TicketStatuses.Confirmed,
            TicketStatuses.Cancelled
        });

        _btnRefresh = new ModernButton
        {
            Text = "Làm mới",
            Icon = IconChar.SyncAlt,
            IconSize = 14,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(118, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(header.Width - 284, 8)
        };

        _btnDetail = new ModernButton
        {
            Text = "Xem chi tiết vé",
            Icon = IconChar.TicketAlt,
            IconSize = 14,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(156, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(header.Width - 156, 8)
        };

        header.Controls.AddRange(new Control[] { lblTitle, _cbStatus, _btnRefresh, _btnDetail });

        _dgvTickets = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvTickets, "Status");
        _dgvTickets.DoubleClick += async (_, _) => await OpenSelectedDetailAsync();

        card.Controls.Add(_dgvTickets);
        card.Controls.Add(header);
        Controls.Add(card);
    }

    public async Task LoadAsync() => await Task.CompletedTask;

    private async Task OpenSelectedDetailAsync() => await Task.CompletedTask;
}
