using System.Drawing.Drawing2D;
using BusBooking.Client.Helpers;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;

namespace BusBooking.Client.Controls;

/// <summary>
/// Nút chọn ghế bo góc
/// </summary>
public class SeatButton : Control
{
    private bool _hovered;
    private bool _isSelected;

    public TripSeatDto Seat { get; private set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            Invalidate();
        }
    }

    public bool IsSelectable => Seat.Status == SeatStatuses.Available || Seat.HeldByMe;

    public SeatButton(TripSeatDto seat)
    {
        Seat = seat;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor,
            true);
        BackColor = Color.Transparent;
        Size = new Size(76, 62);
        Margin = new Padding(6);
        Font = AppTheme.CaptionBoldFont;
        Cursor = IsSelectable ? Cursors.Hand : Cursors.No;
    }

    public void UpdateSeat(TripSeatDto seat)
    {
        Seat = seat;
        if (!IsSelectable) _isSelected = false;
        Cursor = IsSelectable ? Cursors.Hand : Cursors.No;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        UpdateRegion();
    }

    public void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        var rect = new Rectangle(0, 0, Width, Height);
        using var path = AppTheme.CreateRoundedRect(rect, 10);
        Region?.Dispose();
        Region = new Region(path);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // Suppress default background rendering
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        Invalidate();
    }

    protected override void OnParentBackColorChanged(EventArgs e)
    {
        base.OnParentBackColorChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        // 1. Tô sạch 4 góc vuông bằng màu nền thực tế của container cha để bo tròn không bị đen hay lộ viền vuông
        Color parentBg = UiHelper.GetEffectiveBackColor(Parent);
        using (var parentBrush = new SolidBrush(parentBg))
        {
            e.Graphics.FillRectangle(parentBrush, ClientRectangle);
        }

        var rect = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        using var path = AppTheme.CreateRoundedRect(rect, 10);

        Color fill;
        Color border;
        Color textColor;

        if (_isSelected && IsSelectable)
        {
            fill = AppTheme.Primary;
            border = AppTheme.PrimaryDark;
            textColor = Color.White;
        }
        else if (Seat.Status == SeatStatuses.Available)
        {
            fill = _hovered ? AppTheme.PrimarySoft : AppTheme.CardSurface;
            border = _hovered ? AppTheme.Primary : Color.FromArgb(203, 213, 225);
            textColor = AppTheme.TextPrimary;
        }
        else if (Seat.Status == SeatStatuses.Pending)
        {
            fill = AppTheme.WarningBg;
            border = Color.FromArgb(245, 158, 11);
            textColor = AppTheme.WarningFg;
        }
        else
        {
            fill = AppTheme.NeutralBg;
            border = Color.FromArgb(203, 213, 225);
            textColor = AppTheme.NeutralFg;
        }

        using (var fillBrush = new SolidBrush(fill))
        {
            e.Graphics.FillPath(fillBrush, path);
        }

        using (var pen = new Pen(border, _isSelected || _hovered ? 2f : 1.3f))
        {
            e.Graphics.DrawPath(pen, path);
        }

        // Gối đầu ghế trên cùng để tạo hình dáng ghế trực quan
        var headrestRect = new Rectangle(Width / 2 - 14, 5, 28, 4);
        using (var headBrush = new SolidBrush(_isSelected ? Color.FromArgb(180, Color.White) : border))
        {
            e.Graphics.FillRectangle(headBrush, headrestRect);
        }

        var textRect = new Rectangle(4, 10, Width - 8, Height - 14);
        TextRenderer.DrawText(
            e.Graphics,
            Seat.SeatCode,
            Font,
            textRect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
