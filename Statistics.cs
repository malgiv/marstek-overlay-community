using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static Localization;

internal sealed partial class Hud
{
    private string DailyFile()
    {
        IPAddressForHistory();
        return Path.Combine(Program.Data, "history-" + settings.Host + "-" + settings.Port + "-" +
            DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
    }

    private void IPAddressForHistory()
    {
        System.Net.IPAddress address;
        if (!System.Net.IPAddress.TryParse(settings.Host, out address) ||
            address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new FormatException();
    }

    private void RecordSample(DateTime now)
    {
        lastSample = now;
        try
        {
            var columns = new[] { (double?)DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                reading.Soc, reading.Battery, reading.GridIn, reading.GridOut, reading.Load };
            File.AppendAllText(DailyFile(),
                string.Join(";", columns.Select(value => value?.ToString(CultureInfo.InvariantCulture) ?? "")) +
                Environment.NewLine);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is FormatException)
        { statusKey = "HistoryError"; }
    }

    private static double? ParseColumn(string value)
    {
        double number;
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            !double.IsInfinity(number) && !double.IsNaN(number) ? (double?)number : null;
    }

    private void ShowStatistics()
    {
        var rows = new List<double?[]>();
        try
        {
            if (!demo)
            {
                rows = File.ReadLines(DailyFile()).Select(line => line.Split(';').Select(ParseColumn).ToArray())
                    .Where(row => row.Length == 6 && row[0].HasValue).ToList();
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is FormatException) { }
        using (var form = new Form { Text = T("StatsTitle"), ClientSize = new Size(390, 312),
            StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, TopMost = true, BackColor = Background })
        using (var refreshEstimate = new Timer { Interval = 1000 })
        {
            refreshEstimate.Tick += (s, e) => form.Invalidate(new Rectangle(12, 77, 366, 27));
            form.Shown += (s, e) => refreshEstimate.Start();
            form.Paint += (s, e) => {
                var graphics = e.Graphics;
                for (int i = 0; i < 3; i++)
                {
                    var values = rows.Where(row => row[i + 3].HasValue).Select(row => row[i + 3].Value).ToList();
                    double total = values.Skip(1).Zip(values, (next, previous) => Math.Max(0, next - previous)).Sum();
                    string energy = values.Count < 2 ? "—" : (total / 1000).ToString("0.000", Culture) + " " + T("KilowattHours");
                    var labels = new[] { T("FromGrid"), T("ToGrid"), T("Backup") };
                    Write(graphics, labels[i] + "   " + energy, 16, 12 + 23 * i, 13, TextColor);
                }
                string limit = settings.Reserve > 0 ? F("TimeToReserve", settings.Reserve) : T("TimeToEmpty");
                double? untilLimit = EstimateTo(settings.Reserve);
                string runtime = untilLimit == 0 ? F("ThresholdReached", settings.Reserve) : limit + "   " + FormatTime(untilLimit);
                Write(graphics, runtime, 16, 82, 13, TextColor);
                Write(graphics, T("ChargeChart"), 16, 113, 11, Muted);
                Write(graphics, T("PowerChart"), 16, 206, 11, Muted);
                DrawHistory(graphics, rows, 1, 130, Green);
                DrawHistory(graphics, rows, 2, 223, Amber);
            };
            form.ShowDialog();
        }
    }

    private static void DrawHistory(Graphics graphics, List<double?[]> rows, int column, int y, Color color)
    {
        Fill(graphics, 16, y, 358, 70, Color.FromArgb(27, 39, 54));
        var values = rows.Where(row => row[column].HasValue).ToList();
        if (values.Count < 2)
        {
            Write(graphics, T("FewSamples"), 26, y + 28, 11, Muted);
            return;
        }
        double first = values[0][0].Value;
        double span = Math.Max(1, values[values.Count - 1][0].Value - first);
        double low = column == 1 ? 0 : Math.Min(0, values.Min(row => row[column].Value));
        double high = column == 1 ? 100 : Math.Max(0, values.Max(row => row[column].Value));
        Func<double?[], PointF> point = row => new PointF(
            20 + (float)(350 * (row[0].Value - first) / span),
            y + 66 - (float)(62 * (row[column].Value - low) / Math.Max(1, high - low)));
        using (var pen = new Pen(color, 2))
        {
            foreach (var segment in values.Skip(1).Zip(values, (next, previous) => Tuple.Create(previous, next)))
                if (segment.Item2[0].Value - segment.Item1[0].Value <= 125)
                    graphics.DrawLine(pen, point(segment.Item1), point(segment.Item2));
        }
    }
}
