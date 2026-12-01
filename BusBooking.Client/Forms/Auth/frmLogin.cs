using System.Drawing.Drawing2D;
using BusBooking.Client.Controls;
using BusBooking.Client.Helpers;
using BusBooking.Client.Services;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;
using FontAwesome.Sharp;

namespace BusBooking.Client.Forms.Auth;

public class frmLogin : Form
{
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtPassword;
    private readonly ModernTextBox _txtServerUrl;
    private readonly ModernButton _btnLogin;
    private readonly Label _lblError;

    public frmLogin()
    {
        Text = "BusBooking";
        Size = new Size(940, 590);
        MinimumSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = AppTheme.CanvasBg;
        Font = AppTheme.BodyFont;
        DoubleBuffered = true;
        FormRoundingHelper.Apply(this, 16);

        // Cột trái: Brand Hero Gradient (#0B4F6C -> #1D4ED8)
        var pnlHero = new GradientHeroPanel
        {
            Dock = DockStyle.Left,
            Width = 390,
            Padding = new Padding(34, 42, 34, 30)
        };

        var logoWrap = new RoundedCardPanel
        {
            Size = new Size(54, 54),
            CornerRadius = 14,
            SurfaceColor = Color.FromArgb(49, 46, 129),
            BorderColor = Color.FromArgb(99, 102, 241),
            BorderThickness = 1,
            Location = new Point(34, 42),
            Padding = new Padding(6)
        };
        logoWrap.Controls.Add(new IconPictureBox
        {
            Dock = DockStyle.Fill,
            IconChar = IconChar.Bus,
            IconSize = 25,
            IconColor = Color.FromArgb(199, 210, 254),
            BackColor = Color.Transparent,
            SizeMode = PictureBoxSizeMode.CenterImage
        });

        var lblBrand = new Label
        {
            Text = "BusBooking",
            Font = new Font("Segoe UI", 22f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(100, 46)
        };

        var lblTag = new Label
        {
            Text = "Nền tảng đặt vé xe khách & điều hành thông minh",
            Font = AppTheme.BodyFont,
            ForeColor = Color.FromArgb(199, 210, 254),
            BackColor = Color.Transparent,
            UseMnemonic = false,
            Location = new Point(34, 114),
            Size = new Size(330, 46)
        };


        pnlHero.Controls.AddRange(new Control[]
        {
            logoWrap, lblBrand, lblTag,
        });


        // Cột phải: Card đăng nhập trắng bo góc 12px
        var pnlRight = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CanvasBg,
            Padding = new Padding(44, 34, 44, 34)
        };

        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            SurfaceColor = AppTheme.CardSurface,
            BorderColor = AppTheme.CardBorder,
            Padding = new Padding(30)
        };

        var lblTitle = new Label
        {
            Text = "Chào mừng trở lại",
            Font = AppTheme.TitleFont,
            ForeColor = AppTheme.TextPrimary,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(32, 28)
        };

        var lblEmail = UiHelper.CreateFieldLabel("EMAIL", 34, 104);
        _txtEmail = new ModernTextBox
        {
            Location = new Point(34, 126),
            Size = new Size(392, 42),
            Icon = IconChar.User,
            PlaceholderText = "vd: nguyenvana@gmail.com"
        };

        var lblPass = UiHelper.CreateFieldLabel("MẬT KHẨU", 34, 182);
        _txtPassword = new ModernTextBox
        {
            Location = new Point(34, 204),
            Size = new Size(392, 42),
            Icon = IconChar.Lock,
            PlaceholderText = "Nhập mật khẩu...",
            UseSystemPasswordChar = true
        };

        _txtServerUrl = new ModernTextBox
        {
            Text = ApiClient.BaseUrl,
            Visible = false
        };

        _lblError = new Label
        {
            Text = string.Empty,
            Font = AppTheme.CaptionBoldFont,
            ForeColor = AppTheme.DangerFg,
            BackColor = AppTheme.CardSurface,
            Location = new Point(34, 268),
            Size = new Size(392, 24),
            Visible = false
        };

        _btnLogin = new ModernButton
        {
            Text = "Đăng nhập",
            Icon = IconChar.Key,
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            Location = new Point(34, 300),
            Size = new Size(392, 46)
        };

        _btnLogin.Click += async (_, _) =>
        {
            _lblError.Visible = false;

            var email = _txtEmail.Text.Trim();
            var password = _txtPassword.Text;
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                _lblError.Text = "Vui lòng nhập email và mật khẩu.";
                _lblError.Visible = true;
                return;
            }

            if (!string.IsNullOrWhiteSpace(_txtServerUrl.Text))
                ApiClient.BaseUrl = _txtServerUrl.Text.Trim();

            _btnLogin.Enabled = false;
            try
            {
                var res = await ApiClient.PostAsync<LoginResponseData>(
                    "api/auth/login",
                    new LoginRequest { Email = email, Password = password });

                if (res.Success && res.Data != null)
                {
                    SessionManager.Login(res.Data);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    _lblError.Text = res.Message;
                    _lblError.Visible = true;
                }
            }
            finally
            {
                _btnLogin.Enabled = true;
            }
        };



        var lnkForgot = new LinkLabel
        {
            Text = "Quên mật khẩu?",
            Font = AppTheme.CaptionBoldFont,
            LinkColor = AppTheme.Primary,
            ActiveLinkColor = AppTheme.PrimaryHover,
            BackColor = AppTheme.CardSurface,
            AutoSize = true,
            Location = new Point(34, 362)
        };
        lnkForgot.Click += (_, _) =>
        {
            using var frm = new frmForgotPassword();
            frm.ShowDialog(this);
        };

        var btnRegister = new ModernButton
        {
            Text = "Tạo tài khoản mới",
            Icon = IconChar.UserPlus,
            FillColor = AppTheme.AccentSoft,
            HoverColor = Color.FromArgb(255, 237, 213),
            ForeColor = AppTheme.AccentHover,
            BorderColor = AppTheme.Accent,
            BorderWidth = 1,
            Location = new Point(236, 354),
            Size = new Size(190, 38)
        };
        btnRegister.Click += (_, _) =>
        {
            using var frm = new frmRegister();
            frm.ShowDialog(this);
        };

        card.Controls.AddRange(new Control[]
        {
            lblTitle,
            lblEmail, _txtEmail,
            lblPass, _txtPassword,
            _lblError, _btnLogin,
            lnkForgot, btnRegister
        });

        pnlRight.Controls.Add(card);
        Controls.Add(pnlRight);
        Controls.Add(pnlHero);
    }

    private sealed class GradientHeroPanel : DoubleBufferedPanel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using var brush = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(11, 15, 25),    // Obsidian Slate 950
                Color.FromArgb(30, 27, 75),    // Indigo 950
                LinearGradientMode.ForwardDiagonal);
            e.Graphics.FillRectangle(brush, ClientRectangle);

            // Subtle decorative radial glow in top right
            using var path = new GraphicsPath();
            path.AddEllipse(Width - 140, -40, 240, 240);
            using var pgb = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(40, 99, 102, 241),
                SurroundColors = new[] { Color.Transparent }
            };
            e.Graphics.FillPath(pgb, path);

            // Subtle vertical border separator on right edge
            using var pen = new Pen(Color.FromArgb(30, 41, 59));
            e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }
}
