using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Admin.Dialogs;

/// <summary>
/// Tạo chuyến xe hàng loạt theo lịch cố định (lặp theo ngày hoặc các thứ trong tuần).
/// </summary>
public class frmBatchTripCreator : Form
{
    private readonly ComboBox _cbRoute;
    private readonly ComboBox _cbVehicle;
    private readonly ComboBox _cbDriver;
    private readonly ComboBox _cbAssistant;
    private readonly DateTimePicker _dtpStart;
    private readonly DateTimePicker _dtpEnd;
    private readonly CheckBox[] _dayChecks;
    private readonly ModernTextBox _txtTimes;
    private readonly ModernTextBox _txtPrice;
    private readonly ModernTextBox _txtSurcharge;
    private readonly ModernButton _btnCreate;

    public frmBatchTripCreator()
    {
        Text = "Tạo lịch chuyến xe hàng loạt";
        Size = new Size(560, 620);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(14),
            CornerRadius = 12,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(22)
        };

        card.Controls.Add(new Label
        {
            Text = "Tạo chuyến xe lặp theo lịch cố định",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.PrimaryDark,
            BackColor = AppTheme.CardSurface,
            Location = new Point(22, 16),
            AutoSize = true
        });

        int y = 54;
        card.Controls.Add(UiHelper.CreateFieldLabel("TUYẾN XE", 22, y));
        _cbRoute = UiHelper.CreateStyledComboBox(22, y + 20, 480);

        y += 62;
        card.Controls.Add(UiHelper.CreateFieldLabel("PHƯƠNG TIỆN (XE)", 22, y));
        _cbVehicle = UiHelper.CreateStyledComboBox(22, y + 20, 232);
        card.Controls.Add(UiHelper.CreateFieldLabel("TÀI XẾ", 270, y));
        _cbDriver = UiHelper.CreateStyledComboBox(270, y + 20, 232);

        y += 62;
        card.Controls.Add(UiHelper.CreateFieldLabel("PHỤ XE (TÙY CHỌN)", 22, y));
        _cbAssistant = UiHelper.CreateStyledComboBox(22, y + 20, 480);

        y += 62;
        card.Controls.Add(UiHelper.CreateFieldLabel("TỪ NGÀY", 22, y));
        _dtpStart = new DateTimePicker
        {
            Location = new Point(22, y + 20),
            Size = new Size(232, 34),
            Format = DateTimePickerFormat.Short,
            Font = AppTheme.BodyFont,
            Value = DateTime.Today.AddDays(1)
        };
        card.Controls.Add(UiHelper.CreateFieldLabel("ĐẾN NGÀY", 270, y));
        _dtpEnd = new DateTimePicker
        {
            Location = new Point(270, y + 20),
            Size = new Size(232, 34),
            Format = DateTimePickerFormat.Short,
            Font = AppTheme.BodyFont,
            Value = DateTime.Today.AddDays(7)
        };

        y += 62;
        card.Controls.Add(UiHelper.CreateFieldLabel("LẶP VÀO CÁC THỨ TRONG TUẦN", 22, y));
        var dayPanel = new FlowLayoutPanel
        {
            Location = new Point(22, y + 20),
            Size = new Size(480, 32),
            BackColor = AppTheme.CardSurface
        };
        var dayDefs = new (string Label, int Value)[]
        {
            ("T2", 1), ("T3", 2), ("T4", 3), ("T5", 4), ("T6", 5), ("T7", 6), ("CN", 0)
        };
        _dayChecks = dayDefs.Select(d => new CheckBox
        {
            Text = d.Label,
            Tag = d.Value,
            Checked = true,
            AutoSize = true,
            Margin = new Padding(0, 4, 12, 0),
            Font = AppTheme.BodyFont
        }).ToArray();
        dayPanel.Controls.AddRange(_dayChecks);

        y += 58;
        card.Controls.Add(UiHelper.CreateFieldLabel("KHUNG GIỜ KHỞI HÀNH (PHÂN CÁCH BỞI DẤU PHẨY, VD: 07:00, 14:00, 21:00)", 22, y));
        _txtTimes = new ModernTextBox
        {
            Location = new Point(22, y + 20),
            Size = new Size(480, 38),
            Text = "07:00, 14:00, 21:00"
        };

        y += 64;
        card.Controls.Add(UiHelper.CreateFieldLabel("GIÁ VÉ CƠ BẢN (VNĐ)", 22, y));
        _txtPrice = new ModernTextBox { Location = new Point(22, y + 20), Size = new Size(232, 38), Text = "280000" };
        card.Controls.Add(UiHelper.CreateFieldLabel("PHỤ THU (VNĐ)", 270, y));
        _txtSurcharge = new ModernTextBox { Location = new Point(270, y + 20), Size = new Size(232, 38), Text = "0" };

        y += 72;
        _btnCreate = new ModernButton
        {
            Text = "Tạo chuyến hàng loạt",
            Icon = IconChar.CalendarPlus,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(22, y),
            Size = new Size(480, 42)
        };
        _btnCreate.Click += async (_, _) => await CreateBatchAsync();

        card.Controls.AddRange(new Control[]
        {
            _cbRoute, _cbVehicle, _cbDriver, _cbAssistant,
            _dtpStart, _dtpEnd, dayPanel, _txtTimes,
            _txtPrice, _txtSurcharge, _btnCreate
        });
        Controls.Add(card);

        Load += async (_, _) => await LoadOptionsAsync();
    }

    private async Task LoadOptionsAsync()
    {
        var optRes = await ApiClient.GetAsync<TripFormOptionsDto>("api/admin/trips/form-options");
        if (!optRes.Success || optRes.Data == null)
        {
            UiHelper.ShowError(optRes.Message, this);
            return;
        }

        _cbRoute.DisplayMember = nameof(OptionItemDto.Name);
        _cbRoute.ValueMember = nameof(OptionItemDto.Id);
        _cbRoute.DataSource = optRes.Data.Routes;

        _cbVehicle.DisplayMember = nameof(VehicleOptionDto.LicensePlate);
        _cbVehicle.ValueMember = nameof(VehicleOptionDto.Id);
        _cbVehicle.DataSource = optRes.Data.Vehicles;

        _cbDriver.DisplayMember = nameof(StaffOptionDto.FullName);
        _cbDriver.ValueMember = nameof(StaffOptionDto.Id);
        _cbDriver.DataSource = optRes.Data.Drivers;

        var assistants = new List<StaffOptionDto> { new() { Id = 0, FullName = "-- Không chọn --" } };
        assistants.AddRange(optRes.Data.Assistants);
        _cbAssistant.DisplayMember = nameof(StaffOptionDto.FullName);
        _cbAssistant.ValueMember = nameof(StaffOptionDto.Id);
        _cbAssistant.DataSource = assistants;
    }

    private async Task CreateBatchAsync()
    {
        if (_cbRoute.SelectedValue is not int routeId ||
            _cbVehicle.SelectedValue is not int vehicleId ||
            _cbDriver.SelectedValue is not int driverId)
        {
            UiHelper.ShowError("Vui lòng chọn đầy đủ Tuyến, Xe và Tài xế.", this);
            return;
        }

        var selectedDays = _dayChecks
            .Where(c => c.Checked && c.Tag is int)
            .Select(c => (int)c.Tag!)
            .ToList();

        if (selectedDays.Count == 0)
        {
            UiHelper.ShowError("Vui lòng chọn ít nhất 1 thứ trong tuần.", this);
            return;
        }

        var times = _txtTimes.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        if (times.Count == 0)
        {
            UiHelper.ShowError("Vui lòng nhập ít nhất 1 khung giờ (vd: 07:00, 14:00).", this);
            return;
        }

        if (!decimal.TryParse(_txtPrice.Text.Trim(), out decimal price) || price <= 0 ||
            !decimal.TryParse(_txtSurcharge.Text.Trim(), out decimal surcharge) || surcharge < 0)
        {
            UiHelper.ShowError("Giá vé hoặc phụ thu không hợp lệ.", this);
            return;
        }

        int? assistantId = (_cbAssistant.SelectedValue is int a && a > 0) ? a : null;

        await UiHelper.RunButtonActionAsync(_btnCreate, "Đang tạo lịch...", async () =>
        {
            var res = await ApiClient.PostAsync<BatchCreateTripsResponseData>("api/admin/trips/batch", new BatchCreateTripsRequest
            {
                RouteId = routeId,
                VehicleId = vehicleId,
                DriverId = driverId,
                AssistantId = assistantId,
                StartDate = _dtpStart.Value.Date,
                EndDate = _dtpEnd.Value.Date,
                DaysOfWeek = selectedDays,
                DepartureTimes = times,
                Price = price,
                Surcharge = surcharge
            });

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Đã tạo thành công {res.Data.CreatedCount} chuyến xe.");
            if (res.Data.CreatedTrips.Count > 0)
            {
                var codes = string.Join(", ", res.Data.CreatedTrips.Take(10).Select(t => t.TripCode));
                if (res.Data.CreatedTrips.Count > 10) codes += ", ...";
                sb.AppendLine($"Mã chuyến: {codes}");
            }
            if (res.Data.SkippedCount > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"Bỏ qua {res.Data.SkippedCount} khung giờ trùng lịch / quá khứ:");
                foreach (var reason in res.Data.SkippedReasons.Take(6))
                    sb.AppendLine($"- {reason}");
            }

            UiHelper.ShowInfo(sb.ToString(), this);
            if (res.Data.CreatedCount > 0)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }, this);
    }
}
