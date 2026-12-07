using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

internal sealed partial class Hud
{
    private readonly Stopwatch energyMotion = Stopwatch.StartNew();
    private readonly bool animateEnergy = ReadWindowsAnimationSetting();
    private static readonly Color ChargingAccent = Color.FromArgb(94, 236, 199);
    private static readonly Color DischargingAccent = Color.FromArgb(255, 188, 109);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint flags);

    private static bool ReadWindowsAnimationSetting()
    {
        const uint getClientAreaAnimation = 0x1042;
        return !SystemParametersInfo(getClientAreaAnimation, 0, out int enabled, 0) || enabled != 0;
    }

    private static int EnergyDirection(double? batteryPower)
    {
        return batteryPower > 1 ? 1 : batteryPower < -1 ? -1 : 0;
    }

    private void DrawEnergyBar(Graphics graphics, RectangleF bounds, double? chargePercent, Color chargeColor,
        int direction, bool moving)
    {
        float left = bounds.Left, top = bounds.Top, width = bounds.Width, height = bounds.Height;
        using (var track = RoundedRectangle(left, top, width, height))
        using (var background = new SolidBrush(Color.FromArgb(41, 56, 73)))
            graphics.FillPath(background, track);

        float filled = (float)(Math.Min(100, Math.Max(0, chargePercent ?? 0)) * width / 100);
        if (filled <= 0) return;
        Color accent = direction > 0 ? ChargingAccent : DischargingAccent;
        using (var fill = RoundedRectangle(left, top, filled, height))
        using (var gradient = new LinearGradientBrush(new RectangleF(left, top, filled, height),
            Color.FromArgb(108, chargeColor), chargeColor, LinearGradientMode.Horizontal))
        {
            graphics.FillPath(gradient, fill);
            if (!moving || direction == 0) return;

            float bandWidth = Math.Min(54, width * 0.38f);
            float travel = (float)(energyMotion.Elapsed.TotalSeconds * 132 % (filled + bandWidth));
            float bandLeft = direction > 0 ? left + travel - bandWidth : left + filled - travel;
            var state = graphics.Save();
            graphics.SetClip(fill, CombineMode.Intersect);
            using (var shimmer = new LinearGradientBrush(new RectangleF(bandLeft, top, bandWidth, height),
                Color.Transparent, accent, LinearGradientMode.Horizontal))
            {
                shimmer.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0f, 0.5f, 1f },
                    Colors = new[] { Color.FromArgb(0, accent), Color.FromArgb(230, accent), Color.FromArgb(0, accent) }
                };
                graphics.FillRectangle(shimmer, bandLeft, top, bandWidth, height);
            }
            graphics.Restore(state);
        }
    }

    private static void DrawEnergyMode(Graphics graphics, string label, int direction, float x, float y, float width)
    {
        if (string.IsNullOrEmpty(label)) return;
        Color accent = direction > 0 ? ChargingAccent : direction < 0 ? DischargingAccent : Muted;
        using (var shape = RoundedRectangle(x, y, width, 19))
        using (var brush = new SolidBrush(Color.FromArgb(35, accent)))
            graphics.FillPath(brush, shape);
        string arrow = direction > 0 ? "↑  " : direction < 0 ? "↓  " : "·  ";
        Write(graphics, arrow + label, x + 7, y + 3, 11, accent, true);
    }

    private static int GridRouteDirection(Reading info)
    {
        if (info.Grid < -1 && info.Battery > 1) return 1;
        if (info.Grid > 1 && info.Battery < -1) return -1;
        return 0;
    }

    private static bool HasBackupFlow(Reading info)
    {
        return info.Battery < -1 && info.Backup > 1;
    }

    private void DrawRouteLink(Graphics graphics, PointF from, PointF to, Color accent, bool moving)
    {
        float x = to.X - from.X, y = to.Y - from.Y;
        float length = (float)Math.Sqrt(x * x + y * y);
        float dx = x / length, dy = y / length;
        var tip = new PointF(to.X - dx * 2, to.Y - dy * 2);
        var basePoint = new PointF(tip.X - dx * 4, tip.Y - dy * 4);
        using (var rail = new Pen(Color.FromArgb(93, accent), 1))
            graphics.DrawLine(rail, from, tip);
        using (var arrow = new Pen(accent, 1.2f) { LineJoin = LineJoin.Round })
            graphics.DrawLines(arrow, new[] {
                new PointF(basePoint.X - dy * 2.4f, basePoint.Y + dx * 2.4f),
                tip,
                new PointF(basePoint.X + dy * 2.4f, basePoint.Y - dx * 2.4f)
            });
        if (!moving) return;

        float travel = (float)(energyMotion.Elapsed.TotalSeconds % 0.8 / 0.8 * (length - 5));
        using (var pulse = new SolidBrush(accent))
            graphics.FillEllipse(pulse, from.X + travel * dx - 1.5f, from.Y + travel * dy - 1.5f, 3, 3);
    }

    private static GraphicsPath RoundedRectangle(float x, float y, float width, float height, float maxDiameter = 12)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(Math.Min(width, height), maxDiameter);
        path.AddArc(x, y, diameter, diameter, 180, 90);
        path.AddArc(x + width - diameter, y, diameter, diameter, 270, 90);
        path.AddArc(x + width - diameter, y + height - diameter, diameter, diameter, 0, 90);
        path.AddArc(x, y + height - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
