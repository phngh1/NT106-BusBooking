using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Customer;

/// <summary>
/// Hộp thoại bản đồ cho phép khách hàng tìm địa chỉ hoặc click ghim vị trí đón trung chuyển,
/// tự động kiểm tra bán kính trung chuyển hợp lệ từ điểm đón của tuyến.
/// </summary>
public class frmShuttleMapDialog : Form
{
    private readonly RoutePointDto _pickupPoint;
    private readonly OsmMapControl _map;
    private readonly ModernTextBox _txtSearch;
    private readonly ComboBox _cbSuggestions;
    private readonly ModernTextBox _txtAddress;
    private readonly Label _lblStatus;
    private readonly ModernButton _btnConfirm;

    private double? _selectedLat;
    private double? _selectedLng;
    private double? _distanceKm;
    private bool _isSupported;

    public string SelectedAddress => _txtAddress.Text.Trim();
    public double? SelectedLat => _selectedLat;
    public double? SelectedLng => _selectedLng;
    public double? DistanceKm => _distanceKm;

    public frmShuttleMapDialog(RoutePointDto pickupPoint, string? initialAddress = null, double? initialLat = null, double? initialLng = null)
    {
        _pickupPoint = pickupPoint;

        Text = $"Chọn vị trí đón trung chuyển - {pickupPoint.Name}";
        Size = new Size(880, 680);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;

        // Top search bar
        var topPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 100,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(16, 12, 16, 10)
        };

        topPanel.Controls.Add(UiHelper.CreateFieldLabel("TÌM ĐỊA CHỈ TRUNG CHUYỂN HOẶC CLICK TRỰC TIẾP TRÊN BẢN ĐỒ (VÒNG TRÒN XANH = BÁN KÍNH HỖ TRỢ)", 16, 10));

        _txtSearch = new ModernTextBox
        {
            Location = new Point(16, 30),
            Size = new Size(340, 36),
            Icon = IconChar.Search,
            PlaceholderText = "Nhập số nhà, tên đường, phường/quận..."
        };

        var btnSearch = new ModernButton
        {
            Text = "Tìm vị trí",
            Icon = IconChar.SearchLocation,
            IconSize = 13,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(366, 30),
            Size = new Size(124, 36)
        };
        btnSearch.Click += async (_, _) => await SearchAddressAsync();

        _cbSuggestions = UiHelper.CreateStyledComboBox(500, 31, 344);
        _cbSuggestions.DisplayMember = nameof(GeocodeResultDto.DisplayName);
        _cbSuggestions.SelectedIndexChanged += async (_, _) =>
        {
            if (_cbSuggestions.SelectedItem is GeocodeResultDto item)
            {
                _txtAddress.Text = item.DisplayName;
                _map!.SetPin(item.Latitude, item.Longitude, centerMap: true);
                await CheckRadiusAsync(item.Latitude, item.Longitude);
            }
        };

        var lblHint = new Label
        {
            Text = "Kéo chuột để di chuyển bản đồ • Cuộn chuột để phóng to/thu nhỏ • Click chuột trái để ghim vị trí đón",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextMuted,
            Location = new Point(16, 74),
            AutoSize = true
        };

        topPanel.Controls.AddRange(new Control[] { _txtSearch, btnSearch, _cbSuggestions, lblHint });

        // Bottom confirmation panel
        var bottomPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Bottom,
            Height = 128,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(16, 10, 16, 12)
        };

        bottomPanel.Controls.Add(UiHelper.CreateFieldLabel("ĐỊA CHỈ ĐÓN CHI TIẾT (CÓ THỂ BỔ SUNG SỐ NHÀ / HẺM)", 16, 10));
        _txtAddress = new ModernTextBox
        {
            Location = new Point(16, 30),
            Size = new Size(570, 36),
            Icon = IconChar.MapMarkerAlt,
            Text = initialAddress ?? string.Empty
        };

        _lblStatus = new Label
        {
            Text = "Hãy click chọn vị trí trên bản đồ hoặc tìm địa chỉ ở trên để kiểm tra bán kính trung chuyển.",
            Font = AppTheme.BodyBoldFont,
            ForeColor = AppTheme.TextMuted,
            Location = new Point(16, 76),
            Size = new Size(570, 38)
        };

        _btnConfirm = new ModernButton
        {
            Text = "Xác nhận vị trí",
            Icon = IconChar.Check,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(604, 30),
            Size = new Size(242, 42),
            Enabled = false
        };
        _btnConfirm.Click += (_, _) =>
        {
            if (!_isSupported || !_selectedLat.HasValue || !_selectedLng.HasValue)
                return;
            if (string.IsNullOrWhiteSpace(_txtAddress.Text))
            {
                UiHelper.ShowError("Vui lòng nhập địa chỉ đón chi tiết.", this);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancel = new ModernButton
        {
            Text = "Đóng",
            FillColor = AppTheme.SubtleBg,
            ForeColor = AppTheme.TextSecondary,
            HoverColor = AppTheme.CardBorder,
            Location = new Point(746, 80),
            Size = new Size(100, 34),
            DialogResult = DialogResult.Cancel
        };

        bottomPanel.Controls.AddRange(new Control[] { _txtAddress, _lblStatus, _btnConfirm, btnCancel });

        // Map host
        var mapHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        _map = new OsmMapControl { Dock = DockStyle.Fill };
        _map.LocationPicked += async (_, coords) =>
        {
            if (string.IsNullOrWhiteSpace(_txtAddress.Text))
                _txtAddress.Text = $"Vị trí ghim ({coords.Lat:0.0000}, {coords.Lng:0.0000})";
            await CheckRadiusAsync(coords.Lat, coords.Lng);
        };

        var btnZoomIn = new Button
        {
            Text = "+",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            Size = new Size(34, 34),
            Location = new Point(22, 22),
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnZoomIn.Click += (_, _) => _map.ZoomIn();

        var btnZoomOut = new Button
        {
            Text = "−",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            Size = new Size(34, 34),
            Location = new Point(22, 60),
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnZoomOut.Click += (_, _) => _map.ZoomOut();

        mapHost.Controls.Add(_map);
        mapHost.Controls.Add(btnZoomIn);
        mapHost.Controls.Add(btnZoomOut);
        btnZoomIn.BringToFront();
        btnZoomOut.BringToFront();

        Controls.Add(mapHost);
        Controls.Add(topPanel);
        Controls.Add(bottomPanel);

        Load += async (_, _) =>
        {
            double anchorLat = pickupPoint.Latitude ?? 10.8012;
            double anchorLng = pickupPoint.Longitude ?? 106.7116;
            _map.SetAnchor(anchorLat, anchorLng, pickupPoint.Name, 15.0);

            if (initialLat.HasValue && initialLng.HasValue)
            {
                _map.SetPin(initialLat.Value, initialLng.Value, centerMap: true);
                await CheckRadiusAsync(initialLat.Value, initialLng.Value);
            }
        };
    }

    private async Task SearchAddressAsync()
    {
        string q = _txtSearch.Text.Trim();
        if (q.Length < 2)
        {
            UiHelper.ShowError("Vui lòng nhập ít nhất 2 ký tự để tìm kiếm.", this);
            return;
        }

        var res = await ApiClient.GetAsync<List<GeocodeResultDto>>($"api/locations/geocode?query={Uri.EscapeDataString(q)}");
        if (!res.Success || res.Data == null || res.Data.Count == 0)
        {
            UiHelper.ShowError("Không tìm thấy địa chỉ phù hợp. Bạn có thể click trực tiếp trên bản đồ để ghim vị trí.", this);
            return;
        }

        _cbSuggestions.DataSource = res.Data;
        _cbSuggestions.SelectedIndex = 0;
    }

    private async Task CheckRadiusAsync(double lat, double lng)
    {
        _selectedLat = lat;
        _selectedLng = lng;
        _lblStatus.Text = "Đang kiểm tra bán kính trung chuyển...";
        _lblStatus.ForeColor = AppTheme.TextMuted;
        _btnConfirm.Enabled = false;

        var res = await ApiClient.PostAsync<ShuttleCheckResponseData>("api/locations/check-shuttle", new ShuttleCheckRequest
        {
            PickupPointId = _pickupPoint.Id,
            Latitude = lat,
            Longitude = lng,
            Address = _txtAddress.Text.Trim()
        });

        if (!res.Success || res.Data == null)
        {
            _isSupported = false;
            _map.IsPinValid = false;
            _map.Invalidate();
            _lblStatus.Text = res.Message;
            _lblStatus.ForeColor = AppTheme.DangerFg;
            return;
        }

        _isSupported = res.Data.IsSupported;
        _distanceKm = res.Data.DistanceKm;
        _map.RadiusKm = res.Data.MaxRadiusKm;
        _map.IsPinValid = _isSupported;
        _map.Invalidate();

        _lblStatus.Text = res.Data.Message;
        _lblStatus.ForeColor = _isSupported ? AppTheme.SuccessFg : AppTheme.DangerFg;
        _btnConfirm.Enabled = _isSupported;
    }
}
