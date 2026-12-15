using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Customer;

public class frmSeatSelection : Form
{
    private readonly TripSearchItemDto _trip;
    private readonly BusChassisControl _chassis;
    private readonly ComboBox _cbPickup;
    private readonly ComboBox _cbDropoff;
    private readonly CheckBox _chkShuttle;
    private readonly ModernButton _btnPickShuttleMap;
    private readonly Label _lblShuttleInfo;
    private string? _shuttleAddress;
    private double? _shuttleLat;
    private double? _shuttleLng;
    private double? _shuttleDistanceKm;
    private readonly ModernTextBox _txtName;
    private readonly ModernTextBox _txtPhone;
    private readonly ModernTextBox _txtEmail;
    private readonly Label _lblSelectedSeatSummary;
    private readonly Label _lblTotalFare;
    private readonly ModernButton _btnBook;
    private bool _isClosingCleanly;
    private List<TripSeatDto> _selectedSeats = new(); // Cap nhat danh sach dong
    private bool _isLoadingSeats;
    private bool _reloadSeatsQueued;

    public bool BookingSucceeded { get; private set; }

    public frmSeatSelection(TripSearchItemDto trip)
    {
        _trip = trip;

        Text = $"Chọn ghế - {trip.RouteName} ({trip.TripCode})";
        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        int initW = Math.Min(1120, Math.Max(980, workArea.Width - 60));
        int initH = Math.Min(760, Math.Max(580, workArea.Height - 40));
        Size = new Size(initW, initH);
        MinimumSize = new Size(960, Math.Min(580, Math.Max(520, workArea.Height - 60)));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        DoubleBuffered = true;

        // Top trip summary header
        var pnlTop = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(24, 12, 24, 12)
        };
        pnlTop.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1);
        };

        var lblRoute = new Label
        {
            Text = $"{trip.Origin}  →  {trip.Destination}   ({trip.TripCode})",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(24, 12)
        };

        var lblMeta = new Label
        {
            Text = $"Khởi hành: {trip.DepartureTime:HH:mm dd/MM/yyyy}   •   Loại xe: {trip.VehicleType}   •   Giá vé: {AppTheme.FormatVnd(trip.Price)}",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(24, 42)
        };

        var btnReload = new ModernButton
        {
            Text = "Làm mới ghế",
            Icon = IconChar.SyncAlt,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(160, 36),
            Location = new Point(Math.Max(300, initW - 200), 18)
        };
        pnlTop.Resize += (_, _) =>
        {
            btnReload.Location = new Point(Math.Max(300, pnlTop.ClientSize.Width - btnReload.Width - 24), 18);
        };
        pnlTop.Controls.AddRange(new Control[] { lblRoute, lblMeta, btnReload });
        btnReload.Click += async (_, _) => await LoadSeatsAsync();
        // Tai lại danh sách ghế
        Load += async (_, _) =>
        {
            SignalRService.Instance.SeatsChanged += OnSeatsChanged;
            SignalRService.Instance.ConnectionStateChanged += OnSignalRStateChanged;
            await SignalRService.Instance.JoinTripAsync(_trip.TripId);
            await LoadSeatsAsync();
        };

        FormClosing += async (_, e) =>
        {
            if (_isClosingCleanly) return;
            e.Cancel = true;

            SignalRService.Instance.SeatsChanged -= OnSeatsChanged;
            SignalRService.Instance.ConnectionStateChanged -= OnSignalRStateChanged;
            await LeaveAndReleaseOnCloseAsync();

            _isClosingCleanly = true;
            Close();
        };
        // Bottom fixed checkout bar
        var pnlBottom = new DoubleBufferedPanel
        {
            Dock = DockStyle.Bottom,
            Height = 76,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(24, 0, 0, 0)
        };
        pnlBottom.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.CardBorder);
            e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
        };

        _lblSelectedSeatSummary = new Label
        {
            Text = "Vui lòng chọn tối đa 5 ghế trống trên sơ đồ bên trái",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = AppTheme.CardSurface,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        var pnlBottomRight = new DoubleBufferedPanel
        {
            Dock = DockStyle.Right,
            Width = 480,
            BackColor = AppTheme.CardSurface
        };

        var lblTotalCaption = new Label
        {
            Text = "Tổng thanh toán:",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(200, 18),
            Location = new Point(0, 14)
        };

        _lblTotalFare = new Label
        {
            Text = "0 đ",
            Font = new Font("Segoe UI", 17f, FontStyle.Bold),
            ForeColor = AppTheme.Accent,
            BackColor = AppTheme.CardSurface,
            TextAlign = ContentAlignment.MiddleRight,
            Size = new Size(200, 34),
            Location = new Point(0, 32)
        };

        _btnBook = new ModernButton
        {
            Text = "Đặt vé & Thanh toán VietQR",
            Icon = IconChar.Qrcode,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Size = new Size(246, 46),
            Location = new Point(214, 15),
            Enabled = false
        };
        _btnBook.Click += async (_, _) => await BookAsync();
        pnlBottomRight.Controls.AddRange(new Control[]
        {
            lblTotalCaption, _lblTotalFare, _btnBook
        });

        pnlBottom.Controls.Add(_lblSelectedSeatSummary);
        pnlBottom.Controls.Add(pnlBottomRight);

        // Main Split Body
        var pnlBody = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(20, 16, 20, 16)
        };

        var pnlRightCard = new RoundedCardPanel
        {
            Dock = DockStyle.Right,
            Width = 385,
            AutoScroll = true,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(20)
        };

        var lblFormTitle = new Label
        {
            Text = "Thông tin hành khách & Điểm đón/trả",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            UseMnemonic = false,
            AutoSize = true,
            Location = new Point(20, 18)
        };

        int y = 56;
        pnlRightCard.Controls.Add(lblFormTitle);
        pnlRightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM ĐÓN", 20, y));
        _cbPickup = UiHelper.CreateStyledComboBox(20, y + 20, 342);
        pnlRightCard.Controls.Add(_cbPickup);

        y += 62;
        _chkShuttle = new CheckBox
        {
            Text = "Đón trung chuyển tận nơi (≤ 15 km)",
            Font = AppTheme.BodyBoldFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(20, y)
        };
        _btnPickShuttleMap = new ModernButton
        {
            Text = "Chọn bản đồ",
            Icon = IconChar.MapMarkedAlt,
            IconSize = 13,
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Location = new Point(20, y + 24),
            Size = new Size(138, 32),
            Enabled = false
        };
        _lblShuttleInfo = new Label
        {
            Text = "Chưa chọn vị trí trung chuyển",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            Location = new Point(164, y + 24),
            Size = new Size(198, 34)
        };

        _chkShuttle.CheckedChanged += (_, _) =>
        {
            _btnPickShuttleMap.Enabled = _chkShuttle.Checked;
            if (!_chkShuttle.Checked)
            {
                _shuttleAddress = null;
                _shuttleLat = null;
                _shuttleLng = null;
                _shuttleDistanceKm = null;
                _lblShuttleInfo.Text = "Chưa chọn vị trí trung chuyển";
                _lblShuttleInfo.ForeColor = AppTheme.TextMuted;
            }
        };
        _cbPickup.SelectedIndexChanged += (_, _) =>
        {
            if (_shuttleLat.HasValue)
            {
                _shuttleAddress = null;
                _shuttleLat = null;
                _shuttleLng = null;
                _shuttleDistanceKm = null;
                _lblShuttleInfo.Text = "Điểm đón đổi, vui lòng chọn lại bản đồ";
                _lblShuttleInfo.ForeColor = AppTheme.DangerFg;
            }
        };
        _btnPickShuttleMap.Click += (_, _) =>
        {
            if (_cbPickup.SelectedItem is not RoutePointDto pickupPoint)
            {
                UiHelper.ShowError("Vui lòng chọn điểm đón trước.", this);
                return;
            }
            using var dlg = new frmShuttleMapDialog(pickupPoint, _shuttleAddress, _shuttleLat, _shuttleLng);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedLat.HasValue && dlg.SelectedLng.HasValue)
            {
                _shuttleAddress = dlg.SelectedAddress;
                _shuttleLat = dlg.SelectedLat;
                _shuttleLng = dlg.SelectedLng;
                _shuttleDistanceKm = dlg.DistanceKm;
                _lblShuttleInfo.Text = $"{_shuttleAddress} ({_shuttleDistanceKm:0.##} km)";
                _lblShuttleInfo.ForeColor = AppTheme.SuccessFg;
            }
        };

        pnlRightCard.Controls.Add(_chkShuttle);
        pnlRightCard.Controls.Add(_btnPickShuttleMap);
        pnlRightCard.Controls.Add(_lblShuttleInfo);

        y += 66;
        pnlRightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM TRẢ", 20, y));
        _cbDropoff = UiHelper.CreateStyledComboBox(20, y + 20, 342);
        pnlRightCard.Controls.Add(_cbDropoff);

        y += 66;
        pnlRightCard.Controls.Add(UiHelper.CreateFieldLabel("HỌ TÊN HÀNH KHÁCH", 20, y));
        _txtName = new ModernTextBox
        {
            Location = new Point(20, y + 20),
            Size = new Size(342, 40),
            Icon = IconChar.User,
            Text = SessionManager.CurrentUser?.FullName ?? string.Empty
        };
        pnlRightCard.Controls.Add(_txtName);

        y += 72;
        pnlRightCard.Controls.Add(UiHelper.CreateFieldLabel("SỐ ĐIỆN THOẠI", 20, y));
        _txtPhone = new ModernTextBox
        {
            Location = new Point(20, y + 20),
            Size = new Size(342, 40),
            Icon = IconChar.Phone,
            PlaceholderText = "090xxxxxxx",
            Text = SessionManager.CurrentUser?.Phone ?? string.Empty
        };
        pnlRightCard.Controls.Add(_txtPhone);

        y += 72;
        pnlRightCard.Controls.Add(UiHelper.CreateFieldLabel("EMAIL NHẬN VÉ ĐIỆN TỬ", 20, y));
        _txtEmail = new ModernTextBox
        {
            Location = new Point(20, y + 20),
            Size = new Size(342, 40),
            Icon = IconChar.IdCard,
            Text = SessionManager.CurrentUser?.Email ?? string.Empty
        };
        pnlRightCard.Controls.Add(_txtEmail);

        var leftSeatCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Margin = new Padding(0, 0, 16, 0),
            Padding = new Padding(14)
        };

        var spacer = new Panel { Dock = DockStyle.Right, Width = 16, BackColor = AppTheme.CanvasBg };

        _chassis = new BusChassisControl
        {
            Dock = DockStyle.Fill,
            MaxSelection = BusBooking.Shared.Enums.BookingLimits.MaxSeatsPerOrder // Cap nhat MaxSelection len 5
        };
        _chassis.SeatsSelectionChanged += (_, seats) =>
        {
            _selectedSeats = seats.ToList();
            UpdateSelectionSummary();
        };

        _chassis.SeatToggleRequested = async (seat, isSelecting) =>
        {
            if (isSelecting)
            {
                var res = await ApiClient.PostAsync<SeatHoldResponseData>(
                    $"api/trips/{_trip.TripId}/seats/{seat.SeatId}/hold");

                if (!res.Success)
                {
                    UiHelper.ShowError(res.Message, this);
                    await LoadSeatsAsync(); // Đồng bộ lại sơ đồ vì người khác vừa giữ mất
                    return false;
                }
                return true;
            }
            else
            {
                var res = await ApiClient.DeleteAsync<int>(
                    $"api/trips/{_trip.TripId}/seats/{seat.SeatId}/hold");

                if (!res.Success)
                {
                    UiHelper.ShowError(res.Message, this);
                    return false;
                }
                return true;
            }
        };

        leftSeatCard.Controls.Add(_chassis);

        pnlBody.Controls.Add(leftSeatCard);
        pnlBody.Controls.Add(spacer);
        pnlBody.Controls.Add(pnlRightCard);

        Controls.Add(pnlBody);
        Controls.Add(pnlBottom);
        Controls.Add(pnlTop);
    }

    private async Task LoadSeatsAsync()
    {
        if (_isLoadingSeats)
        {
            _reloadSeatsQueued = true;
            return;
        }

        _isLoadingSeats = true;
        try
        {
            do
            {
                _reloadSeatsQueued = false;
                var res = await ApiClient.GetAsync<TripSeatsResponseData>($"api/trips/{_trip.TripId}/seats");
                if (!res.Success || res.Data == null)
                {
                    UiHelper.ShowError(res.Message, this);
                    return;
                }

                // Đồng bộ danh sách ghế đang do chính mình giữ từ Server
                _selectedSeats = res.Data.Seats.Where(s => s.HeldByMe).ToList();
                _chassis.SetSelectedSeats(_selectedSeats.Select(s => s.SeatId));
                _chassis.BindSeats(res.Data.Seats);
                UpdateSelectionSummary();

                // Chỉ gán điểm đón/trả lần đầu để lúc SignalR làm mới ghế không bị reset lựa chọn của khách
                if (_cbPickup.DataSource == null)
                {
                    _cbPickup.DataSource = res.Data.PickupPoints;
                    _cbPickup.DisplayMember = nameof(RoutePointDto.Name);
                    _cbPickup.ValueMember = nameof(RoutePointDto.Id);

                    _cbDropoff.DataSource = res.Data.DropoffPoints;
                    _cbDropoff.DisplayMember = nameof(RoutePointDto.Name);
                    _cbDropoff.ValueMember = nameof(RoutePointDto.Id);
                }
            }
            while (_reloadSeatsQueued && !IsDisposed);
        }
        finally
        {
            _isLoadingSeats = false;
        }
    }
    private void UpdateSelectionSummary()
    {
        if (_selectedSeats.Count == 0)
        {
            _lblSelectedSeatSummary.Text = "Vui lòng chọn tối đa 5 ghế trống trên sơ đồ bên trái";
            _lblSelectedSeatSummary.ForeColor = AppTheme.TextSecondary;
            _lblTotalFare.Text = "0 đ";
            _btnBook.Enabled = false;
            return;
        }

        string codes = string.Join(", ", _selectedSeats.Select(s => s.SeatCode));
        decimal total = _selectedSeats.Sum(s => s.Price > 0 ? s.Price : _trip.Price);

        _lblSelectedSeatSummary.Text = $"Đã chọn {_selectedSeats.Count} ghế: {codes}";
        _lblSelectedSeatSummary.ForeColor = AppTheme.PrimaryDark;
        _lblTotalFare.Text = AppTheme.FormatVnd(total);
        _btnBook.Enabled = true;
    }
    // Xu ly quy trinh dat ve va thanh toan
    private async Task BookAsync()
    {
        if (_selectedSeats.Count == 0)
        {
            UiHelper.ShowError("Vui lòng chọn ít nhất 1 ghế trống.", this);
            return;
        }

        if (_cbPickup.SelectedItem is not RoutePointDto pickup ||
            _cbDropoff.SelectedItem is not RoutePointDto dropoff)
        {
            UiHelper.ShowError("Vui lòng chọn đầy đủ điểm đón và điểm trả.", this);
            return;
        }

        string name = _txtName.Text.Trim();
        string phone = _txtPhone.Text.Trim();
        string email = _txtEmail.Text.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
        {
            UiHelper.ShowError("Vui lòng nhập họ tên và số điện thoại hành khách.", this);
            return;
        }

        if (_chkShuttle.Checked && (string.IsNullOrWhiteSpace(_shuttleAddress) || !_shuttleLat.HasValue || !_shuttleLng.HasValue))
        {
            UiHelper.ShowError("Vui lòng chọn vị trí đón trung chuyển hợp lệ trên bản đồ.", this);
            return;
        }

        await UiHelper.RunButtonActionAsync(_btnBook, "Đang tạo đơn...", async () =>
        {
            var req = new CreateBookingRequest
            {
                TripId = _trip.TripId,
                SeatIds = _selectedSeats.Select(s => s.SeatId).ToList(),
                PassengerName = name,
                PassengerPhone = phone,
                PassengerEmail = string.IsNullOrWhiteSpace(email) ? null : email,
                PickupPointId = pickup.Id,
                DropoffPointId = dropoff.Id,
                ShuttleAddress = _chkShuttle.Checked ? _shuttleAddress : null,
                ShuttleLat = _chkShuttle.Checked ? _shuttleLat : null,
                ShuttleLng = _chkShuttle.Checked ? _shuttleLng : null
            };

            var res = await ApiClient.PostAsync<BookingResponseData>("api/bookings", req);
            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                await LoadSeatsAsync();
                return;
            }

            string seatCodes = string.Join(", ", _selectedSeats.Select(s => s.SeatCode));
            using var qr = new frmPaymentQR(res.Data, _trip, seatCodes, name);
            qr.ShowDialog(this);

            if (qr.PaymentCompleted)
            {
                BookingSucceeded = true;
                Close();
            }
            else
            {
                // Khong huy cho giu lai 10p 
                UiHelper.ShowInfo(
                    $"Đơn {res.Data.OrderCode} đang chờ thanh toán. Ghế {seatCodes} được giữ cho bạn trong 10 phút.",
                    this);

                BookingSucceeded = true;
                Close();
            }
        }, this);
    }
    private void OnSeatsChanged(int tripId)
    {
        if (tripId != _trip.TripId) return;
        SignalRService.SafeInvoke(this, () => _ = LoadSeatsAsync());
    }

    private void OnSignalRStateChanged(bool connected)
    {
        if (connected)
            _ = SignalRService.Instance.JoinTripAsync(_trip.TripId);
    }

    private async Task LeaveAndReleaseOnCloseAsync()
    {
        try
        {
            await SignalRService.Instance.LeaveTripAsync(_trip.TripId);
            // Nếu thoát mà chưa bấm Đặt vé thì nhả hết ghế đang giữ để khách khác chọn ngay
            if (!BookingSucceeded)
                await ApiClient.DeleteAsync<int>($"api/trips/{_trip.TripId}/holds");
        }
        catch
        {
        }
    }
}
