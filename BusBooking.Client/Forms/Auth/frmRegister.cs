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
}
