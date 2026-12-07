using BusBooking.Client.Controls;
using BusBooking.Client.Theme;
using BusBooking.Shared.DTOs;

namespace BusBooking.Client.Forms.Admin.Dialogs;

public class frmAddStaff : Form
{
    private readonly ModernTextBox _txtFullName;
    private readonly ModernTextBox _txtEmail;
    private readonly ModernTextBox _txtPassword;
    private readonly ComboBox _cboRole;

    public CreateStaffRequest RequestData => new()
    {
        FullName = _txtFullName.Text.Trim(),
        Email = _txtEmail.Text.Trim(),
        Password = _txtPassword.Text,
        Role = _cboRole.SelectedItem?.ToString() ?? "Staff"
    };

    public frmAddStaff()
    {
        Text = "Thêm nhân viên";
        Size = new Size(420, 340);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CardSurface;
        Font = AppTheme.BodyFont;
        Padding = new Padding(20);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            BackColor = AppTheme.CardSurface
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _txtFullName = new ModernTextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
        _txtEmail = new ModernTextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
        _txtPassword = new ModernTextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), UseSystemPasswordChar = true };
        _cboRole = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 8, 0, 8)
        };
        _cboRole.Items.AddRange(new object[] { "Staff", "Support" });
        _cboRole.SelectedIndex = 0;

        layout.Controls.Add(new Label { Text = "Họ và tên:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        layout.Controls.Add(_txtFullName, 1, 0);
        layout.Controls.Add(new Label { Text = "Email:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        layout.Controls.Add(_txtEmail, 1, 1);
        layout.Controls.Add(new Label { Text = "Mật khẩu:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        layout.Controls.Add(_txtPassword, 1, 2);
        layout.Controls.Add(new Label { Text = "Vai trò:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        layout.Controls.Add(_cboRole, 1, 3);

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 44,
            BackColor = AppTheme.CardSurface
        };

        var btnSave = new ModernButton
        {
            Text = "Lưu",
            FillColor = AppTheme.Primary,
            HoverColor = AppTheme.PrimaryHover,
            ForeColor = Color.White,
            Size = new Size(96, 36),
            DialogResult = DialogResult.OK
        };
        var btnCancel = new ModernButton
        {
            Text = "Hủy",
            FillColor = AppTheme.PrimarySoft,
            HoverColor = Color.FromArgb(219, 234, 254),
            ForeColor = AppTheme.Primary,
            Size = new Size(96, 36),
            Margin = new Padding(0, 0, 8, 0),
            DialogResult = DialogResult.Cancel
        };

        btnPanel.Controls.Add(btnSave);
        btnPanel.Controls.Add(btnCancel);

        Controls.Add(layout);
        Controls.Add(btnPanel);
        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }
}

