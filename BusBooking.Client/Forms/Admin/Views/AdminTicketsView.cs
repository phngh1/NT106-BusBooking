using System.Text;
using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Admin.Dialogs;
using BusBooking.Client.Forms.Customer;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Quản lý vé (formQuanLyVe) - Tra cứu theo mã vé, chuyến, trạng thái, xem chi tiết & đặt vé tại quầy.
/// </summary>
public class formQuanLyVe : Form
{
    private readonly ModernTextBox _txtCode;
    private readonly ComboBox _cbStatus;
    private readonly ModernButton _btnSearch;
    private readonly ModernButton _btnDetail;
    private readonly ModernButton _btnCounterBook;
    private readonly DataGridView _dgv;

    public formQuanLyVe()
    {
        Text = "Quản lý vé";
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
            Size = new Size(135, 40),
            Icon = IconChar.Search,
            PlaceholderText = "Mã vé"
        };

        _cbStatus = UiHelper.CreateStyledComboBox(145, 11, 145);
        _cbStatus.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            TicketStatuses.PendingPayment,
            TicketStatuses.Paid,
            TicketStatuses.Cancelled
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
            Location = new Point(300, 9),
            Size = new Size(100, 38)
        };
        _btnSearch.Click += async (_, _) => { await LoadAsync(); };

        _btnCounterBook = new ModernButton
        {
            Text = "Đặt vé mới",
            Icon = IconChar.Plus,
            IconSize = 13,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Size = new Size(170, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 170, 9)
        };
        _btnCounterBook.Click += async (_, _) =>
        {
            using var dlg = new formDatVeMoi();
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK) await LoadAsync();
        };

        _btnDetail = new ModernButton
        {
            Text = "Chi tiết",
            Icon = IconChar.TicketAlt,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Size = new Size(130, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 310, 9)
        };
        _btnDetail.Click += async (_, _) => await ShowDetailAsync();

        var btnCancel = new ModernButton
        {
            Text = "Hủy vé",
            Icon = IconChar.Ban,
            IconSize = 13,
            FillColor = AppTheme.DangerBg,
            HoverColor = Color.FromArgb(254, 202, 202),
            ForeColor = AppTheme.DangerFg,
            Size = new Size(120, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 440, 9)
        };
        btnCancel.Click += async (_, _) => await CancelSelectedAsync();

        var btnExport = new ModernButton
        {
            Text = "Xuất Excel",
            Icon = IconChar.FileExcel,
            IconSize = 13,
            FillColor = AppTheme.SuccessBg,
            HoverColor = Color.FromArgb(209, 250, 229),
            ForeColor = AppTheme.SuccessFg,
            Size = new Size(120, 38),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(toolbar.Width - 570, 9)
        };
        btnExport.Click += (_, _) => ExportCsv();

        toolbar.Controls.AddRange(new Control[]
        {
           _txtCode, _cbStatus, _btnSearch, btnExport, btnCancel, _btnDetail, _btnCounterBook
        });

        _dgv = new DataGridView { Dock = DockStyle.Fill };
        ModernGridHelper.ApplyModernStyle(_dgv, "Status", "Channel");
        _dgv.DoubleClick += async (_, _) => await ShowDetailAsync();

        card.Controls.Add(_dgv);
        card.Controls.Add(toolbar);
        Controls.Add(card);

        bool canManageTickets = SessionManager.IsInRole(UserRoles.Admin, UserRoles.Support, UserRoles.Staff);
        if (!canManageTickets)
        {
            btnCancel.Visible = false;
            _btnCounterBook.Visible = false;
        }
    }

    private async Task CancelSelectedAsync()
    {
        if (_dgv.CurrentRow?.DataBoundItem is not AdminTicketDto tk)
        {
            UiHelper.ShowError("Chọn một vé cần hủy.", FindForm());
            return;
        }

        string? reason = PromptCancelReason(tk.TicketCode);
        if (string.IsNullOrWhiteSpace(reason))
            return;

        var res = await ApiClient.PostAsync<object>(
            $"api/admin/tickets/{tk.TicketId}/cancel",
            new CancelTicketRequest { Reason = reason.Trim() });

        if (!res.Success)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        UiHelper.ShowInfo($"Đã hủy vé {tk.TicketCode}.", FindForm());
        await LoadAsync();
    }

    private string? PromptCancelReason(string ticketCode)
    {
        using var dlg = new Form
        {
            Text = $"Hủy vé {ticketCode}",
            Size = new Size(420, 200),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = AppTheme.CardSurface
        };

        var lbl = new Label
        {
            Text = "Nhập lý do hủy vé (ít nhất 3 ký tự):",
            Location = new Point(16, 16),
            AutoSize = true,
            Font = AppTheme.BodyFont
        };
        var txt = new TextBox
        {
            Location = new Point(16, 44),
            Width = 370,
            Font = AppTheme.BodyFont
        };
        var btnOk = new ModernButton
        {
            Text = "Xác nhận hủy",
            FillColor = AppTheme.DangerBg,
            ForeColor = AppTheme.DangerFg,
            Size = new Size(130, 34),
            Location = new Point(146, 98),
            DialogResult = DialogResult.OK
        };
        var btnNo = new ModernButton
        {
            Text = "Đóng",
            FillColor = AppTheme.PrimarySoft,
            ForeColor = AppTheme.Primary,
            Size = new Size(96, 34),
            Location = new Point(290, 98),
            DialogResult = DialogResult.Cancel
        };

        dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnNo });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnNo;

        return dlg.ShowDialog(FindForm()) == DialogResult.OK ? txt.Text : null;
    }

    public async Task LoadAsync()
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrWhiteSpace(_txtCode.Text))
            queryParams.Add($"ticketCode={Uri.EscapeDataString(_txtCode.Text.Trim())}");

        if (_cbStatus.SelectedIndex > 0 && _cbStatus.SelectedItem != null)
            queryParams.Add($"status={Uri.EscapeDataString(_cbStatus.SelectedItem.ToString()!)}");

        string url = "api/admin/tickets";
        if (queryParams.Count > 0) url += "?" + string.Join("&", queryParams);
        var res = await ApiClient.GetAsync<PagedResult<AdminTicketDto>>(url);
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        _dgv.DataSource = res.Data.Items;
        if (_dgv.Columns["TicketId"] != null) _dgv.Columns["TicketId"].Visible = false;
        if (_dgv.Columns["TicketCode"] != null) _dgv.Columns["TicketCode"].HeaderText = "Mã vé";
        if (_dgv.Columns["TripCode"] != null) _dgv.Columns["TripCode"].HeaderText = "Chuyến";
        if (_dgv.Columns["PassengerName"] != null) _dgv.Columns["PassengerName"].HeaderText = "Hành khách";
        if (_dgv.Columns["SeatCode"] != null) _dgv.Columns["SeatCode"].HeaderText = "Ghế";
        if (_dgv.Columns["TotalAmount"] != null)
        {
            _dgv.Columns["TotalAmount"].HeaderText = "Tổng tiền";
            _dgv.Columns["TotalAmount"].DefaultCellStyle.Format = "N0";
        }
        if (_dgv.Columns["Channel"] != null) _dgv.Columns["Channel"].HeaderText = "Kênh bán";
        if (_dgv.Columns["Status"] != null) _dgv.Columns["Status"].HeaderText = "Trạng thái";
    }

    private async Task ShowDetailAsync()
    {
        if (_dgv.CurrentRow?.DataBoundItem is not AdminTicketDto ticket)
        {
            UiHelper.ShowError("Chọn vé để xem", FindForm());
            return;
        }

        var res = await ApiClient.GetAsync<AdminTicketDetailDto>($"api/admin/tickets/{ticket.TicketId}");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, FindForm());
            return;
        }

        using var dlg = new frmTicketDetail(res.Data);
        dlg.ShowDialog(FindForm());
        if (dlg.PaymentUpdated)
            await LoadAsync();
    }

    private void ExportCsv()
    {
        if (_dgv.DataSource is not IEnumerable<AdminTicketDto> source)
        {
            UiHelper.ShowError("Chưa có dữ liệu vé để xuất.", FindForm());
            return;
        }

        var items = source.ToList();
        if (items.Count == 0)
        {
            UiHelper.ShowError("Danh sách vé đang trống.", FindForm());
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Title = "Xuất danh sách vé ra Excel (CSV)",
            Filter = "Excel CSV (*.csv)|*.csv",
            FileName = $"DanhSachVe_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (sfd.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        try
        {
            static string EscapeCsv(string? value)
            {
                string s = value ?? string.Empty;
                return s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                    ? $"\"{s.Replace("\"", "\"\"")}\""
                    : s;
            }

            var sb = new StringBuilder();
            sb.AppendLine("Mã vé,Mã chuyến,Hành khách,Ghế,Tổng tiền (VNĐ),Kênh bán,Trạng thái");
            foreach (var item in items)
            {
                sb.AppendLine(string.Join(",",
                    EscapeCsv(item.TicketCode),
                    EscapeCsv(item.TripCode),
                    EscapeCsv(item.PassengerName),
                    EscapeCsv(item.SeatCode),
                    item.TotalAmount.ToString("0"),
                    EscapeCsv(item.Channel),
                    EscapeCsv(item.Status)));
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            UiHelper.ShowInfo($"Đã xuất {items.Count} vé ra file:\n{sfd.FileName}", FindForm());
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"Lỗi xuất file CSV: {ex.Message}", FindForm());
        }
    }

    private sealed record TripFilterItem(int TripId, string Label);
}