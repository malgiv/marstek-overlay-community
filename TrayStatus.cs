using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static Localization;

internal sealed partial class Hud
{
    private bool lowChargeNotified;
    private Icon trayBatteryIcon;
    private int? displayedTrayCharge;
    private Color displayedTrayColor;

    private void ConfigureWarnings()
    {
        OpenEditor("WarningSettings");
    }

    private void WarningEditor(Control form, Action done)
    {
            var rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12) };
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75));
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            var threshold = new NumericUpDown { Minimum = 1, Maximum = 99, Value = settings.WarningThreshold,
                Width = 65 };
            var notify = new CheckBox { Text = T("NotifyOnWindows"), Checked = settings.NotifyLowCharge, AutoSize = true };
            var showTray = new CheckBox { Text = T("ShowTrayStatus"), Checked = settings.ShowTrayStatus, AutoSize = true };
            var save = new Button { Text = T("Save"), AutoSize = true, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = T("Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            rows.Controls.Add(new Label { Text = T("WarningThreshold"), AutoSize = true, Anchor = AnchorStyles.Left });
            rows.Controls.Add(threshold);
            rows.Controls.Add(notify);
            rows.SetColumnSpan(notify, 2);
            rows.Controls.Add(showTray);
            rows.SetColumnSpan(showTray, 2);
            rows.Controls.Add(save);
            rows.Controls.Add(cancel);
            form.Controls.Add(rows);
            cancel.Click += (s, e) => done();
            save.Click += (s, e) => {
            if (settings.WarningThreshold != (int)threshold.Value || settings.NotifyLowCharge != notify.Checked)
                lowChargeNotified = false;
            settings.WarningThreshold = (int)threshold.Value;
            settings.NotifyLowCharge = notify.Checked;
            settings.ShowTrayStatus = showTray.Checked;
            if (statusKey != "NoData") NotifyIfLowCharge();
            SaveSettings();
            RefreshTray();
            ResizeHud();
            done();
            };
    }

    private bool ShouldNotifyLowCharge(Reading sample)
    {
        if (demo || sample == null || !sample.Soc.HasValue) return false;

        // Re-arm after the charge rises above the threshold by two points.
        int threshold = settings.WarningThreshold;
        if (sample.Soc >= Math.Min(100, threshold + 2)) lowChargeNotified = false;
        if (!settings.NotifyLowCharge || lowChargeNotified || sample.Soc > threshold || sample.Battery > 1)
            return false;

        lowChargeNotified = true;
        return true;
    }

    private void NotifyIfLowCharge()
    {
        if (!ShouldNotifyLowCharge(reading)) return;
        tray.ShowBalloonTip(5000, StationModels.Name(reading.Model) + " · " + ChargeText(reading.Soc), T("LowBattery"), ToolTipIcon.Warning);
    }

    private string TraySummary()
    {
        if (!settings.ShowTrayStatus) return Text;
        string prefix = statusKey == "NoData" ? T("NoData") + " · " : demo ? T("Demo") + " · " : "";
        string battery = TrayPower(reading?.Battery, signed: true, approximate: reading?.Estimated ?? false);
        string backup = TrayPower(reading?.Backup);
        var description = prefix + F("TraySummary", ChargeText(reading?.Soc), battery, backup);
        return description.Length <= 63 ? description : description.Substring(0, 62) + "…";
    }

    private void RefreshTray()
    {
        string summary = TraySummary();
        if (tray.Text != summary) tray.Text = summary;
        if (!settings.ShowTrayStatus)
        {
            if (trayBatteryIcon == null) return;
            tray.Icon = SystemIcons.Information;
            trayBatteryIcon.Dispose();
            trayBatteryIcon = null;
            return;
        }

        int? charge = ChargePercent(reading?.Soc);
        Color color = !charge.HasValue ? Muted : reading.Soc <= settings.WarningThreshold ? Red :
            reading.Battery > 1 ? Green : TextColor;
        if (trayBatteryIcon != null && displayedTrayCharge == charge && displayedTrayColor == color) return;

        var nextIcon = DrawBatteryIcon(charge, color);
        tray.Icon = nextIcon;
        trayBatteryIcon?.Dispose();
        trayBatteryIcon = nextIcon;
        displayedTrayCharge = charge;
        displayedTrayColor = color;
    }

    private static int? ChargePercent(double? charge)
    {
        return charge.HasValue ? (int?)Math.Round(Math.Max(0, Math.Min(100, charge.Value))) : null;
    }

    private static string ChargeText(double? charge)
    {
        int? percent = ChargePercent(charge);
        return percent.HasValue ? percent.Value.ToString(CultureInfo.InvariantCulture) + "%" : "—%";
    }

    private static string TrayPower(double? value, bool signed = false, bool approximate = false)
    {
        if (!value.HasValue) return "—";
        string sign = signed && value > 1 ? "+" : signed && value < -1 ? "−" : "";
        return (approximate ? "≈" : "") + sign + Math.Abs(value.Value).ToString("0", Culture) + " " + T("Watts");
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);

    private static Icon DrawBatteryIcon(int? charge, Color color)
    {
        using (var image = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(image))
        using (var pen = new Pen(color, 2))
        using (var brush = new SolidBrush(color))
        using (var background = new SolidBrush(Background))
        using (var font = new Font("Segoe UI", charge == 100 ? 13 : 16, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.FillRectangle(background, 1, 5, 27, 22);
            graphics.DrawRectangle(pen, 2, 6, 24, 20);
            graphics.FillRectangle(brush, 27, 12, 4, 8);
            graphics.DrawString(charge?.ToString(CultureInfo.InvariantCulture) ?? "—", font, brush,
                new RectangleF(3, 6, 22, 20), format);
            IntPtr handle = image.GetHicon();
            try
            {
                using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone();
            }
            finally { DestroyIcon(handle); }
        }
    }
}
