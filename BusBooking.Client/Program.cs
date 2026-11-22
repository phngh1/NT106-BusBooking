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

        Application.Run(new AdminSupportView());
    }
}
