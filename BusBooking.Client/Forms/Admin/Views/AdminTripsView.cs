using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Admin.Dialogs;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Quản lý chuyến xe (formQuanLyChuyenXe) với bộ lọc mã chuyến, tuyến, trạng thái và phân trang.
/// </summary>
public class formQuanLyChuyenXe : Form
{
    private readonly ModernTextBox _txtCode;
    private readonly ComboBox _cbStatus;
    private readonly ModernButton _btnSearch;
    private readonly ModernButton _btnAdd;
    private readonly ModernButton _btnBatchAdd;
    private readonly ModernButton _btnEdit;
    private readonly ModernButton _btnViewSeats;
    private readonly DataGridView _dgv;

    public event Action<int>? ViewTripSeatsRequested;

    public formQuanLyChuyenXe()
    {
        Text = "Quản lý chuyến xe";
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
            Padding = new Padding(18)
        };

        var toolbar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            Width = 1040,
            BackColor = AppTheme.CardSurface
        };

        _txtCode = new ModernTextBox
        {
            Location = new Point(0, 8),
            Size = new Size(160, 40),
            Icon = IconChar.Search,
            PlaceholderText = "Mã chuyến"
        };

        _cbStatus = UiHelper.CreateStyledComboBox(170, 11, 145);
        _cbStatus.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            TripStatuses.Upcoming,
            TripStatuses.Running,
            TripStatuses.Completed,
            TripStatuses.Cancelled
        });
        _cbStatus.SelectedIndex = 0;

        _btnSearch = new ModernButton
        {
            Text = "Lọc",
            Icon = IconChar.Search,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Location = new Point(330, 9),
            Size = new Size(100, 38)
        };
        _btnSearch.Click += async (_, _) => { await LoadAsync(); };

        _btnAdd = new ModernButton
        {
            Text = "Thêm chuyến",
            Icon = IconChar.Plus,
            IconSize = 13,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Size = new Size(170, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 170, 9)
        };
        _btnAdd.Click += async (_, _) =>
        {
            using var dlg = new formThemChuyen();
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                await LoadAsync();
        };

        _btnEdit = new ModernButton
        {
            Text = "Sửa chuyến",
            Icon = IconChar.PenToSquare,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(170, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 350, 9)
        };
        _btnEdit.Click += async (_, _) => await EditSelectedAsync();

        _btnViewSeats = new ModernButton
        {
            Text = "Sơ đồ ghế",
            Icon = IconChar.Chair,
            IconSize = 13,
            FillColor = AppTheme.SubtleBg,
            HoverColor = AppTheme.CardBorder,
            ForeColor = AppTheme.TextSecondary,
            Size = new Size(140, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 670, 9)
        };

        _btnBatchAdd = new ModernButton
        {
            Text = "Tạo lịch lặp",
            Icon = IconChar.CalendarPlus,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(150, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 510, 9)
        };
        _btnBatchAdd.Click += async (_, _) =>
        {
            using var dlg = new frmBatchTripCreator();
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                await LoadAsync();
        };

        toolbar.Controls.AddRange(new Control[]
        {
            _txtCode, _cbStatus, _btnSearch, _btnViewSeats, _btnBatchAdd, _btnEdit, _btnAdd
        });

        _dgv = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgv, "Status");
        _dgv.DoubleClick += async (_, _) => await EditSelectedAsync();
        _btnViewSeats.Click += (_, _) =>
        {
            if (_dgv.CurrentRow?.DataBoundItem is AdminTripDto trip)
                ViewTripSeatsRequested?.Invoke(trip.TripId);
        };

        card.Controls.Add(_dgv);
        card.Controls.Add(toolbar);
        Controls.Add(card);

        if (SessionManager.CurrentUser?.Role != UserRoles.Admin)
        {
            _btnAdd.Visible = false;
            _btnBatchAdd.Visible = false;
            _btnEdit.Text = "Xem chi tiết";
        }
    }

    public async Task LoadAsync()
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrWhiteSpace(_txtCode.Text))
            queryParams.Add($"tripCode={Uri.EscapeDataString(_txtCode.Text.Trim())}");

        if (_cbStatus.SelectedIndex > 0 && _cbStatus.SelectedItem != null)
            queryParams.Add($"status={Uri.EscapeDataString(_cbStatus.SelectedItem.ToString()!)}");

        string url = "api/admin/trips";
        if (queryParams.Count > 0) url += "?" + string.Join("&", queryParams);

        var res = await ApiClient.GetAsync<PagedResult<AdminTripDto>>(url);
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _dgv.DataSource = res.Data.Items;
        if (_dgv.Columns["TripId"] != null) _dgv.Columns["TripId"].Visible = false;
        if (_dgv.Columns["TripCode"] != null) _dgv.Columns["TripCode"].HeaderText = "Mã chuyến";
        if (_dgv.Columns["RouteName"] != null) _dgv.Columns["RouteName"].HeaderText = "Tuyến xe";
        if (_dgv.Columns["DepartureTime"] != null)
        {
            _dgv.Columns["DepartureTime"].HeaderText = "Khởi hành";
            _dgv.Columns["DepartureTime"].DefaultCellStyle.Format = "HH:mm dd/MM/yyyy";
        }
        if (_dgv.Columns["VehiclePlate"] != null) _dgv.Columns["VehiclePlate"].HeaderText = "Biển số";
        if (_dgv.Columns["DriverName"] != null) _dgv.Columns["DriverName"].HeaderText = "Tài xế";
        if (_dgv.Columns["AssistantName"] != null) _dgv.Columns["AssistantName"].HeaderText = "Phụ xe";
        if (_dgv.Columns["Price"] != null)
        {
            _dgv.Columns["Price"].HeaderText = "Giá vé";
            _dgv.Columns["Price"].DefaultCellStyle.Format = "N0";
        }
        if (_dgv.Columns["BookedSeats"] != null) _dgv.Columns["BookedSeats"].HeaderText = "Đã đặt";
        if (_dgv.Columns["TotalSeats"] != null) _dgv.Columns["TotalSeats"].HeaderText = "Tổng ghế";
        if (_dgv.Columns["Status"] != null) _dgv.Columns["Status"].HeaderText = "Trạng thái";
    }

    private async Task EditSelectedAsync()
    {
        if (_dgv.CurrentRow?.DataBoundItem is not AdminTripDto trip)
        {
            UiHelper.ShowError("Chọn chuyến để sửa.", FindForm());
            return;
        }

        using (var dlg = new formSuaChuyen(trip.TripId))
        {
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                await LoadAsync();
        }
    }
}