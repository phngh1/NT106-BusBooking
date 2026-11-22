using BusBooking.Client.Controls;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Form Thông báo của khách hàng với thẻ trạng thái chưa đọc và đồng bộ SignalR realtime.
/// </summary>
public class frmNotifications : Form
{
    private readonly ModernButton _btnRefresh;
    private readonly DoubleBufferedFlowLayoutPanel _flow;

    public event Action<int>? UnreadCountChanged;

    public frmNotifications()
    {
        Text = "Thông báo";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var topBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            Width = 900,
            BackColor = AppTheme.CanvasBg
        };

        var lblTitle = new Label
        {
            Text = "Trung tâm thông báo",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CanvasBg,
            AutoSize = true,
            Location = new Point(0, 8)
        };

        _btnRefresh = new ModernButton
        {
            Text = "Làm mới",
            Icon = IconChar.SyncAlt,
            IconSize = 14,
            FillColor = AppTheme.CardSurface,
            HoverColor = AppTheme.PrimarySoft,
            ForeColor = AppTheme.Primary,
            BorderColor = AppTheme.CardBorder,
            BorderWidth = 1,
            Size = new Size(124, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(topBar.Width - 124, 6)
        };
        _btnRefresh.Click += async (_, _) => await LoadAsync();
        topBar.Controls.AddRange(new Control[] { lblTitle, _btnRefresh });

        _flow = new DoubleBufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(0, 8, 8, 12)
        };
        _flow.Resize += (_, _) =>
        {
            int w = Math.Max(460, _flow.ClientSize.Width - 28);
            foreach (Control c in _flow.Controls) c.Width = w;
        };

        Controls.Add(_flow);
        Controls.Add(topBar);
    }

    public async Task LoadAsync() => await Task.CompletedTask;
}
