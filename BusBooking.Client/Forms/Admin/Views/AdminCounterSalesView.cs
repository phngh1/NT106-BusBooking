using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Admin.Dialogs;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Views;

/// <summary>
/// Màn hình Bán vé tại quầy (formBanVeTaiQuay) dành cho Nhân viên (Staff) & Admin:
/// tìm chuyến theo tuyến/ngày -> chọn ghế realtime -> nhập thông tin khách -> thanh toán Tiền mặt hoặc VietQR.
/// </summary>
public class formBanVeTaiQuay : Form
{
    private readonly ComboBox _cbFrom;
    private readonly ComboBox _cbTo;
    private readonly DateTimePicker _dtpDate;
    private readonly ModernButton _btnSearch;
    private readonly ModernButton _btnQuickBook;
    private readonly Label _lblResultCount;
    private readonly DoubleBufferedFlowLayoutPanel _flowTrips;
    private readonly RoundedCardPanel _emptyCard;

    private List<TripSearchItemDto> _currentTrips = new();
    private bool _locationsLoaded;

    public formBanVeTaiQuay()
    {
        Text = "Bán vé tại quầy";
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22, 18, 22, 18);
        DoubleBuffered = true;

        var searchBar = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            Height = 104,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(20, 14, 20, 14)
        };

        searchBar.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM ĐI", 22, 16));
        _cbFrom = UiHelper.CreateStyledComboBox(22, 40, 185, ComboBoxStyle.DropDown);

        var btnSwap = new ModernButton
        {
            Text = string.Empty,
            Icon = IconChar.ArrowRightArrowLeft,
            IconSize = 15,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            CornerRadius = 18,
            Location = new Point(214, 38),
            Size = new Size(38, 36)
        };

        searchBar.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM ĐẾN", 260, 16));
        _cbTo = UiHelper.CreateStyledComboBox(260, 40, 185, ComboBoxStyle.DropDown);

        btnSwap.Click += (_, _) =>
        {
            string tmp = _cbFrom.Text ?? string.Empty;
            _cbFrom.Text = _cbTo.Text ?? string.Empty;
            _cbTo.Text = tmp;
        };

        searchBar.Controls.Add(UiHelper.CreateFieldLabel("NGÀY KHỞI HÀNH", 458, 16));
        _dtpDate = new DateTimePicker
        {
            Location = new Point(458, 41),
            Size = new Size(155, 34),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Font = AppTheme.BodyFont,
            Value = DateTime.Today.AddDays(1)
        };

        _btnSearch = new ModernButton
        {
            Text = "Tìm chuyến",
            Icon = IconChar.Search,
            IconSize = 14,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(628, 36),
            Size = new Size(140, 42)
        };
        _btnSearch.Click += async (_, _) => await SearchAsync();

        _btnQuickBook = new ModernButton
        {
            Text = "Đặt vé nhanh",
            Icon = IconChar.TicketAlt,
            IconSize = 14,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(780, 36),
            Size = new Size(165, 42)
        };
        _btnQuickBook.Click += async (_, _) =>
        {
            using var dlg = new formDatVeMoi();
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                await SearchAsync();
        };

        searchBar.Controls.AddRange(new Control[] { _cbFrom, btnSwap, _cbTo, _dtpDate, _btnSearch, _btnQuickBook });

        var pnlToolbar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(4, 10, 4, 6)
        };

        _lblResultCount = new Label
        {
            Text = "Chọn tuyến và ngày khởi hành để tìm chuyến bán vé tại quầy",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CanvasBg,
            AutoSize = true,
            Location = new Point(4, 12)
        };
        pnlToolbar.Controls.Add(_lblResultCount);

        _flowTrips = new DoubleBufferedFlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(0, 6, 8, 16)
        };

        _emptyCard = new RoundedCardPanel
        {
            Size = new Size(820, 130),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder
        };
        var emptyIcon = new IconPictureBox
        {
            IconChar = IconChar.Bus,
            IconSize = 34,
            IconColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            Size = new Size(46, 46),
            Location = new Point(32, 42),
            SizeMode = PictureBoxSizeMode.CenterImage
        };
        var emptyTitle = new Label
        {
            Text = "Không có chuyến xe nào phù hợp trong ngày đã chọn",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(92, 40)
        };
        var emptySub = new Label
        {
            Text = "Hãy đổi ngày khởi hành hoặc nhấn 'Đặt vé nhanh' để chọn từ tất cả các chuyến sắp khởi hành.",
            Font = AppTheme.BodyFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(92, 70)
        };
        _emptyCard.Controls.AddRange(new Control[] { emptyIcon, emptyTitle, emptySub });

        _flowTrips.Resize += (_, _) => ResizeCards();

        Controls.Add(_flowTrips);
        Controls.Add(pnlToolbar);
        Controls.Add(searchBar);
    }

    public async Task LoadAsync()
    {
        if (!_locationsLoaded)
            await LoadLocationsAsync();
        await SearchAsync();
    }

    private async Task LoadLocationsAsync()
    {
        var res = await ApiClient.GetAsync<TripLocationsResponseData>("api/trips/locations");
        if (!res.Success || res.Data == null)
            return;

        _locationsLoaded = true;
        string currentFrom = _cbFrom.Text.Trim();
        string currentTo = _cbTo.Text.Trim();

        _cbFrom.BeginUpdate();
        _cbFrom.Items.Clear();
        _cbFrom.Items.AddRange(res.Data.Origins.Cast<object>().ToArray());
        _cbFrom.EndUpdate();

        _cbTo.BeginUpdate();
        _cbTo.Items.Clear();
        _cbTo.Items.AddRange(res.Data.Destinations.Cast<object>().ToArray());
        _cbTo.EndUpdate();

        if (!string.IsNullOrWhiteSpace(currentFrom))
            _cbFrom.Text = currentFrom;
        else if (_cbFrom.Items.Count > 0)
            _cbFrom.SelectedIndex = 0;

        if (!string.IsNullOrWhiteSpace(currentTo))
            _cbTo.Text = currentTo;
        else if (_cbTo.Items.Count > 0)
        {
            string selectedFrom = _cbFrom.Text.Trim();
            int diffIdx = -1;
            for (int i = 0; i < _cbTo.Items.Count; i++)
            {
                if (!string.Equals(_cbTo.Items[i]?.ToString(), selectedFrom, StringComparison.OrdinalIgnoreCase))
                {
                    diffIdx = i;
                    break;
                }
            }
            _cbTo.SelectedIndex = diffIdx >= 0 ? diffIdx : 0;
        }
    }

    private async Task SearchAsync()
    {
        if (_cbFrom.Items.Count == 0 && _cbTo.Items.Count == 0)
            await LoadLocationsAsync();

        string from = _cbFrom.Text.Trim();
        string to = _cbTo.Text.Trim();
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
        {
            _currentTrips = new List<TripSearchItemDto>();
            RenderTripCards();
            return;
        }

        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
        {
            UiHelper.ShowError("Điểm đi và điểm đến không được trùng nhau.", FindForm());
            return;
        }

        string date = _dtpDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        string url = $"api/trips?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}&date={date}";

        _btnSearch.Enabled = false;
        _lblResultCount.Text = "Đang tải danh sách chuyến xe...";
        try
        {
            var res = await ApiClient.GetAsync<List<TripSearchItemDto>>(url);
            if (!res.Success)
            {
                _currentTrips = new List<TripSearchItemDto>();
                RenderTripCards();
                _lblResultCount.Text = "Không tải được danh sách chuyến";
                UiHelper.ShowError(res.Message, FindForm());
                return;
            }

            _currentTrips = res.Data ?? new List<TripSearchItemDto>();
            RenderTripCards();
        }
        finally
        {
            _btnSearch.Enabled = true;
        }
    }

    private void RenderTripCards()
    {
        _flowTrips.SuspendLayout();
        _flowTrips.Controls.Clear();

        var ordered = _currentTrips.OrderBy(t => t.DepartureTime).ToList();
        int cardW = Math.Max(620, _flowTrips.ClientSize.Width - 28);

        if (ordered.Count == 0)
        {
            _lblResultCount.Text = "Không có chuyến xe nào phù hợp";
            _emptyCard.Width = cardW;
            _flowTrips.Controls.Add(_emptyCard);
        }
        else
        {
            _lblResultCount.Text = $"Tìm thấy {ordered.Count} chuyến xe khả dụng (nhấn 'Chọn chỗ' để bán vé tại quầy)";
            foreach (var trip in ordered)
            {
                var card = new TripCardItem(trip) { Width = cardW };
                card.SelectClicked += async (_, selectedTrip) => await OpenCounterBookingForTripAsync(selectedTrip);
                _flowTrips.Controls.Add(card);
            }
        }

        _flowTrips.ResumeLayout();
    }

    private async Task OpenCounterBookingForTripAsync(TripSearchItemDto trip)
    {
        using var dlg = new formDatVeMoi(trip.TripId);
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            await SearchAsync();
    }

    private void ResizeCards()
    {
        int cardW = Math.Max(620, _flowTrips.ClientSize.Width - 28);
        foreach (Control c in _flowTrips.Controls)
            c.Width = cardW;
    }
}
