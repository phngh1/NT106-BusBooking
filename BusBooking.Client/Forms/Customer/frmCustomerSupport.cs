using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Form Hỗ trợ trực tuyến - Khung Chat Bubble thời gian thực qua SignalRService.
/// </summary>
public class frmCustomerSupport : Form
{
    private readonly DoubleBufferedFlowLayoutPanel _flowMessages;
    private readonly ModernTextBox _txtMessage;
    private readonly ModernButton _btnSend;
    private readonly HashSet<int> _renderedIds = new();
    private int _currentTicketId;

    public frmCustomerSupport()
    {
        Text = "Hỗ trợ trực tuyến";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(0)
        };

        var pnlHeader = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 64,
            Width = 900,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(20, 12, 20, 12)
        };
        pnlHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };

        var icon = new IconPictureBox
        {
            IconChar = IconChar.Headset,
            IconSize = 22,
            IconColor = AppTheme.Primary,
            BackColor = AppTheme.CardSurface,
            Size = new Size(34, 34),
            Location = new Point(20, 15),
            SizeMode = PictureBoxSizeMode.CenterImage
        };

        var lblTitle = new Label
        {
            Text = "Hỗ trợ trực tuyến với nhà xe",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(62, 12)
        };

        var btnReload = new ModernButton
        {
            Text = "Tải lại",
            Icon = IconChar.SyncAlt,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(104, 34),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(pnlHeader.Width - 124, 15)
        };
        pnlHeader.Controls.AddRange(new Control[] { icon, lblTitle, btnReload });
        btnReload.Click += async (_, _) => await LoadAsync();
        var pnlBottom = new DoubleBufferedPanel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(18, 10, 18, 10)
        };
        pnlBottom.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
        };

        _btnSend = new ModernButton
        {
            Text = "Gửi",
            Icon = IconChar.PaperPlane,
            IconSize = 14,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(116, 40),
            Dock = DockStyle.Right
        };

        var spacer = new Panel { Dock = DockStyle.Right, Width = 12, BackColor = AppTheme.CardSurface };
        _btnSend.Click += async (_, _) => await SendAsync();
        _txtMessage = new ModernTextBox
        {
            Dock = DockStyle.Fill,
            Icon = IconChar.Pen,
            PlaceholderText = "Nhập nội dung câu hỏi hoặc yêu cầu hỗ trợ..."
        };

        pnlBottom.Controls.Add(_txtMessage);
        pnlBottom.Controls.Add(spacer);
        pnlBottom.Controls.Add(_btnSend);

        _txtMessage.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendAsync();
            }
        };
        _flowMessages = new DoubleBufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.White,
            Padding = new Padding(14)
        };

        card.Controls.Add(_flowMessages);
        card.Controls.Add(pnlBottom);
        card.Controls.Add(pnlHeader);
        Controls.Add(card);
    }

    public async Task LoadAsync()
    {
        var res = await ApiClient.GetAsync<PagedResult<SupportMessageDto>>("api/support/messages?page=1&pageSize=50");
        if (!res.Success)
        {
            if (Visible) UiHelper.ShowError(res.Message,this);
            return;
        }
        _flowMessages.SuspendLayout();
        _flowMessages.Controls.Clear();
        _renderedIds.Clear();

        var items = res.Data?.Items ?? new List<SupportMessageDto>();
        foreach (var msg in items)
        {
            if( msg.TicketId>0) _currentTicketId= msg.TicketId;
            RenderMessageBubble(msg);

        }
        _flowMessages.ResumeLayout();
        ScrollToBottom();
    }
    // Nhan tin nhan moi
    public void AppendIncomingMessage(SupportMessageDto msg)
    {
        // SignalR callback chay nen khong co quyen tac dong len UI nen phai dung SafeInvoke
        SignalRService.SafeInvoke(this, () =>
        {
            if (msg.TicketId > 0 && _currentTicketId > 0 && msg.TicketId != _currentTicketId)
            {
                return;
            }
            if (msg.TicketId > 0) _currentTicketId = msg.TicketId;
            RenderMessageBubble(msg);
            ScrollToBottom();
        }
        );
    }

    private async Task SendAsync()
    {
        string content = _txtMessage.Text.Trim();
        if (string.IsNullOrWhiteSpace(content)) return;

        await UiHelper.RunButtonActionAsync(_btnSend, "Đang gửi...", async () =>
        {
            //Ưu tiên gửi qua SignalR nếu kết nối đang bật (IsConnected) để tin nhắn bay đi tức thì và nhẹ nhàng hơn gọi API thông thường
            if (SignalRService.Instance.IsConnected)
            {
                bool sent = await SignalRService.Instance.SendMessageAsync(_currentTicketId, content);
                if (sent)
                {
                    _txtMessage.Text = string.Empty;
                    _txtMessage.FocusInput();
                    return;
                }
            }
            // Goi API HTTP thong thuong khi mat SignalR
            var res = await ApiClient.PostAsync<SendSupportMessageResponseData>(
                "api/support/messages",
                new CreateSupportMessageRequest { Content = content });

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            _currentTicketId = res.Data.TicketId;
            _txtMessage.Text = string.Empty;
            _txtMessage.FocusInput();

            AppendIncomingMessage(new SupportMessageDto
            {
                Id = res.Data.Id,
                TicketId = res.Data.TicketId,
                SenderId = SessionManager.CurrentUser?.Id ?? 0,
                SenderRole = UserRoles.Customer,
                Content = res.Data.Content,
                SentAt = res.Data.SentAt
            });
        }, this);
    }
    private void ScrollToBottom()
    {
        if (_flowMessages.Controls.Count > 0)
        {
            _flowMessages.ScrollControlIntoView(_flowMessages.Controls[^1]);
        }
    }
    // Ve bong bong chat
    private void RenderMessageBubble(SupportMessageDto msg)
    {
        if (msg.Id > 0 && !_renderedIds.Add(msg.Id))
            return;

        bool isMe = string.Equals(msg.SenderRole, UserRoles.Customer, StringComparison.OrdinalIgnoreCase);
        int rowW = Math.Max(420, _flowMessages.ClientSize.Width - 36);

        var row = new Panel
        {
            Width = rowW,
            AutoSize = true,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 10)
        };

        var bubble = new RoundedCardPanel
        {
            CornerRadius = 12,
            BorderThickness = 0,
            SurfaceColor = isMe ? AppTheme.Primary : AppTheme.SubtleBg,
            Padding = new Padding(12, 8, 12, 8),
            MaximumSize = new Size((int)(rowW * 0.72), 0),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = Size.Empty
        };

        var lblText = new Label
        {
            Text = msg.Content,
            Font = AppTheme.BodyFont,
            ForeColor = isMe ? Color.White : AppTheme.TextPrimary,
            BackColor = bubble.SurfaceColor,
            MaximumSize = new Size((int)(rowW * 0.68), 0),
            AutoSize = true,
            UseMnemonic = false
        };

        var lblTime = new Label
        {
            Text = $"{(isMe ? "Bạn" : "Hỗ trợ")} • {msg.SentAt:HH:mm dd/MM}",
            Font = AppTheme.CaptionFont,
            ForeColor = isMe ? Color.FromArgb(224, 231, 255) : AppTheme.TextMuted,
            BackColor = bubble.SurfaceColor,
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 0)
        };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = bubble.SurfaceColor
        };
        stack.Controls.Add(lblText);
        stack.Controls.Add(lblTime);
        bubble.Controls.Add(stack);

        row.Controls.Add(bubble);
        row.PerformLayout();
        bubble.Location = new Point(isMe ? Math.Max(0, rowW - bubble.Width) : 0, 0);

        _flowMessages.Controls.Add(row);
    }
}
