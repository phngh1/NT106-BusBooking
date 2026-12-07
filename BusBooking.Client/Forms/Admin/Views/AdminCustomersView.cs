using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;
using System.Windows.Forms.Design;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Tra cứu khách hàng và lịch sử vé của khách (formTraCuuKhachHang).
/// </summary>
public class formTraCuuKhachHang : Form
{
    private readonly ModernTextBox _txtName;
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtPhone;
    private readonly ModernButton _btnSearch;
    private readonly DataGridView _dgvCustomers;
    private readonly DataGridView _dgvCustomerTickets;
    private readonly Label _lblDetailHeader;

    public formTraCuuKhachHang()
    {
        Text = "Tra cứu khách hàng";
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
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

        var leftCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 10, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        var searchBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Width = 540,
            BackColor = AppTheme.CardSurface
        };

        _txtName = new ModernTextBox { Location = new Point(0, 8), Size = new Size(130, 38), Icon = IconChar.User, PlaceholderText = "Họ tên" };
        _txtEmail = new ModernTextBox { Location = new Point(138, 8), Size = new Size(140, 38), Icon = IconChar.IdCard, PlaceholderText = "Email" };
        _txtPhone = new ModernTextBox { Location = new Point(286, 8), Size = new Size(116, 38), Icon = IconChar.Headset, PlaceholderText = "SĐT" };
        _btnSearch = new ModernButton
        {
            Text = "Tìm",
            Icon = IconChar.Search,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(410, 8),
            Size = new Size(76, 38)
        };
        _btnSearch.Click += async (_, _) => await LoadAsync();
        searchBar.Controls.AddRange(new Control[] { _txtName, _txtEmail, _txtPhone, _btnSearch });

        _dgvCustomers = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvCustomers);
        _dgvCustomers.SelectionChanged += async (_, _) =>
        {
            if (_dgvCustomers.CurrentRow?.DataBoundItem is AdminCustomerDto c)
                await LoadCustomerDetailAsync(c.CustomerId);
        };

        leftCard.Controls.Add(_dgvCustomers);
        leftCard.Controls.Add(searchBar);

        var rightCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(16)
        };

        _lblDetailHeader = new Label
        {
            Text = "Chọn khách hàng để xem lịch sử vé",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            Dock = DockStyle.Top,
            Height = 46
        };

        _dgvCustomerTickets = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgvCustomerTickets, "Status");

        rightCard.Controls.Add(_dgvCustomerTickets);
        rightCard.Controls.Add(_lblDetailHeader);

        split.Controls.Add(leftCard, 0, 0);
        split.Controls.Add(rightCard, 1, 0);
        Controls.Add(split);

        Load += async (_, _) => await LoadAsync();
    }

    public async Task LoadAsync()
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrWhiteSpace(_txtName.Text))
            queryParams.Add($"fullName={Uri.EscapeDataString(_txtName.Text.Trim())}");

        if (!string.IsNullOrWhiteSpace(_txtEmail.Text))
            queryParams.Add($"email={Uri.EscapeDataString(_txtEmail.Text.Trim())}");

        if (!string.IsNullOrWhiteSpace(_txtPhone.Text))
            queryParams.Add($"phone={Uri.EscapeDataString(_txtPhone.Text.Trim())}");

        string url = "api/admin/customers";
        if (queryParams.Count > 0) url += "?" + string.Join("&", queryParams);

        var res = await ApiClient.GetAsync<PagedResult<AdminCustomerDto>>(url);
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _dgvCustomers.DataSource = res.Data.Items;
        if (_dgvCustomers.Columns["CustomerId"] != null) _dgvCustomers.Columns["CustomerId"].Visible = false;
        if (_dgvCustomers.Columns["FullName"] != null) _dgvCustomers.Columns["FullName"].HeaderText = "Họ tên";
        if (_dgvCustomers.Columns["Email"] != null) _dgvCustomers.Columns["Email"].HeaderText = "Email";
        if (_dgvCustomers.Columns["Phone"] != null) _dgvCustomers.Columns["Phone"].HeaderText = "Số điện thoại";
        if (_dgvCustomers.Columns["TicketCount"] != null) _dgvCustomers.Columns["TicketCount"].HeaderText = "Số vé";

        if (res.Data.Items.Count > 0)
        {
            await LoadCustomerDetailAsync(res.Data.Items[0].CustomerId);
        }
        else
        {
            _lblDetailHeader.Text = "Không tìm thấy khách hàng.";
            _dgvCustomerTickets.DataSource = new List<CustomerTicketSummaryDto>();
        }
    }

    private async Task LoadCustomerDetailAsync(int customerId)
    {
        var res = await ApiClient.GetAsync<AdminCustomerDetailDto>($"api/admin/customers/{customerId}");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        var d = res.Data;
        _lblDetailHeader.Text = $"Vé của: {d.FullName}  •  {d.Phone ?? d.Email}";
        _dgvCustomerTickets.DataSource = d.Tickets;
        if (_dgvCustomerTickets.Columns["TicketId"] != null) _dgvCustomerTickets.Columns["TicketId"].Visible = false;
        if (_dgvCustomerTickets.Columns["TicketCode"] != null) _dgvCustomerTickets.Columns["TicketCode"].HeaderText = "Mã vé";
        if (_dgvCustomerTickets.Columns["RouteName"] != null) _dgvCustomerTickets.Columns["RouteName"].HeaderText = "Tuyến xe";
        if (_dgvCustomerTickets.Columns["DepartureTime"] != null)
        {
            _dgvCustomerTickets.Columns["DepartureTime"].HeaderText = "Khởi hành";
            _dgvCustomerTickets.Columns["DepartureTime"].DefaultCellStyle.Format = "HH:mm dd/MM/yyyy";
        }
        if (_dgvCustomerTickets.Columns["Status"] != null) _dgvCustomerTickets.Columns["Status"].HeaderText = "Trạng thái";
    }
}