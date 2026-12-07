using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Form Thông báo của khách hàng với thẻ trạng thái chưa đọc và đồng bộ SignalR realtime.
/// </summary>
public class frmNotifications : Form
{
    private readonly ModernButton _btnRefresh;
    private readonly DoubleBufferedFlowLayoutPanel _flow;
    private readonly List<NotificationDto> _notifications = new();
    private bool _isLoading;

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

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        _btnRefresh.SetLoading(true, "Đang tải...");

        try
        {
            var response = await ApiClient.GetAsync<PagedResult<NotificationDto>>(
                "api/notifications?page=1&pageSize=100");

            if (!response.Success || response.Data == null)
            {
                UiHelper.ShowError(response.Message, this);
                return;
            }

            _flow.SuspendLayout();
            _flow.Controls.Clear();
            _notifications.Clear();
            _notifications.AddRange(response.Data.Items);

            int unreadCount = _notifications.Count(notification => !notification.IsRead);
            UnreadCountChanged?.Invoke(unreadCount);

            if (_notifications.Count == 0)
            {
                _flow.Controls.Add(new Label
                {
                    Text = "Bạn chưa có thông báo nào.",
                    AutoSize = true,
                    Font = AppTheme.BodyFont,
                    ForeColor = AppTheme.TextMuted,
                    Padding = new Padding(12)
                });
            }
            else
            {
                foreach (var notification in _notifications)
                    _flow.Controls.Add(CreateNotificationCard(notification));
            }
        }
        finally
        {
            _flow.ResumeLayout(true);
            _isLoading = false;
            _btnRefresh.SetLoading(false);
        }
    }

    private Control CreateNotificationCard(NotificationDto notification)
    {
        var card = new RoundedCardPanel
        {
            Width = Math.Max(460, _flow.ClientSize.Width - 28),
            Height = 108,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(16),
            SurfaceColor = notification.IsRead ? AppTheme.CardSurface : AppTheme.PrimarySoft,
            BorderColor = notification.IsRead ? AppTheme.CardBorder : AppTheme.Primary,
            Cursor = notification.IsRead ? Cursors.Default : Cursors.Hand
        };

        var title = new Label
        {
            Text = notification.Title,
            AutoSize = true,
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = Color.Transparent,
            Location = new Point(16, 12)
        };

        var content = new Label
        {
            Text = notification.Content,
            AutoEllipsis = true,
            AutoSize = false,
            Width = card.Width - 32,
            Height = 38,
            Font = AppTheme.BodyFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = Color.Transparent,
            Location = new Point(16, 38)
        };

        var displayTime = notification.CreatedAt.Kind == DateTimeKind.Utc
            ? notification.CreatedAt.ToLocalTime()
            : notification.CreatedAt;

        var time = new Label
        {
            Text = displayTime.ToString("dd/MM/yyyy HH:mm"),
            AutoSize = true,
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(16, 80)
        };

        card.Controls.AddRange(new Control[] { title, content, time });

        async void OnCardClick(object? _, EventArgs __) => await MarkAsReadAsync(notification, card);
        card.Click += OnCardClick;
        title.Click += OnCardClick;
        content.Click += OnCardClick;
        time.Click += OnCardClick;

        return card;
    }

    private async Task MarkAsReadAsync(NotificationDto notification, RoundedCardPanel card)
    {
        if (notification.IsRead) return;

        var res = await ApiClient.PutAsync<MarkNotificationReadResponseData>($"api/notifications/{notification.Id}/read");
        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, this);
            return;
        }

        notification.IsRead = true;
        card.SurfaceColor = AppTheme.CardSurface;
        card.BorderColor = AppTheme.CardBorder;
        card.Cursor = Cursors.Default;
        card.Invalidate();

        UnreadCountChanged?.Invoke(_notifications.Count(n => !n.IsRead));
    }
}
