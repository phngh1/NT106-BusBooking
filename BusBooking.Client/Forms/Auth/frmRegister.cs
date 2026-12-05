using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;
namespace BusBooking.Client.Forms.Auth;

public class frmRegister : Form
{
    private readonly ModernTextBox _txtFullName;
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtPassword;
    private readonly ModernTextBox _txtOtp;
    private readonly ModernButton _btnSendOtp;
    private readonly ModernButton _btnComplete;
    private readonly Label _lblStepInfo;
    private string? _tempToken; // them mot bien luu token tranh trg hop mat mang khi xac nhan OTP

    public frmRegister()
    {
        Text = "Đăng ký tài khoản mới";
        Size = new Size(520, 560);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(24);
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 14);

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder
        };
        _lblStepInfo = new Label
        {
            Text = "Bước 1: Điền thông tin và bấm Gửi mã xác thực OTP.",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(26, 54)
        };
        var lblTitle = new Label
        {
            Text = "Tạo tài khoản hành khách",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(26, 22)
        };

        var lblName = UiHelper.CreateFieldLabel("HỌ VÀ TÊN", 26, 88);
        _txtFullName = new ModernTextBox
        {
            Location = new Point(26, 110),
            Size = new Size(400, 40),
            Icon = IconChar.User,
            PlaceholderText = "Nguyễn Văn A"
        };
        var lblEmail = UiHelper.CreateFieldLabel("EMAIL ĐĂNG KÝ", 26, 160);
        _txtEmail = new ModernTextBox
        {
            Location = new Point(26, 182),
            Size = new Size(400, 40),
            Icon = IconChar.IdCard,
            PlaceholderText = "email@example.com"
        };

        var lblPass = UiHelper.CreateFieldLabel("MẬT KHẨU (TỐI THIỂU 6 KÝ TỰ)", 26, 232);
        _txtPassword = new ModernTextBox
        {
            Location = new Point(26, 254),
            Size = new Size(400, 40),
            Icon = IconChar.Lock,
            PlaceholderText = "Nhập mật khẩu...",
            UseSystemPasswordChar = true
        };

        _btnSendOtp = new ModernButton
        {
            Text = "Gửi mã xác thực OTP",
            Icon = IconChar.PaperPlane,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(26, 308),
            Size = new Size(400, 40)
        };
        _btnSendOtp.Click += async (_, _) => await SendOtpAsync();
        var lblOtp = UiHelper.CreateFieldLabel("MÃ XÁC THỰC 6 SỐ (OTP)", 26, 362);
        _txtOtp = new ModernTextBox
        {
            Location = new Point(26, 384),
            Size = new Size(130, 42),
            Icon = IconChar.Key,
            PlaceholderText = "123456"
        };

        _btnComplete = new ModernButton
        {
            Text = "Xác nhận & Đăng ký",
            Icon = IconChar.Check,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(176, 384),
            Size = new Size(250, 42),
            Enabled = false
        };
        _btnComplete.Click += async (_, _) => await CompleteRegisterAsync();
        card.Controls.AddRange(new Control[]
        {
            lblTitle, _lblStepInfo,
            lblName, _txtFullName,
            lblEmail, _txtEmail,
            lblPass, _txtPassword,
            _btnSendOtp,
            lblOtp, _txtOtp, _btnComplete
        });

        Controls.Add(card);
    }
    // Ham sendOTP
    private async Task SendOtpAsync()
    {
        string fullName = _txtFullName.Text.Trim();
        string email = _txtEmail.Text.Trim();
        string password = _txtPassword.Text;

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
        {
            UiHelper.ShowError("Vui lòng nhập đầy đủ họ tên và email.", this);
            return;
        }

        if (password.Length < 6)
        {
            UiHelper.ShowError("Mật khẩu phải có ít nhất 6 ký tự.", this);
            _txtPassword.FocusInput();
            return;
        }

        await UiHelper.RunButtonActionAsync(_btnSendOtp, "Đang gửi OTP...", async () =>
        {
            var req = new RegisterRequestCodeRequest
            {
                FullName = fullName,
                Email = email,
                Password = password
            };

            var res = await ApiClient.PostAsync<RequestCodeResponseData>("api/auth/register/request-code", req);
            if (!res.Success)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            _tempToken = null;
            _btnComplete.Enabled = true;
            _lblStepInfo.Text = $"Bước 2: Nhập mã OTP đã gửi tới {email} (hiệu lực 5 phút).";
            _lblStepInfo.ForeColor = AppTheme.PrimaryDark;
            _txtOtp.FocusInput();
            UiHelper.ShowInfo(res.Message, this);
        }, this);
    }
    // Ham hoan tat dang ky
    private async Task CompleteRegisterAsync()
    {
        string fullName = _txtFullName.Text.Trim();
        string email = _txtEmail.Text.Trim();
        string password = _txtPassword.Text;
        string otp = _txtOtp.Text.Trim();

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || password.Length < 6)
        {
            UiHelper.ShowError("Thông tin họ tên, email hoặc mật khẩu (tối thiểu 6 ký tự) chưa hợp lệ.", this);
            return;
        }

        if (otp.Length != 6)
        {
            UiHelper.ShowError("Vui lòng nhập đủ 6 chữ số mã OTP.", this);
            _txtOtp.FocusInput();
            return;
        }

        await UiHelper.RunButtonActionAsync(_btnComplete, "Đang đăng ký...", async () =>
        {
            // Bước 1: Xác thực OTP để lấy TempToken (nếu chưa có)
            if (string.IsNullOrWhiteSpace(_tempToken))
            {
                var verifyRes = await ApiClient.PostAsync<VerifyCodeResponseData>(
                    "api/auth/register/verify-code",
                    new VerifyCodeRequest { Email = email, Code = otp });

                if (!verifyRes.Success || verifyRes.Data == null)
                {
                    UiHelper.ShowError(verifyRes.Message, this);
                    return;
                }

                _tempToken = verifyRes.Data.TempToken;
            }

            // Bước 2: Gửi TempToken để hoàn tất tạo tài khoản
            var completeRes = await ApiClient.PostAsync<CompleteRegisterResponseData>(
                "api/auth/register/complete",
                new CompleteRegisterRequest
                {
                    TempToken = _tempToken,
                    FullName = fullName,
                    Password = password
                });

            if (!completeRes.Success)
            {
                UiHelper.ShowError(completeRes.Message, this);
                return;
            }

            UiHelper.ShowInfo("Đăng ký tài khoản thành công! Bạn có thể đăng nhập ngay.", this);
            DialogResult = DialogResult.OK;
            Close();
        }, this);
    }

}
