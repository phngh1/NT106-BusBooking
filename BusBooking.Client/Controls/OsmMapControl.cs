using System.Collections.Concurrent;
using System.Drawing.Drawing2D;

namespace BusBooking.Client.Controls;

/// <summary>
/// Control bản đồ OpenStreetMap tương tác (kéo để di chuyển, cuộn để zoom, click để ghim tọa độ)
/// kèm hiển thị vòng tròn bán kính trung chuyển quanh điểm đón.
/// </summary>
public class OsmMapControl : Control
{
    private const int TileSize = 256;
    private static readonly HttpClient TileHttp = CreateTileHttpClient();
    private static readonly ConcurrentDictionary<string, Image?> TileCache = new();

    private double _centerLat = 10.8012;
    private double _centerLng = 106.7116;
    private int _zoom = 13;

    private Point? _dragStart;
    private Point _dragLast;
    private bool _wasDragged;

    public double? AnchorLat { get; private set; }
    public double? AnchorLng { get; private set; }
    public string AnchorLabel { get; set; } = "Điểm đón";
    public double RadiusKm { get; set; } = 5.0;

    public double? PinLat { get; private set; }
    public double? PinLng { get; private set; }
    public bool IsPinValid { get; set; } = true;

    public event EventHandler<(double Lat, double Lng)>? LocationPicked;

    public OsmMapControl()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }

    private static HttpClient CreateTileHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("BusBooking-NT106-Client/1.0");
        return client;
    }

    public void SetAnchor(double lat, double lng, string label, double radiusKm = 5.0)
    {
        AnchorLat = lat;
        AnchorLng = lng;
        AnchorLabel = label;
        RadiusKm = radiusKm;
        _centerLat = lat;
        _centerLng = lng;
        _zoom = 13;
        Invalidate();
    }

    public void SetPin(double lat, double lng, bool centerMap = true)
    {
        PinLat = lat;
        PinLng = lng;
        if (centerMap)
        {
            _centerLat = lat;
            _centerLng = lng;
            if (_zoom < 14) _zoom = 14;
        }
        Invalidate();
    }

    public void ZoomIn()
    {
        if (_zoom < 18)
        {
            _zoom++;
            Invalidate();
        }
    }

    public void ZoomOut()
    {
        if (_zoom > 10)
        {
            _zoom--;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _dragStart = e.Location;
            _dragLast = e.Location;
            _wasDragged = false;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart.HasValue && e.Button == MouseButtons.Left)
        {
            int dx = e.X - _dragLast.X;
            int dy = e.Y - _dragLast.Y;
            if (Math.Abs(e.X - _dragStart.Value.X) > 4 || Math.Abs(e.Y - _dragStart.Value.Y) > 4)
                _wasDragged = true;

            if (dx != 0 || dy != 0)
            {
                var (cx, cy) = LatLngToWorldPixel(_centerLat, _centerLng, _zoom);
                (_centerLat, _centerLng) = WorldPixelToLatLng(cx - dx, cy - dy, _zoom);
                _dragLast = e.Location;
                Invalidate();
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && _dragStart.HasValue && !_wasDragged)
        {
            var (cx, cy) = LatLngToWorldPixel(_centerLat, _centerLng, _zoom);
            double worldX = cx - Width / 2.0 + e.X;
            double worldY = cy - Height / 2.0 + e.Y;
            var (lat, lng) = WorldPixelToLatLng(worldX, worldY, _zoom);
            PinLat = Math.Round(lat, 6);
            PinLng = Math.Round(lng, 6);
            Invalidate();
            LocationPicked?.Invoke(this, (PinLat.Value, PinLng.Value));
        }
        _dragStart = null;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Delta > 0) ZoomIn();
        else if (e.Delta < 0) ZoomOut();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(229, 236, 242));

        var (centerPxX, centerPxY) = LatLngToWorldPixel(_centerLat, _centerLng, _zoom);
        double topLeftX = centerPxX - Width / 2.0;
        double topLeftY = centerPxY - Height / 2.0;

        int minTileX = (int)Math.Floor(topLeftX / TileSize);
        int maxTileX = (int)Math.Floor((topLeftX + Width) / TileSize);
        int minTileY = (int)Math.Floor(topLeftY / TileSize);
        int maxTileY = (int)Math.Floor((topLeftY + Height) / TileSize);
        int maxIndex = (1 << _zoom) - 1;

        for (int tx = minTileX; tx <= maxTileX; tx++)
        {
            for (int ty = minTileY; ty <= maxTileY; ty++)
            {
                if (ty < 0 || ty > maxIndex) continue;
                int wrappedX = ((tx % (maxIndex + 1)) + (maxIndex + 1)) % (maxIndex + 1);
                float drawX = (float)(tx * TileSize - topLeftX);
                float drawY = (float)(ty * TileSize - topLeftY);

                var img = GetOrRequestTile(_zoom, wrappedX, ty);
                if (img != null)
                {
                    g.DrawImage(img, drawX, drawY, TileSize, TileSize);
                }
                else
                {
                    using var gridPen = new Pen(Color.FromArgb(210, 220, 230));
                    g.DrawRectangle(gridPen, drawX, drawY, TileSize, TileSize);
                }
            }
        }

        // Vẽ vòng tròn bán kính trung chuyển quanh điểm đón
        if (AnchorLat.HasValue && AnchorLng.HasValue)
        {
            var (ax, ay) = LatLngToWorldPixel(AnchorLat.Value, AnchorLng.Value, _zoom);
            float sx = (float)(ax - topLeftX);
            float sy = (float)(ay - topLeftY);

            double metersPerPixel = 156543.03392 * Math.Cos(AnchorLat.Value * Math.PI / 180.0) / Math.Pow(2, _zoom);
            float radiusPx = (float)((RadiusKm * 1000.0) / metersPerPixel);

            using (var fillBrush = new SolidBrush(Color.FromArgb(35, 59, 130, 246)))
            {
                g.FillEllipse(fillBrush, sx - radiusPx, sy - radiusPx, radiusPx * 2, radiusPx * 2);
            }
            using (var ringPen = new Pen(Color.FromArgb(180, 37, 99, 235), 2f) { DashStyle = DashStyle.Dash })
            {
                g.DrawEllipse(ringPen, sx - radiusPx, sy - radiusPx, radiusPx * 2, radiusPx * 2);
            }

            // Marker điểm đón cố định
            DrawMarker(g, sx, sy, Color.FromArgb(67, 56, 202), AnchorLabel);
        }

        // Marker vị trí trung chuyển khách chọn
        if (PinLat.HasValue && PinLng.HasValue)
        {
            var (px, py) = LatLngToWorldPixel(PinLat.Value, PinLng.Value, _zoom);
            float sx = (float)(px - topLeftX);
            float sy = (float)(py - topLeftY);
            Color pinColor = IsPinValid ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
            DrawMarker(g, sx, sy, pinColor, "Vị trí đón của bạn");
        }

        // Attribution OpenStreetMap
        using var attrBrush = new SolidBrush(Color.FromArgb(180, 255, 255, 255));
        using var textBrush = new SolidBrush(Color.FromArgb(71, 85, 105));
        using var attrFont = new Font("Segoe UI", 8f);
        var attrSize = g.MeasureString("© OpenStreetMap", attrFont);
        g.FillRectangle(attrBrush, Width - attrSize.Width - 10, Height - attrSize.Height - 6, attrSize.Width + 6, attrSize.Height + 2);
        g.DrawString("© OpenStreetMap", attrFont, textBrush, Width - attrSize.Width - 7, Height - attrSize.Height - 5);
    }

    private static void DrawMarker(Graphics g, float x, float y, Color color, string label)
    {
        using var shadowBrush = new SolidBrush(Color.FromArgb(60, 0, 0, 0));
        g.FillEllipse(shadowBrush, x - 7, y - 3, 14, 7);

        using var pinBrush = new SolidBrush(color);
        using var borderPen = new Pen(Color.White, 2f);
        g.FillEllipse(pinBrush, x - 9, y - 18, 18, 18);
        g.DrawEllipse(borderPen, x - 9, y - 18, 18, 18);
        g.FillEllipse(Brushes.White, x - 3, y - 12, 6, 6);

        if (!string.IsNullOrWhiteSpace(label))
        {
            using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            var sz = g.MeasureString(label, font);
            float bx = x - sz.Width / 2f - 4;
            float by = y - 22 - sz.Height - 4;
            using var bg = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
            using var fg = new SolidBrush(color);
            g.FillRectangle(bg, bx, by, sz.Width + 8, sz.Height + 2);
            g.DrawString(label, font, fg, bx + 4, by + 1);
        }
    }

    private Image? GetOrRequestTile(int z, int x, int y)
    {
        string key = $"{z}/{x}/{y}";
        if (TileCache.TryGetValue(key, out var existing))
            return existing;

        TileCache.TryAdd(key, null);
        _ = Task.Run(async () =>
        {
            try
            {
                string url = $"https://tile.openstreetmap.org/{z}/{x}/{y}.png";
                var bytes = await TileHttp.GetByteArrayAsync(url);
                using var ms = new MemoryStream(bytes);
                using var raw = Image.FromStream(ms);
                TileCache[key] = new Bitmap(raw);
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(() => Invalidate());
            }
            catch
            {
                // Bỏ qua nếu mất mạng hoặc rate limit
            }
        });

        return null;
    }

    private static (double X, double Y) LatLngToWorldPixel(double lat, double lng, int zoom)
    {
        double clampedLat = Math.Clamp(lat, -85.05112878, 85.05112878);
        double sinLat = Math.Sin(clampedLat * Math.PI / 180.0);
        double mapSize = TileSize * Math.Pow(2, zoom);
        double x = (lng + 180.0) / 360.0 * mapSize;
        double y = (0.5 - Math.Log((1 + sinLat) / (1 - sinLat)) / (4 * Math.PI)) * mapSize;
        return (x, y);
    }

    private static (double Lat, double Lng) WorldPixelToLatLng(double x, double y, int zoom)
    {
        double mapSize = TileSize * Math.Pow(2, zoom);
        double lng = x / mapSize * 360.0 - 180.0;
        double n = Math.PI - 2.0 * Math.PI * y / mapSize;
        double lat = 180.0 / Math.PI * Math.Atan(0.5 * (Math.Exp(n) - Math.Exp(-n)));
        return (lat, lng);
    }
}
