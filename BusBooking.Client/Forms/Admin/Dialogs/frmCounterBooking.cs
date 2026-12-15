using BusBooking.Client.Controls;
using BusBooking.Client.Forms.Customer;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Dialogs;

/// <summary>
/// Đặt vé mới tại quầy (formDatVeMoi) với sơ đồ chọn ghế trực quan + thông tin hành khách (Kênh Trực tiếp).
/// </summary>
public class formDatVeMoi : Form
{
    private readonly int? _presetTripId;
    private readonly int? _presetSeatId;

    private readonly BusChassisControl _chassis;
    private readonly ComboBox _cbTrip;
    private readonly Label _lblSeats;
    private readonly Label _lblTotal;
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
    private readonly ComboBox _cbPaymentMethod;
    private readonly ModernButton _btnCreate;
    private bool _suppressTripEvent;
    private List<TripSeatDto> _selectedSeats = new(); // Các ghế mình đang giữ
    private int _tripId;       // Chuyến đang xem
    private int _loadVersion;  // Bỏ qua kết quả tải cũ khi có lần tải mới hơn
    private bool _isClosingCleanly;
    public formDatVeMoi(int? presetTripId = null, int? presetSeatId = null)
    {
        _presetTripId = presetTripId;
        _presetSeatId = presetSeatId;

        Text = "Đặt vé mới tại quầy (Trực tiếp)";
        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Size = new Size(1060, Math.Min(780, Math.Max(660, workArea.Height - 40)));
        MinimumSize = new Size(980, Math.Min(680, Math.Max(600, workArea.Height - 60)));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(18);
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 14);

        var rightCard = new RoundedCardPanel
        {
            Dock = DockStyle.Right,
            Width = 380,
            AutoScroll = true,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder
        };

        rightCard.Controls.Add(new Label
        {
            Text = "Thông tin xuất vé tại quầy",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(20, 16)
        });

        int y = 56;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("CHỌN CHUYẾN SẮP KHỞI HÀNH", 20, y));
        _cbTrip = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        _cbTrip.SelectedIndexChanged += async (_, _) =>
        {
            if (!_suppressTripEvent && _cbTrip.SelectedItem is TripSelectItem item)
                await ChangeTripAsync(item.TripId);
        };
        rightCard.Controls.Add(_cbTrip);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("GHẾ ĐANG CHỌN (NHẤN TRÊN SƠ ĐỒ)", 20, y));
        _lblSeats = new Label
        {
            Font = AppTheme.BodyFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.CardSurface,
            Location = new Point(20, y + 20),
            Size = new Size(336, 28),
            AutoEllipsis = true
        };
        rightCard.Controls.Add(_lblSeats);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM ĐÓN", 20, y));
        _cbPickup = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        rightCard.Controls.Add(_cbPickup);

        y += 60;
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
            Size = new Size(134, 32),
            Enabled = false
        };
        _lblShuttleInfo = new Label
        {
            Text = "Chưa chọn vị trí trung chuyển",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            BackColor = AppTheme.CardSurface,
            Location = new Point(160, y + 24),
            Size = new Size(196, 34)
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
                _lblShuttleInfo.Text = "Điểm đón đổi, chọn lại bản đồ";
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
        rightCard.Controls.Add(_chkShuttle);
        rightCard.Controls.Add(_btnPickShuttleMap);
        rightCard.Controls.Add(_lblShuttleInfo);

        y += 64;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("ĐIỂM TRẢ", 20, y));
        _cbDropoff = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        rightCard.Controls.Add(_cbDropoff);

        y += 62;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("HỌ TÊN HÀNH KHÁCH", 20, y));
        _txtName = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.User };
        rightCard.Controls.Add(_txtName);

        y += 66;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("SỐ ĐIỆN THOẠI", 20, y));
        _txtPhone = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.Phone };
        rightCard.Controls.Add(_txtPhone);

        y += 66;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("EMAIL (TÙY CHỌN)", 20, y));
        _txtEmail = new ModernTextBox { Location = new Point(20, y + 20), Size = new Size(336, 38), Icon = IconChar.IdCard };
        rightCard.Controls.Add(_txtEmail);

        y += 66;
        rightCard.Controls.Add(UiHelper.CreateFieldLabel("PHƯƠNG THỨC THANH TOÁN", 20, y));
        _cbPaymentMethod = UiHelper.CreateStyledComboBox(20, y + 20, 336);
        _cbPaymentMethod.Items.AddRange(new object[]
        {
            "Tiền mặt tại quầy",
            "Chuyển khoản VietQR"
        });
        _cbPaymentMethod.SelectedIndex = 0;
        rightCard.Controls.Add(_cbPaymentMethod);

        y += 62;
        rightCard.Controls.Add(new Label
        {
            Text = "Tổng thanh toán:",
            Font = AppTheme.CardTitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(20, y + 4),
            Size = new Size(150, 30)
        });
        _lblTotal = new Label
        {
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.Accent,
            BackColor = AppTheme.CardSurface,
            TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(170, y + 4),
            Size = new Size(186, 30)
        };
        rightCard.Controls.Add(_lblTotal);
        UpdateSeatSummary();

        _btnCreate = new ModernButton
        {
            Text = "Xuất vé tại quầy (Tiền mặt)",
            Icon = IconChar.TicketAlt,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(20, y + 42),
            Size = new Size(336, 44)
        };
        _cbPaymentMethod.SelectedIndexChanged += (_, _) =>
        {
            bool isQr = _cbPaymentMethod.SelectedIndex == 1;
            _btnCreate.Text = isQr ? "Tạo mã VietQR thanh toán" : "Xuất vé tại quầy (Tiền mặt)";
            _btnCreate.Icon = isQr ? IconChar.Qrcode : IconChar.TicketAlt;
        };
        _btnCreate.Click += async (_, _) => await CreateTicketAsync();
        rightCard.Controls.Add(_btnCreate);

        var leftCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(12)
        };
        _chassis = new BusChassisControl
        {
            Dock = DockStyle.Fill,
            MaxSelection = int.MaxValue // Nhân viên bán tại quầy không giới hạn số vé
        };
        _chassis.SeatsSelectionChanged += (_, seats) =>
        {
            _selectedSeats = seats.ToList();
            UpdateSeatSummary();
        };
        // Bấm ghế thì giữ / nhả ghế trên server trước, thành công mới đổi màu
        _chassis.SeatToggleRequested = ToggleSeatHoldAsync;
        leftCard.Controls.Add(_chassis);

        var spacer = new Panel { Dock = DockStyle.Right, Width = 14, BackColor = AppTheme.CanvasBg };
        Controls.Add(leftCard);
        Controls.Add(spacer);
        Controls.Add(rightCard);
        SignalRService.Instance.SeatsChanged += OnSeatsChanged;
        SignalRService.Instance.ConnectionStateChanged += OnSignalRStateChanged;

        FormClosing += async (_, e) =>
        {
            if (_isClosingCleanly) return;
            e.Cancel = true;

            SignalRService.Instance.SeatsChanged -= OnSeatsChanged;
            SignalRService.Instance.ConnectionStateChanged -= OnSignalRStateChanged;
            await LeaveAndReleaseAsync(_tripId);

            _isClosingCleanly = true;
            Close();
        };

        Load += async (_, _) => await LoadTripsAsync();
    }

    private void OnSignalRStateChanged(bool connected)
    {
        if (connected && _tripId > 0)
            _ = SignalRService.Instance.JoinTripAsync(_tripId);
    }

    private async Task LoadTripsAsync()
    {
        var res = await ApiClient.GetAsync<PagedResult<AdminTripDto>>(
            $"api/admin/trips?status={Uri.EscapeDataString(TripStatuses.Upcoming)}&page=1&pageSize=100");
        if (!res.Success || res.Data == null)
        {
            UiHelper.ShowError(res.Message, this);
            return;
        }

        var items = res.Data.Items
            .Select(t => new TripSelectItem(t.TripId, $"{t.TripCode} | {t.RouteName} ({t.DepartureTime:HH:mm dd/MM})"))
            .ToList();

        _suppressTripEvent = true;
        _cbTrip.DisplayMember = nameof(TripSelectItem.Display);
        _cbTrip.ValueMember = nameof(TripSelectItem.TripId);
        _cbTrip.DataSource = items;
        if (_presetTripId.HasValue)
        {
            _cbTrip.SelectedValue = _presetTripId.Value;
        }
        _suppressTripEvent = false;

        if (_cbTrip.SelectedItem is TripSelectItem selected)
            await ChangeTripAsync(selected.TripId);
    }

    private async Task ChangeTripAsync(int tripId)
    {
        if (_tripId != 0 && _tripId != tripId)
            await LeaveAndReleaseAsync(_tripId);

        _tripId = tripId;
        _selectedSeats.Clear();
        UpdateSeatSummary();
        _cbPickup.DataSource = null;
        _cbDropoff.DataSource = null;

        await SignalRService.Instance.JoinTripAsync(tripId);
        await ReloadSeatsAsync();

        // Mở từ "Sơ đồ ghế": giữ luôn ghế đã bấm bên đó
        if (tripId == _presetTripId && _presetSeatId is int seatId && _selectedSeats.Count == 0)
        {
            var hold = await ApiClient.PostAsync<SeatHoldResponseData>($"api/admin/tickets/holds/{tripId}/seats/{seatId}");
            if (!hold.Success)
                UiHelper.ShowError(hold.Message, this);
            await ReloadSeatsAsync();
        }
    }

    private async Task ReloadSeatsAsync()
    {
        int tripId = _tripId;
        int version = ++_loadVersion;
        var res = await ApiClient.GetAsync<AdminTripSeatsResponseData>($"api/admin/trips/{tripId}/seats");
        if (IsDisposed || version != _loadVersion || !res.Success || res.Data == null)
            return;

        // Ghế đang chọn lấy theo server (HeldByMe), phải gán trước khi vẽ lại sơ đồ
        _selectedSeats = res.Data.Seats.Where(s => s.HeldByMe).ToList();
        _chassis.SetSelectedSeats(_selectedSeats.Select(s => s.SeatId));
        _chassis.BindSeats(res.Data.Seats);
        UpdateSeatSummary();

        // Chỉ gán điểm đón/trả lần đầu của chuyến, để làm mới ghế không reset lựa chọn
        if (_cbPickup.DataSource == null)
        {
            _cbPickup.DisplayMember = nameof(RoutePointDto.Name);
            _cbPickup.ValueMember = nameof(RoutePointDto.Id);
            _cbPickup.DataSource = res.Data.PickupPoints;

            _cbDropoff.DisplayMember = nameof(RoutePointDto.Name);
            _cbDropoff.ValueMember = nameof(RoutePointDto.Id);
            _cbDropoff.DataSource = res.Data.DropoffPoints;
        }
    }

    private async Task<bool> ToggleSeatHoldAsync(TripSeatDto seat, bool isSelecting)
    {
        string url = $"api/admin/tickets/holds/{_tripId}/seats/{seat.SeatId}";

        if (isSelecting)
        {
            var res = await ApiClient.PostAsync<SeatHoldResponseData>(url);
            if (res.Success) return true;

            UiHelper.ShowError(res.Message, this);
            await ReloadSeatsAsync(); // người khác vừa giữ mất ghế
            return false;
        }

        var release = await ApiClient.DeleteAsync<int>(url);
        if (!release.Success)
            UiHelper.ShowError(release.Message, this);
        return release.Success;
    }

    private async Task LeaveAndReleaseAsync(int tripId)
    {
        if (tripId <= 0) return;
        try
        {
            await ApiClient.DeleteAsync<int>($"api/admin/tickets/holds/{tripId}");
            await SignalRService.Instance.LeaveTripAsync(tripId);
        }
        catch
        {
            // Lỗi mạng khi đóng hộp: ghế tự nhả khi hết thời gian giữ
        }
    }

    private void UpdateSeatSummary()
    {
        _lblSeats.Text = _selectedSeats.Count == 0
            ? "Chưa chọn ghế"
            : string.Join(", ", _selectedSeats.Select(s => s.SeatCode));
        _lblTotal.Text = AppTheme.FormatVnd(_selectedSeats.Sum(s => s.Price));
    }

    private void OnSeatsChanged(int tripId)
    {
        SignalRService.SafeInvoke(this, () =>
        {
            if (tripId == _tripId)
                _ = ReloadSeatsAsync();
        });
    }

    private async Task CreateTicketAsync()
    {
        if (_cbTrip.SelectedItem is not TripSelectItem trip ||
            _selectedSeats.Count == 0 ||
            _cbPickup.SelectedItem is not RoutePointDto pickup ||
            _cbDropoff.SelectedItem is not RoutePointDto dropoff)
        {
            UiHelper.ShowError("Vui lòng chọn đầy đủ chuyến xe, ghế trống và điểm đón/trả.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(_txtName.Text) || string.IsNullOrWhiteSpace(_txtPhone.Text))
        {
            UiHelper.ShowError("Vui lòng nhập họ tên và số điện thoại hành khách.", this);
            return;
        }

        if (_chkShuttle.Checked && (string.IsNullOrWhiteSpace(_shuttleAddress) || !_shuttleLat.HasValue || !_shuttleLng.HasValue))
        {
            UiHelper.ShowError("Vui lòng chọn vị trí đón trung chuyển hợp lệ trên bản đồ.", this);
            return;
        }

        bool useVietQr = _cbPaymentMethod.SelectedIndex == 1;
        string paymentMethod = useVietQr ? PaymentMethods.VietQR : PaymentMethods.Cash;
        string loadingText = useVietQr ? "Đang tạo mã QR..." : "Đang tạo vé...";

        await UiHelper.RunButtonActionAsync(_btnCreate, loadingText, async () =>
        {
            string passengerName = _txtName.Text.Trim();
            string seatCodes = string.Join(", ", _selectedSeats.Select(s => s.SeatCode));

            var res = await ApiClient.PostAsync<CreateTicketResponseData>("api/admin/tickets", new CounterBookingRequest
            {
                TripId = trip.TripId,
                SeatIds = _selectedSeats.Select(s => s.SeatId).ToList(),
                PassengerName = passengerName,
                PassengerPhone = _txtPhone.Text.Trim(),
                PassengerEmail = string.IsNullOrWhiteSpace(_txtEmail.Text) ? null : _txtEmail.Text.Trim(),
                PickupPointId = pickup.Id,
                DropoffPointId = dropoff.Id,
                ShuttleAddress = _chkShuttle.Checked ? _shuttleAddress : null,
                ShuttleLat = _chkShuttle.Checked ? _shuttleLat : null,
                ShuttleLng = _chkShuttle.Checked ? _shuttleLng : null,
                PaymentMethod = paymentMethod
            });

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                await ReloadSeatsAsync();
                return;
            }

            var ticketCodes = string.Join(", ", res.Data.Tickets.Select(t => t.TicketCode));

            if (!useVietQr)
            {
                UiHelper.ShowInfo($"Xuất vé tại quầy (Tiền mặt) thành công!\r\nMã đơn: {res.Data.OrderCode}\r\nMã vé: {ticketCodes}", this);
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            var bookingData = new BookingResponseData
            {
                OrderId = res.Data.OrderId,
                OrderCode = res.Data.OrderCode,
                Status = TicketStatuses.PendingPayment,
                TotalAmount = res.Data.TotalAmount,
                Tickets = res.Data.Tickets,
                Payment = res.Data.Payment ?? new PaymentInfoDto
                {
                    Provider = "VietQR",
                    OrderId = res.Data.OrderCode
                }
            };

            using var qrForm = new frmPaymentQR(bookingData, null, seatCodes, passengerName);
            qrForm.ShowDialog(this);

            if (qrForm.PaymentCompleted)
            {
                UiHelper.ShowInfo($"Đã thanh toán & xuất vé thành công!\r\nMã đơn: {res.Data.OrderCode}\r\nMã vé: {ticketCodes}", this);
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            var cancelConfirm = MessageBox.Show(
                this,
                $"Đơn {res.Data.OrderCode} chưa được thanh toán.\r\nBạn có muốn hủy đơn này để nhả ghế {seatCodes} ngay không?\r\n(Chọn 'No' để giữ ghế chờ thanh toán trong 10 phút)",
                "Chưa hoàn tất thanh toán",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (cancelConfirm == DialogResult.Yes)
            {
                await ApiClient.PostAsync<PaymentStatusResponseData>($"api/bookings/orders/{res.Data.OrderId}/cancel", new { });
                await ReloadSeatsAsync();
            }
            else
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }, this);
    }

    private sealed record TripSelectItem(int TripId, string Display);
}

public class frmCounterBooking : formDatVeMoi
{
    public frmCounterBooking(int? presetTripId = null, int? presetSeatId = null) : base(presetTripId, presetSeatId) { }
}