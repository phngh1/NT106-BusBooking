using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Quản lý quyền truy cập nhân viên (formQuanLyTruyCap) - Chỉ dành cho Admin.
/// </summary>
public class formQuanLyTruyCap : Form
{
    private readonly ModernButton _btnRefresh;
    private readonly ModernButton _btnLock;
    private readonly DataGridView _dgvAccounts;
    private readonly DataGridView _dgvPermissions;

    public formQuanLyTruyCap()
    {
        Text = "Quản lý quyền truy cập";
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
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));

        var accCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        var accHeader = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            Width = 600,
            BackColor = AppTheme.CardSurface
        };
        accHeader.Controls.Add(new Label
        {
            Text = "Danh sách tài khoản nhân viên",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(0, 10)
        });

        _btnLock = new ModernButton
        {
            Text = "Khóa tài khoản",
            Icon = IconChar.Ban,
            IconSize = 13,
            FillColor = AppTheme.DangerBg,
            HoverColor = Color.FromArgb(254, 202, 202),
            ForeColor = AppTheme.DangerFg,
            Size = new Size(146, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(accHeader.Width - 146, 4)
        };

        _btnRefresh = new ModernButton
        {
            Text = "Tải lại",
            Icon = IconChar.SyncAlt,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(96, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(accHeader.Width - 252, 4)
        };

        accHeader.Controls.AddRange(new Control[] { _btnRefresh, _btnLock });

        _dgvAccounts = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvAccounts, "Status");

        accCard.Controls.Add(_dgvAccounts);
        accCard.Controls.Add(accHeader);

        var permCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };
        permCard.Controls.Add(new Label
        {
            Text = "Bảng phân quyền theo vai trò",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            Dock = DockStyle.Top,
            Height = 40
        });

        _dgvPermissions = new DataGridView
        {
            Dock = DockStyle.Fill,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
        };
        ModernGridHelper.ApplyModernStyle(_dgvPermissions);
        _dgvPermissions.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;

        permCard.Controls.Add(_dgvPermissions);
        _dgvPermissions.BringToFront();

        split.Controls.Add(accCard, 0, 0);
        split.Controls.Add(permCard, 1, 0);
        Controls.Add(split);
    }

    public async Task LoadAsync() => await Task.CompletedTask;

    private async Task LockSelectedAsync() => await Task.CompletedTask;
}

public class AdminStaffView : formQuanLyTruyCap
{
}
