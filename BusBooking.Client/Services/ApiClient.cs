using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net.Http.Headers;
using BusBooking.Shared.Models;
namespace BusBooking.Client.Services
{
    ///<summary>
    ///Dịch vụ gọi REST API tới Busbooking.Server
    ///</summary>
    public static class ApiClient
    {
        private static readonly HttpClient _httpClient = new HttpClient() { Timeout = TimeSpan.FromSeconds(60) };
        private static readonly HttpClient _externalHttpClient = new HttpClient() { Timeout = TimeSpan.FromSeconds(20) };
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions() { PropertyNameCaseInsensitive = true };
        public static string BaseUrl { get; set; } = LoadBaseUrl();

        private static string LoadBaseUrl()
        {
            #if DEBUG
                string configFileName = "appsettings.Development.json";
                string fallbackUrl = "http://localhost:5000";
#else
                string configFileName = "appsettings.json";
                string fallbackUrl = "https://busbooking-h8b8b2b4embvgqe8.eastasia-01.azurewebsites.net";
#endif
            try
            {
                string configPath = Path.Combine(AppContext.BaseDirectory, configFileName);
                if (!File.Exists(configPath)) return fallbackUrl;

                using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
                if (doc.RootElement.TryGetProperty("ApiBaseUrl", out var prop))
                {
                    string? url = prop.GetString()?.Trim().TrimEnd('/');
                    if (!string.IsNullOrWhiteSpace(url)) return url;
                }
            }
            catch
            {
            }
            return fallbackUrl;
        }
        public static string? Token { get; set; }

        public static Task<ApiResponse<T>> GetAsync<T>(string url) => SendAsync<T>(HttpMethod.Get, url);
        public static Task<ApiResponse<T>> PostAsync<T>(string url, object? data = null) => SendAsync<T>(HttpMethod.Post, url, data);
        public static Task<ApiResponse<T>> PutAsync<T>(string url, object? data = null) => SendAsync<T>(HttpMethod.Put, url, data);
        public static Task<ApiResponse<T>> DeleteAsync<T>(string url) => SendAsync<T>(HttpMethod.Delete, url);

        public static async Task<ApiResponse<T>> SendAsync<T>(HttpMethod method, string url, object? data = null)
        {
            try
            {
                var fullURL = $"{BaseUrl.TrimEnd('/')}/{url.TrimStart('/')}";
                using var request = new HttpRequestMessage(method, fullURL);

                var token = Token;
                if (!string.IsNullOrWhiteSpace(token)) { request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

                if (data != null)
                {
                    var json = JsonSerializer.Serialize(data, _jsonOptions);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                using var response = await _httpClient.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!string.IsNullOrWhiteSpace(body))
                {
                    try
                    {
                        var parse = JsonSerializer.Deserialize<ApiResponse<T>>(body, _jsonOptions);
                        if (parse != null) return parse;
                    }
                    catch (JsonException)
                    {
                        if (response.IsSuccessStatusCode) { return ApiResponse<T>.Fail("Dữ liệu phản hồi không hợp lệ."); }
                    }
                }

                if (response.IsSuccessStatusCode) { return ApiResponse<T>.Ok(default, "Thành công."); }
                else { return ApiResponse<T>.Fail($"Lỗi máy chủ: {(int)response.StatusCode}"); }
            }
            catch (TaskCanceledException) { return ApiResponse<T>.Fail($"Timeout."); }
            catch (Exception ex) { return ApiResponse<T>.Fail($"Lỗi kết nối: {ex.Message}"); }
        }

        public static async Task<byte[]?> DownloadBytesAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) { return null; }

            try
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    return await _externalHttpClient.GetByteArrayAsync(uri);
                }

                var fullURL = $"{BaseUrl.TrimEnd('/')}/{url.TrimStart('/')}";
                using var request = new HttpRequestMessage(HttpMethod.Get, fullURL);

                var token = Token;
                if (!string.IsNullOrWhiteSpace(token)) { request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }

                using var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode) { return null; }

                return await response.Content.ReadAsByteArrayAsync();
            }
            catch { return null; }
        }

        public static async Task LogoutAsync()
        {
            try
            {
                await PostAsync<object>("api/auth/logout");
            }
            finally
            {
                Token = null;
            }
        }
    }
}
