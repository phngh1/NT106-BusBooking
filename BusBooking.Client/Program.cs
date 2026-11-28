using BusBooking.Client.Forms.Admin;
using BusBooking.Client.Forms.Admin.Views;
using BusBooking.Client.Forms.Auth;
using BusBooking.Client.Forms.Customer;
using BusBooking.Client.Services;
using BusBooking.Shared.Enums;

namespace BusBooking.Client;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ApplicationConfiguration.Initialize();

        while (true)
        {
            SessionManager.Logout();

            using var loginForm = new frmLogin();

            if (loginForm.ShowDialog() != DialogResult.OK || !SessionManager.IsLoggedIn)
            {
                break;
            }

            Form mainForm;
            if (SessionManager.CurrentUser?.Role == null)
            {
                continue;
            }
            else if (SessionManager.CurrentUser.Role == UserRoles.Customer)
            {
                mainForm = new frmMainCustomer();
            }
            else
            {
                mainForm = new frmMainAdmin();
            }

            using (mainForm) { Application.Run(mainForm); }
        }
    }
}
