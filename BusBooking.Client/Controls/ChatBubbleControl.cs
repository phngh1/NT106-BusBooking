using System;
using System.Drawing;
using System.Windows.Forms;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;

namespace BusBooking.Client.Controls;

/// <summary>
/// Control hiển thị một bong bóng tin nhắn chat
/// </summary>
public class ChatBubbleControl : Panel
{
    public ChatBubbleControl(SupportMessageDto msg, bool isMe, int rowWidth, string senderLabel = "Hỗ trợ")
    {
        int rowW = Math.Max(420, rowWidth);

        Width = rowW;
        AutoSize = true;
        BackColor = Color.White;
        Margin = new Padding(0, 0, 0, 10);

        var bubble = new RoundedCardPanel
        {
            CornerRadius = 12,
            BorderThickness = 0,
            SurfaceColor = isMe ? AppTheme.Primary : AppTheme.SubtleBg,
            Padding = new Padding(12, 8, 12, 8),
            MaximumSize = new Size((int)(rowW * 0.72), 0),
            AutoSize = true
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

        bool showCustomAiLabel = string.Equals(msg.SenderRole, "AI", StringComparison.OrdinalIgnoreCase);
        string displayAuthor = showCustomAiLabel
            ? "Trợ lý AI BusBooking"
            : (isMe ? "Bạn" : senderLabel);

        var lblTime = new Label
        {
            Text = $"{displayAuthor} • {msg.SentAt:HH:mm dd/MM}",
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
            BackColor = bubble.SurfaceColor
        };
        stack.Controls.Add(lblText);
        stack.Controls.Add(lblTime);
        bubble.Controls.Add(stack);

        Controls.Add(bubble);
        PerformLayout();
        bubble.Location = new Point(isMe ? Math.Max(0, rowW - bubble.Width) : 0, 0);
    }
}