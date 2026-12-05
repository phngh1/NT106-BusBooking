using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;
using System.Runtime.CompilerServices;

namespace BusBooking.Client.Forms.Auth;

/// <summary>
/// Form Quên mật khẩu: Nhập Email -> Xác nhận OTP 6 số -> Chuyển sang frmDatMatKhauMoi.
/// </summary>
public class frmForgotPassword : Form
{
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtOtp;
    private readonly ModernButton _btnSendOtp;
    private readonly ModernButton _btnVerifyOtp;
    private readonly Label _lblInfo;

    public frmForgotPassword()
    {
        Text = "Quên mật khẩu";
        Size = new Size(490, 415);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        Padding = new Padding(22);
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 14);

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder
        };

        card.Controls.Add(new Label
        {
            Text = "Khôi phục mật khẩu",
            Font = AppTheme.SectionFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(26, 20)
        });

        card.Controls.Add(UiHelper.CreateFieldLabel("EMAIL TÀI KHOẢN", 26, 88));
        _txtEmail = new ModernTextBox
        {
            Location = new Point(26, 110),
            Size = new Size(374, 42),
            Icon = IconChar.User,
            PlaceholderText = "email@example.com"
        };

        _btnSendOtp = new ModernButton
        {
            Text = "Gửi mã OTP",
            Icon = IconChar.PaperPlane,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(26, 164),
            Size = new Size(374, 40)
        };
        _btnSendOtp.Click += async (_, _) => await SendOtpAsync();
        card.Controls.Add(UiHelper.CreateFieldLabel("MÃ XÁC THỰC OTP (6 SỐ)", 26, 222));
        _txtOtp = new ModernTextBox
        {
            Location = new Point(26, 244),
            Size = new Size(168, 42),
            Icon = IconChar.Key,
            PlaceholderText = "123456"
        };

        _btnVerifyOtp = new ModernButton
        {
            Text = "Xác nhận OTP",
            Icon = IconChar.Check,
            FillColor = AppTheme.Accent,
            HoverColor = AppTheme.AccentHover,
            Location = new Point(206, 244),
            Size = new Size(194, 42),
            Enabled = false
        };
        _btnVerifyOtp.Click += async (_, _) => await VerifyOtpAsync();
        _lblInfo = new Label
        {
            Text = "Nhập email đã đăng ký để nhận mã xác thực OTP.",
            Font = AppTheme.CaptionFont,
            ForeColor = AppTheme.TextSecondary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(26, 52)
        };
        card.Controls.AddRange(new Control[]
        {
            _lblInfo, _txtEmail, _btnSendOtp, _txtOtp, _btnVerifyOtp
        });

        Controls.Add(card);
    }
    // Ham gui Send OTP
    private async Task SendOtpAsync()
    {
        string email = _txtEmail.Text.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            UiHelper.ShowError("Vui lòng nhập email tài khoản.", this);
            _txtEmail.FocusInput();
            return;
        }

        await UiHelper.RunButtonActionAsync(_btnSendOtp, "Đang gửi OTP...", async () =>
        {
            var res = await ApiClient.PostAsync<RequestCodeResponseData>(
                "api/auth/forgot-password/request-code",
                new ForgotPasswordRequestCodeRequest { Email = email });

            if (!res.Success)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            _btnVerifyOtp.Enabled = true;
            _lblInfo.Text = $"Đã gửi OTP tới {email} (hiệu lực 5 phút).";
            _lblInfo.ForeColor = AppTheme.PrimaryDark;
            _txtOtp.FocusInput();
            UiHelper.ShowInfo(res.Message, this);
        }, this);
    }
    private async Task VerifyOtpAsync()
    { 
        string email = _txtEmail.Text.Trim();
        string otp = _txtOtp.Text.Trim();

        if (string.IsNullOrWhiteSpace(email))
        {
            UiHelper.ShowError("Vui lòng nhập email tài khoản.", this);
            return;
        }

        if (otp.Length != 6)
        {
            UiHelper.ShowError("Vui lòng nhập đủ 6 chữ số mã OTP.", this);
            _txtOtp.FocusInput();
            return;
        }

        await UiHelper.RunButtonActionAsync(_btnVerifyOtp, "Đang xác nhận...", async () =>
        {
            var res = await ApiClient.PostAsync<VerifyCodeResponseData>(
                "api/auth/forgot-password/verify-code",
                new VerifyCodeRequest { Email = email, Code = otp });

            if (!res.Success || res.Data == null)
            {
                UiHelper.ShowError(res.Message, this);
                return;
            }

            Hide();
            using var frmReset = new frmDatMatKhauMoi(email, res.Data.TempToken);
            var result = frmReset.ShowDialog(this);
            if (result == DialogResult.OK)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                Show();
            }
        }, this);
    }
}
