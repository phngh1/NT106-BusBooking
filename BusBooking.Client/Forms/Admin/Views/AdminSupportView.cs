using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Khung nội dung hỗ trợ (UserControl)
/// </summary>
public class formNoiDungHoTro : UserControl
{
    private readonly Label _lblChatHeader;
    private readonly ModernButton _btnClaim;
    private readonly ModernButton _btnResolve;
    private readonly DoubleBufferedFlowLayoutPanel _flowMessages;
    private readonly ModernTextBox _txtReply;
    private readonly ModernButton _btnSend;

    private readonly HashSet<int> _renderedMessageIds = new();
    private int _ticketId;

    public event Action? TicketStatusUpdated;

    public formNoiDungHoTro()
    {
        BackColor = AppTheme.CardSurface;
        Font = AppTheme.BodyFont;
        DoubleBuffered = true;

        var chatCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(0)
        };

        var chatHeader = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 95,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(16, 10, 16, 10)
        };
        chatHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, chatHeader.Height - 1, chatHeader.Width, chatHeader.Height - 1);
        };

        var headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.CardSurface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lblChatHeader = new Label
        {
            Text = "Chọn ticket để xem hội thoại",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _btnResolve = new ModernButton
        {
            Text = "Đã xử lý",
            Icon = IconChar.Check,
            IconSize = 12,
            FillColor = AppTheme.SuccessBg,
            HoverColor = Color.FromArgb(187, 247, 208),
            ForeColor = AppTheme.SuccessFg,
            Size = new Size(150, 34),
            Margin = new Padding(0, 4, 0, 0)
        };
        _btnResolve.Click += async (_, _) => await UpdateStatusAsync(SupportTicketStatuses.Resolved);

        _btnClaim = new ModernButton
        {
            Text = "Nhận xử lý",
            Icon = IconChar.Headset,
            IconSize = 12,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(150, 34),
            Margin = new Padding(0)
        };
        _btnClaim.Click += async (_, _) => await UpdateStatusAsync(SupportTicketStatuses.Processing);

        var headerActions = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.CardSurface,
            Margin = new Padding(8, 0, 0, 0),
            Padding = new Padding(0)
        };
        headerActions.Controls.Add(_btnClaim);
        headerActions.Controls.Add(_btnResolve);

        headerLayout.Controls.Add(_lblChatHeader, 0, 0);
        headerLayout.Controls.Add(headerActions, 1, 0);
        chatHeader.Controls.Add(headerLayout);


        var composer = new DoubleBufferedPanel
        {
            Dock = DockStyle.Bottom,
            Height = 68,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(14)
        };
        composer.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, 0, composer.Width, 0);
        };

        _btnSend = new ModernButton
        {
            Text = "Gửi",
            Icon = IconChar.PaperPlane,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(100, 40),
            Dock = DockStyle.Right
        };
        _btnSend.Click += async (_, _) => await SendReplyAsync();

        var composerGap = new Panel { Dock = DockStyle.Right, Width = 10, BackColor = AppTheme.CardSurface };

        _txtReply = new ModernTextBox
        {
            Dock = DockStyle.Fill,
            Icon = IconChar.Pen,
            PlaceholderText = "Nhập phản hồi..."
        };

        _txtReply.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendReplyAsync();
            }
        };

        composer.Controls.Add(_txtReply);
        composer.Controls.Add(composerGap);
        composer.Controls.Add(_btnSend);

        _flowMessages = new DoubleBufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.White,
            Padding = new Padding(12)
        };

        chatCard.Controls.Add(_flowMessages);
        chatCard.Controls.Add(composer);
        chatCard.Controls.Add(chatHeader);
        Controls.Add(chatCard);

        SignalRService.Instance.MessageReceived += OnMessageReceived;
    }

    private void OnMessageReceived(SupportMessageDto msg)
    {
        SignalRService.SafeInvoke(this, () => AppendRealtimeMessage(msg));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SignalRService.Instance.MessageReceived -= OnMessageReceived;
        }
        base.Dispose(disposing);
    }

    public async Task LoadTicketAsync(SupportTicketSummaryDto ticket)
    {
        _ticketId = ticket.TicketId;
        _lblChatHeader.Text = $"#{_ticketId} - {ticket.CustomerName}";

        var res = await ApiClient.GetAsync<List<SupportMessageDto>>($"api/admin/support/tickets/{_ticketId}/messages");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _renderedMessageIds.Clear();
        _flowMessages.SuspendLayout();
        _flowMessages.Controls.Clear();

        foreach (var msg in res.Data)
        {
            AddMessage(msg);
        }
        _flowMessages.ResumeLayout();
        ScrollToBottom();
    }

    public void AddMessage(SupportMessageDto msg)
    {
        if (msg.Id > 0 && !_renderedMessageIds.Add(msg.Id))
            return;

        bool isAi = string.Equals(msg.SenderRole, "AI", StringComparison.OrdinalIgnoreCase);
        bool isMe = string.Equals(msg.SenderRole, UserRoles.Admin, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(msg.SenderRole, UserRoles.Support, StringComparison.OrdinalIgnoreCase) ||
                    isAi;
        int rowW = Math.Max(420, _flowMessages.ClientSize.Width - 36);
        _flowMessages.Controls.Add(new ChatBubbleControl(msg, isMe, rowW, isAi ? "Trợ lý AI" : "Khách hàng"));
    }

    public void AppendRealtimeMessage(SupportMessageDto msg)
    {
        if (msg.TicketId != _ticketId) return;
        AddMessage(msg);
        ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        if (_flowMessages.Controls.Count > 0)
        {
            _flowMessages.ScrollControlIntoView(_flowMessages.Controls[_flowMessages.Controls.Count - 1]);
        }
    }

    private async Task SendReplyAsync()
    {
        if (_ticketId <= 0)
        {
            UiHelper.ShowError("Chọn ticket hỗ trợ.", FindForm());
            return;
        }

        string text = _txtReply.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;

        if (!SignalRService.Instance.IsConnected)
        {
            await SignalRService.Instance.StartAsync();
            if (!SignalRService.Instance.IsConnected)
            {
                UiHelper.ShowError("Không thể kết nối tới máy chủ hỗ trợ.", FindForm());
                return;
            }
        }

        _btnSend.Enabled = false;
        try
        {
            bool sent = await SignalRService.Instance.SendMessageAsync(_ticketId, text);
            if (sent)
            {
                _txtReply.Text = string.Empty;
            }
            else
            {
                UiHelper.ShowError("Gửi tin nhắn thất bại.", FindForm());
            }
        }
        finally
        {
            _btnSend.Enabled = true;
        }
    }

    private async Task UpdateStatusAsync(string status)
    {
        if (_ticketId <= 0)
        {
            UiHelper.ShowError("Chọn ticket hỗ trợ.", FindForm());
            return;
        }
        var request = new UpdateSupportTicketStatusRequest { Status = status };
        var res = await ApiClient.PutAsync<UpdateSupportTicketStatusResponseData>($"api/admin/support/tickets/{_ticketId}/status", request);
        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        UiHelper.ShowInfo($"Đã cập nhật trạng thái: {status}", FindForm());
        TicketStatusUpdated?.Invoke();
    }
}

/// <summary>
/// Hỗ trợ khách hàng (formHoTroKhachHang)
/// </summary>
public class formHoTroKhachHang : Form
{
    private readonly ComboBox _cbStatus;
    private readonly ModernButton _btnFilter;
    private readonly DataGridView _dgvTickets;
    private readonly formNoiDungHoTro _chatPanel;

    private int _selectedTicketId;
    private bool _suppressSelectionChanged;

    public formHoTroKhachHang()
    {
        Text = "Hỗ trợ khách hàng";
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
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));

        var queueCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        var filterBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = AppTheme.CardSurface
        };
        _cbStatus = UiHelper.CreateStyledComboBox(0, 10, 180);
        _cbStatus.Items.AddRange(new object[]
        {
            "Tất cả",
            SupportTicketStatuses.Pending,
            SupportTicketStatuses.Processing,
            SupportTicketStatuses.WaitingCustomer,
            SupportTicketStatuses.Resolved
        });
        _cbStatus.SelectedIndex = 0;

        _btnFilter = new ModernButton
        {
            Text = "Lọc",
            Icon = IconChar.Search,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Location = new Point(190, 8),
            Size = new Size(82, 38)
        };
        _btnFilter.Click += async (_, _) => await LoadAsync();
        filterBar.Controls.AddRange(new Control[] { _cbStatus, _btnFilter });

        _dgvTickets = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvTickets, "Status");

        queueCard.Controls.Add(_dgvTickets);
        queueCard.Controls.Add(filterBar);

        _chatPanel = new formNoiDungHoTro
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0)
        };
        _dgvTickets.SelectionChanged += async (_, _) =>
        {
            if (!_suppressSelectionChanged && _dgvTickets.CurrentRow?.DataBoundItem is SupportTicketSummaryDto ticket)
            {
                _selectedTicketId = ticket.TicketId;
                await _chatPanel.LoadTicketAsync(ticket);
            }
        };
        _chatPanel.TicketStatusUpdated += async () => await LoadAsync();

        split.Controls.Add(queueCard, 0, 0);
        split.Controls.Add(_chatPanel, 1, 0);
        Controls.Add(split);
    }

    public async Task LoadAsync()
    {
        string status;
        if (_cbStatus.SelectedIndex > 0)
        {
            if (_cbStatus.SelectedItem != null)
            {
                status = _cbStatus.SelectedItem.ToString() ?? string.Empty;
            }
            else
            {
                status = "";
            }
        }
        else
        {
            status = "";
        }

        string endpoint = string.IsNullOrWhiteSpace(status) ? "api/admin/support/tickets"
            : $"api/admin/support/tickets?status={Uri.EscapeDataString(status)}";

        var res = await ApiClient.GetAsync<AdminSupportTicketListResponseData>(endpoint);
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _suppressSelectionChanged = true;
        _dgvTickets.DataSource = res.Data.Tickets.Items;
        if (_dgvTickets.Columns["TicketId"] != null) _dgvTickets.Columns["TicketId"].Visible = false;
        if (_dgvTickets.Columns["Title"] != null) _dgvTickets.Columns["Title"].Visible = false;
        if (_dgvTickets.Columns["CustomerName"] != null) _dgvTickets.Columns["CustomerName"].HeaderText = "Khách hàng";
        if (_dgvTickets.Columns["Status"] != null) _dgvTickets.Columns["Status"].HeaderText = "Trạng thái";
        if (_dgvTickets.Columns["HandlerName"] != null) _dgvTickets.Columns["HandlerName"].HeaderText = "Người xử lý";
        if (_dgvTickets.Columns["LastMessageAt"] != null)
        {
            _dgvTickets.Columns["LastMessageAt"].HeaderText = "Cập nhật";
            _dgvTickets.Columns["LastMessageAt"].DefaultCellStyle.Format = "HH:mm dd/MM";
        }
        _suppressSelectionChanged = false;
        _dgvTickets.ClearSelection();

        if (res.Data.Tickets.Items.Count > 0)
        {
            var target = res.Data.Tickets.Items.FirstOrDefault(t => t.TicketId == _selectedTicketId);
            if (target != null)
            {
                await _chatPanel.LoadTicketAsync(target);
            }
        }
    }

    public void AppendRealtimeMessage(SupportMessageDto msg) => _chatPanel.AppendRealtimeMessage(msg);
}