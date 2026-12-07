using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;
using System.Linq.Expressions;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Form Vé của tôi - Xem danh sách vé đã đặt và mở chi tiết vé.
/// </summary>
public class frmMyTickets : Form
{
    private readonly ComboBox _cbStatus;
    private readonly ModernButton _btnRefresh;
    private readonly ModernButton _btnDetail;
    private readonly DataGridView _dgvTickets;
    private bool _isLoading; // giup ko cho phep goi du lieu nhieu lan khi chua tai xong tranh xung dot

    public frmMyTickets()
    {
        Text = "Vé của tôi";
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
            Padding = new Padding(20)
        };

        var header = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Width = 900,
            BackColor = AppTheme.CardSurface
        };

        var lblTitle = new Label
        {
            Text = "Danh sách vé đã đặt",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(0, 10)
        };

        _cbStatus = UiHelper.CreateStyledComboBox(240, 10, 190);
        _cbStatus.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            TicketStatuses.PendingPayment,
            TicketStatuses.Paid,
            TicketStatuses.Cancelled
        });
        _cbStatus.SelectedIndex = 0;
        _cbStatus.SelectedIndexChanged += async (_, _) => await LoadAsync();
        _btnRefresh = new ModernButton
        {
            Text = "Làm mới",
            Icon = IconChar.SyncAlt,
            IconSize = 14,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(140, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(0, 8)
        };
        _btnRefresh.Click += async (_, _) => await LoadAsync();
        _btnDetail = new ModernButton
        {
            Text = "Xem chi tiết vé",
            Icon = IconChar.TicketAlt,
            IconSize = 14,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(180, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(0, 8)
        };
        _btnDetail.Click += async (_, _) => await OpenSelectedDetailAsync();
        header.Controls.AddRange(new Control[] { lblTitle, _cbStatus, _btnRefresh, _btnDetail });
        void LayoutHeaderButtons()
        {
            _btnDetail.Location = new Point(header.ClientSize.Width - _btnDetail.Width - 4, 8);
            _btnRefresh.Location = new Point(_btnDetail.Left - _btnRefresh.Width - 8, 8);
        }
        header.Resize += (_, _) => LayoutHeaderButtons();
        LayoutHeaderButtons();

        _dgvTickets = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false
        };
        ConfigureGridColumns();
        ModernGridHelper.ApplyModernStyle(_dgvTickets, "Status");
        _dgvTickets.DoubleClick += async (_, _) => await OpenSelectedDetailAsync();

        card.Controls.Add(_dgvTickets);
        card.Controls.Add(header);
        Controls.Add(card);
    }

    public async Task LoadAsync()
    {
        if (_isLoading) return;
        _isLoading = true;
        _btnRefresh.SetLoading(true, "Đang tải...");

        try
        {
            string url = "api/tickets/my?page=1&pageSize=100";
            if (_cbStatus.SelectedIndex > 0 && _cbStatus.SelectedItem != null)
            {
                string status = _cbStatus.SelectedItem.ToString()!;
                url = $"api/tickets/my?status={Uri.EscapeDataString(status)}&page=1&pageSize=100";
            }
            var res = await ApiClient.GetAsync<PagedResult<MyTicketDto>>(url);
            if (res.Success)
            {
                _dgvTickets.DataSource = res.Data?.Items ?? new List<MyTicketDto>();
            }
            else
            {
                UiHelper.ShowError(res.Message, this);
            }
        }
        finally
        {
            // Ha bien bao dang ban, tat chu Dang tai...
            _isLoading = false;
            _btnRefresh?.SetLoading(false);
        }
    }

    private async Task OpenSelectedDetailAsync()
    {
        if (_dgvTickets.CurrentRow?.DataBoundItem is not MyTicketDto selected)
        {
            UiHelper.ShowInfo("Vui lòng chọn một vé để xem chi tiết", this);
            return;
        }
        bool shouldReload = false;
        // Khoa nut chi tiet khi dang load mo frm
        await UiHelper.RunButtonActionAsync(_btnDetail, "Đang mở...", async () =>
        {
            var res = await ApiClient.GetAsync<TicketDetailDto>($"api/tickets/{selected.TicketId}");
            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }
            using var detailFrom = new frmTicketDetail(res.Data);
            detailFrom.ShowDialog(this);
            shouldReload = detailFrom.PaymentUpdated;
        }, this);

        if (shouldReload)
            await LoadAsync();
    }
    // Ham nay thiet ke cau truc 6 cot cho bang danh sach ve
    private void ConfigureGridColumns()
    {
        _dgvTickets.Columns.AddRange(
            new DataGridViewTextBoxColumn
            {
                Name = "TicketCode",
                DataPropertyName = nameof(MyTicketDto.TicketCode),
                HeaderText = "Mã vé",
                FillWeight = 16
            },
            new DataGridViewTextBoxColumn
            {
                Name = "RouteName",
                DataPropertyName = nameof(MyTicketDto.RouteName),
                HeaderText = "Tuyến xe",
                FillWeight = 28
            },
            new DataGridViewTextBoxColumn
            {
                Name = "DepartureTime",
                DataPropertyName = nameof(MyTicketDto.DepartureTime),
                HeaderText = "Giờ khởi hành",
                FillWeight = 18,
                DefaultCellStyle = new DataGridViewCellStyle { Format = "HH:mm dd/MM/yyyy" }
            },
            new DataGridViewTextBoxColumn
            {
                Name = "SeatCode",
                DataPropertyName = nameof(MyTicketDto.SeatCode),
                HeaderText = "Ghế",
                FillWeight = 10
            },
            new DataGridViewTextBoxColumn
            {
                Name = "TotalAmount",
                DataPropertyName = nameof(MyTicketDto.TotalAmount),
                HeaderText = "Tổng tiền",
                FillWeight = 14
            },
            new DataGridViewTextBoxColumn
            {
                Name = "Status",
                DataPropertyName = nameof(MyTicketDto.Status),
                HeaderText = "Trạng thái",
                FillWeight = 16
            });

        _dgvTickets.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_dgvTickets.Columns[e.ColumnIndex].Name == "TotalAmount" && e.Value is decimal amount)
            {
                e.Value = AppTheme.FormatVnd(amount);
                e.FormattingApplied = true;
            }
        };
    }
}
