using BusBooking.Shared.DTOs;
using Microsoft.AspNetCore.SignalR.Client;

namespace BusBooking.Client.Services;
// SignalR là lớp duy trì thời gian thực với SignalR bên server
public sealed class SignalRService
{
    public static SignalRService Instance { get; } = new();
    private HubConnection? _connection;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected; // Check trang thai ket noi
    // Khai bao cac event de form khac co the dang ky xu ly
    public event Action<bool>? ConnectionStateChanged;
    public event Action<SupportMessageDto>? MessageReceived;
    public event Action<PaymentConfirmedEventDto>? PaymentConfirmed;
    public event Action<NotificationDto>? NotificationReceived;
    public event Action<int>? SeatsChanged;

    // Ngan ko cho mo nhieu cong ket noi tu mot acc
    private SignalRService() { }
    // Bat dau mo ket noi SignalR
    public async Task StartAsync()
    {
        // chua dang nhap or ket noi thi ko mo
        if (string.IsNullOrWhiteSpace(SessionManager.AccessToken))
            return;


        await StopAsync();

        // Tao URL cua Hub 
        string hubUrl = $"{ApiClient.BaseUrl.TrimEnd('/')}/hubs/support?access_token={Uri.EscapeDataString(SessionManager.AccessToken)}";
        _connection = new HubConnectionBuilder().WithUrl(hubUrl).WithAutomaticReconnect().Build();
        _connection.HandshakeTimeout = TimeSpan.FromSeconds(30);
        _connection.On<int>("SeatsChanged", tripId => SeatsChanged?.Invoke(tripId));
        _connection.On<SupportMessageDto>("ReceiveMessage", msg => MessageReceived?.Invoke(msg));
        _connection.On<PaymentConfirmedEventDto>("PaymentConfirmed", evt => PaymentConfirmed?.Invoke(evt));
        _connection.On<NotificationDto>("ReceiveNotification", notif => NotificationReceived?.Invoke(notif));

        _connection.Reconnecting += _ =>
        {
            ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        _connection.Reconnected += _ =>
        {
            ConnectionStateChanged?.Invoke(true);
            return Task.CompletedTask;
        };
        _connection.Closed += _ =>
        {
            ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        try
        {
            await _connection.StartAsync();
            ConnectionStateChanged?.Invoke(true);
        }
        catch
        {
            ConnectionStateChanged?.Invoke(false);
        }
    }

    public async Task StopAsync()
    {
        if (_connection != null)
        {
            try
            {
                await _connection.StopAsync();
                await _connection.DisposeAsync();
            }
            catch
            {
                // bo qua loi khi dong ket noi cu
            }
            finally
            {
                _connection = null;
                ConnectionStateChanged?.Invoke(false);
            }

        }

    }
    public async Task<bool> SendMessageAsync(int ticketId, string content)
    {
        if (_connection == null || _connection.State != HubConnectionState.Connected)
            return false;

        try
        {
            await _connection.InvokeAsync("SendMessage", ticketId, content);
            return true;
        }
        catch
        {
            return false;
        }
    }
    public static void SafeInvoke(Control? control, Action action)
    {
        if (control == null || control.IsDisposed || !control.IsHandleCreated)
            return;

        try
        {
            if (control.InvokeRequired)
            {
                control.BeginInvoke(() =>
                {
                    if (!control.IsDisposed)
                        action();
                });
            }
            else
            {
                action();
            }
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
    public async Task JoinTripAsync(int tripId)
    {
        if (_connection?.State == HubConnectionState.Connected && tripId > 0)
        {
            try { await _connection.InvokeAsync("JoinTrip", tripId); }
            catch { }
        }
    }

    public async Task LeaveTripAsync(int tripId)
    {
        if (_connection?.State == HubConnectionState.Connected && tripId > 0)
        {
            try { await _connection.InvokeAsync("LeaveTrip", tripId); }
            catch { }
        }
    }

    public async Task JoinOrderAsync(int orderId)
    {
        if (_connection?.State == HubConnectionState.Connected && orderId > 0)
        {
            try { await _connection.InvokeAsync("JoinOrder", orderId); }
            catch { }
        }
    }

    public async Task LeaveOrderAsync(int orderId)
    {
        if (_connection?.State == HubConnectionState.Connected && orderId > 0)
        {
            try { await _connection.InvokeAsync("LeaveOrder", orderId); }
            catch { }
        }
    }
}

