using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Admin.Dialogs;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using FontAwesome.Sharp;
using System.Windows.Forms.Design;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Quản lý quyền truy cập nhân viên (formQuanLyTruyCap) - Chỉ dành cho Admin.
/// </summary>
public class formQuanLyTruyCap : Form
{
    private readonly ModernButton _btnRefresh;
    private readonly ModernButton _btnAdd;
    private readonly ModernButton _btnUnlock;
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
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.CanvasBg
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 70f));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 30f));

        var accCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        var accHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.CardSurface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        accHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        accHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        accHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var lblAccTitle = new Label
        {
            Text = "Danh sách tài khoản nhân viên",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        _btnAdd = new ModernButton
        {
            Text = "Thêm nhân viên",
            Icon = IconChar.UserPlus,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            ForeColor = Color.White,
            Size = new Size(150, 36),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnAdd.Click += async (_, _) => await AddStaffAsync();

        _btnUnlock = new ModernButton
        {
            Text = "Mở khóa tài khoản",
            Icon = IconChar.Unlock,
            IconSize = 13,
            FillColor = AppTheme.SuccessBg,
            HoverColor = Color.FromArgb(187, 247, 208),
            ForeColor = AppTheme.SuccessFg,
            Size = new Size(168, 36),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnUnlock.Click += async (_, _) => await UnlockSelectedAsync();

        _btnLock = new ModernButton
        {
            Text = "Khóa tài khoản",
            Icon = IconChar.Ban,
            IconSize = 13,
            FillColor = AppTheme.DangerBg,
            HoverColor = Color.FromArgb(254, 202, 202),
            ForeColor = AppTheme.DangerFg,
            Size = new Size(176, 36),
            Margin = new Padding(0)
        };
        _btnLock.Click += async (_, _) => await LockSelectedAsync();

        _btnRefresh = new ModernButton
        {
            Text = "Tải lại",
            Icon = IconChar.SyncAlt,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(100, 36),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnRefresh.Click += async (_, _) => await LoadAsync();

        var accActions = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right,
            BackColor = AppTheme.CardSurface,
            Margin = new Padding(8, 0, 0, 0),
            Padding = new Padding(0)
        };
        accActions.Controls.Add(_btnRefresh);
        accActions.Controls.Add(_btnAdd);
        accActions.Controls.Add(_btnUnlock);
        accActions.Controls.Add(_btnLock);

        accHeader.Controls.Add(lblAccTitle, 0, 0);
        accHeader.Controls.Add(accActions, 1, 0);

        _dgvAccounts = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvAccounts, "Status");
        _dgvAccounts.SelectionChanged += (_, _) => UpdateActionButtons();

        accCard.Controls.Add(_dgvAccounts);
        accCard.Controls.Add(accHeader);

        var permCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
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
            Height = 25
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
        split.Controls.Add(permCard, 0, 1);
        Controls.Add(split);

        if (SessionManager.CurrentUser?.Role == UserRoles.Staff)
        {
            _btnAdd.Visible = false;
            _btnUnlock.Visible = false;
            _btnLock.Visible = false;
        }
    }

    public async Task LoadAsync()
    {
        var res = await ApiClient.GetAsync<StaffAccountsResponseData>("api/admin/staff-accounts");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _dgvAccounts.DataSource = res.Data.Accounts;
        if (_dgvAccounts.Columns["AccountId"] != null) _dgvAccounts.Columns["AccountId"].Visible = false;
        if (_dgvAccounts.Columns["FullName"] != null) _dgvAccounts.Columns["FullName"].HeaderText = "Họ và tên";
        if (_dgvAccounts.Columns["Email"] != null) _dgvAccounts.Columns["Email"].HeaderText = "Email";
        if (_dgvAccounts.Columns["Role"] != null) _dgvAccounts.Columns["Role"].HeaderText = "Vai trò";
        if (_dgvAccounts.Columns["Status"] != null) _dgvAccounts.Columns["Status"].HeaderText = "Trạng thái";
        UpdateActionButtons();

        _dgvPermissions.DataSource = res.Data.Permissions.Select(p => new
        {
            VaiTro = p.Role,
            ChucNangDuocPhep = string.Join(", ", p.Functions)
        }).ToList();
        if (_dgvPermissions.Columns["VaiTro"] != null)
        {
            _dgvPermissions.Columns["VaiTro"].HeaderText = "Vai trò";
            _dgvPermissions.Columns["VaiTro"].FillWeight = 28;
        }
        if (_dgvPermissions.Columns["ChucNangDuocPhep"] != null)
        {
            _dgvPermissions.Columns["ChucNangDuocPhep"].HeaderText = "Quyền";
            _dgvPermissions.Columns["ChucNangDuocPhep"].FillWeight = 72;
        }
    }

    private void UpdateActionButtons()
    {
        if (_dgvAccounts.CurrentRow?.DataBoundItem is not StaffAccountDto acc)
        {
            _btnUnlock.Enabled = false;
            _btnLock.Enabled = false;
            return;
        }

        bool isLocked = string.Equals(acc.Status, AccountStatuses.Locked, StringComparison.OrdinalIgnoreCase);
        _btnUnlock.Enabled = isLocked;
        _btnLock.Enabled = !isLocked;
    }

    private async Task LockSelectedAsync()
    {
        if (_dgvAccounts.CurrentRow?.DataBoundItem is not StaffAccountDto acc)
        {
            UiHelper.ShowError("Chọn một tài khoản nhân viên.", FindForm());
            return;
        }

        if (MessageBox.Show(FindForm(),
                $"Xác nhận khóa tài khoản {acc.FullName} ({acc.Email})?",
                "Xác nhận khóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var res = await ApiClient.PutAsync<LockStaffResponseData>($"api/admin/staff-accounts/{acc.AccountId}/lock");
        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        UiHelper.ShowInfo($"Đã khóa tài khoản {acc.Email}.", FindForm());
        await LoadAsync();
    }

    private async Task AddStaffAsync()
    {
        using var dlg = new frmAddStaff();
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        var req = dlg.RequestData;
        var res = await ApiClient.PostAsync<StaffAccountDto>("api/admin/staff-accounts", req);
        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        UiHelper.ShowInfo($"Đã thêm nhân viên {req.Email}.", FindForm());
        await LoadAsync();
    }

    private async Task UnlockSelectedAsync()
    {
        if (_dgvAccounts.CurrentRow?.DataBoundItem is not StaffAccountDto acc)
        {
            UiHelper.ShowError("Chọn một tài khoản nhân viên.", FindForm());
            return;
        }

        if (MessageBox.Show(FindForm(),
                $"Xác nhận mở khóa tài khoản {acc.FullName} ({acc.Email})?",
                "Xác nhận mở khóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var res = await ApiClient.PutAsync<LockStaffResponseData>($"api/admin/staff-accounts/{acc.AccountId}/unlock");
        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        UiHelper.ShowInfo($"Đã mở khóa tài khoản {acc.Email}.", FindForm());
        await LoadAsync();
    }
}