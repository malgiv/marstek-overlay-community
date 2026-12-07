using System;
using System.Drawing;
using System.Windows.Forms;
using static Localization;

internal sealed partial class Hud
{
    private const int RowsWidth = 344;
    private const int StripWidth = 500;
    private static readonly Color LayoutDivider = Color.FromArgb(48, 57, 64);

    private bool StripLayout => settings.Layout == OverlayLayout.Strip;
    private int HudWidth => StripLayout ? StripWidth : RowsWidth;

    private Size HudSize(bool lowCharge)
    {
        int height = StripLayout ? 88 : 160;
        return new Size(Device(HudWidth), Device(height + (lowCharge ? 28 : 0)));
    }

    private void AddAppearanceMenu()
    {
        var appearance = AddMenu("Appearance", null);
        var rows = AddMenu("CompactRows", null, appearance.DropDownItems);
        var strip = AddMenu("ThinStrip", null, appearance.DropDownItems);
        appearance.DropDownItems.Add(new ToolStripSeparator());
        var temperature = AddMenu("ShowTemperature", null, appearance.DropDownItems);
        temperature.CheckOnClick = true;
        temperature.Checked = settings.ShowTemperature;
        temperature.Click += (s, e) => {
            settings.ShowTemperature = temperature.Checked;
            SaveSettings();
            Invalidate();
        };
        var animation = AddMenu("AnimateChargeBar", null, appearance.DropDownItems);
        animation.CheckOnClick = true;
        animation.Checked = settings.AnimateChargeBar;

        void SelectLayout(OverlayLayout layout)
        {
            settings.Layout = layout;
            rows.Checked = !StripLayout;
            strip.Checked = StripLayout;
            ResizeHud();
            SaveSettings();
        }

        rows.Checked = !StripLayout;
        strip.Checked = StripLayout;
        rows.Click += (s, e) => SelectLayout(OverlayLayout.Rows);
        strip.Click += (s, e) => SelectLayout(OverlayLayout.Strip);
        animation.Click += (s, e) => {
            settings.AnimateChargeBar = animation.Checked;
            SaveSettings();
            Invalidate();
        };
    }

    private void PaintHud(Graphics graphics, Reading info, bool preview = false)
    {
        bool stale = !preview && statusKey == "NoData";
        bool lowCharge = info.Soc <= settings.WarningThreshold;
        int direction = EnergyDirection(info.Battery);
        Color chargeColor = !info.Soc.HasValue ? Muted : lowCharge ? Red : info.Soc <= 55 ? Amber : Green;
        var modelId = preview ? info.Model : ActiveModel;
        string model = modelId == StationModel.Auto ? "MARSTEK" :
            "MARSTEK  /  " + StationModels.Name(modelId).ToUpperInvariant();
        string percent = info.Soc.HasValue ? info.Soc.Value.ToString("0", Culture) + "%" : "— %";
        string mode = direction > 0 ? T("Charging") : direction < 0 ? T("Discharging") :
            info.Battery.HasValue ? T("Idle") : "";

        using (var border = new Pen(Color.FromArgb(59, 70, 76)))
        using (var outline = RoundedRectangle(0, 0, HudWidth - 1, (StripLayout ? 88 : 160) + (lowCharge ? 28 : 0) - 1, 16))
        {
            using (var surface = new SolidBrush(Background)) graphics.FillPath(surface, outline);
            graphics.DrawPath(border, outline);
        }
        if (settings.ShowTemperature && info.BatteryTemperature.HasValue)
            model += "   ·   " + info.BatteryTemperature.Value.ToString("0.#", Culture) + " °C";
        Write(graphics, model, 13, 7, 10, Muted, true);
        string energy = (info.Remaining.HasValue ? (info.Remaining.Value / 1000).ToString("0.00", Culture) : "—")
            + " " + T("KilowattHours");
        if (info.ReportedSolar > 0)
            WriteRight(graphics, "PV " + PowerText(info.ReportedSolar), HudWidth - 39, 7, 10, Muted);
        Write(graphics, "···", HudWidth - 29, 2, 17, Muted, true);

        bool moving = animateEnergy && !stale;
        if (StripLayout)
        {
            Write(graphics, energy, 201, 7, 10, Muted);
            PaintStrip(graphics, info, percent, mode, chargeColor, direction, moving);
        }
        else
            PaintRows(graphics, info, percent, energy, mode, chargeColor, direction, moving);

        PaintFooter(graphics, StripLayout ? 65 : 137, lowCharge, stale, preview ? info : null);
    }

    private void PaintRows(Graphics graphics, Reading info, string percent, string energy, string mode,
        Color chargeColor, int direction, bool moving)
    {
        Write(graphics, percent, 13, 24, 27, chargeColor, true);
        Write(graphics, energy, 86, 34, 11, Muted);
        DrawEnergyMode(graphics, mode, direction, 218, 25, 112);
        DrawEnergyBar(graphics, new RectangleF(13, 57, RowsWidth - 26, 5), info.Soc, chargeColor,
            direction, moving && settings.AnimateChargeBar);

        string gridDetail = info.Grid < -1 ? T("FromGrid") : info.Grid > 1 ? T("ToGrid") : "";
        string gridLabel = gridDetail.Length > 0 ? T("Grid") + "  ·  " + gridDetail : T("Grid");
        PaintRow(graphics, gridLabel, PowerText(info.Grid, info.GridEstimated), 70);
        PaintRow(graphics, T("Battery"), PowerText(info.Battery, info.Estimated), 90);
        PaintRow(graphics, T("Backup"), PowerText(info.Backup), 110);
        Fill(graphics, 35, 86, RowsWidth - 49, 1, LayoutDivider);
        Fill(graphics, 35, 106, RowsWidth - 49, 1, LayoutDivider);
        var battery = new PointF(21, 95);
        PaintRoutes(graphics, new PointF(21, 75), battery, battery, new PointF(21, 115), info, moving);
    }

    private void PaintStrip(Graphics graphics, Reading info, string percent, string mode,
        Color chargeColor, int direction, bool moving)
    {
        Write(graphics, percent, 13, 23, 23, chargeColor, true);
        DrawEnergyMode(graphics, mode, direction, 82, 25, 94);
        DrawEnergyBar(graphics, new RectangleF(13, 50, 163, 5), info.Soc, chargeColor,
            direction, moving && settings.AnimateChargeBar);

        Fill(graphics, 188, 24, 1, 33, LayoutDivider);
        string gridDirection = info.Grid < -1 ? " ↓" : info.Grid > 1 ? " ↑" : "";
        PaintStripValue(graphics, T("Grid") + gridDirection, PowerText(info.Grid, info.GridEstimated), 201);
        PaintStripValue(graphics, T("Battery"), PowerText(info.Battery, info.Estimated), 292);
        PaintStripValue(graphics, T("Backup"), PowerText(info.Backup), 395);
        PaintRoutes(graphics, new PointF(263, 45), new PointF(284, 45), new PointF(366, 45),
            new PointF(383, 45), info, moving);
    }

    private static void PaintRow(Graphics graphics, string label, string value, int y)
    {
        Write(graphics, label, 35, y, 11, Muted);
        WriteRight(graphics, value, RowsWidth - 14, y - 1, 13, TextColor, true);
    }

    private static void PaintStripValue(Graphics graphics, string label, string value, int x)
    {
        Write(graphics, label, x, 24, 10, Muted);
        Write(graphics, value, x, 38, 13, TextColor, true);
    }

    private void PaintRoutes(Graphics graphics, PointF grid, PointF gridEntry, PointF backupExit, PointF backup,
        Reading info, bool moving)
    {
        int gridFlow = GridRouteDirection(info);
        if (gridFlow > 0) DrawRouteLink(graphics, grid, gridEntry, ChargingAccent, moving);
        if (gridFlow < 0) DrawRouteLink(graphics, gridEntry, grid, DischargingAccent, moving);
        if (HasBackupFlow(info)) DrawRouteLink(graphics, backupExit, backup, DischargingAccent, moving);
    }

    private void PaintFooter(Graphics graphics, int y, bool lowCharge, bool stale, Reading example)
    {
        Fill(graphics, 13, y - 6, HudWidth - 26, 1, LayoutDivider);
        int threshold = settings.WarningThreshold;
        double? estimate = settings.Reserve > threshold ? null : example == null ? EstimateTo(threshold) : Telemetry.Minutes(example, 33, threshold);
        string runtime = lowCharge && !stale ? F("ThresholdReached", threshold) :
            F("TimeToReserve", threshold) + "  " + FormatTime(estimate);
        Write(graphics, runtime, 13, y, 11, TextColor, true);

        string time = (example?.ObservedAt ?? lastUpdate).ToString("HH:mm:ss", Culture);
        string status = example != null ? F("Updated", time) : statusKey == "Updated" ? F(statusKey, time) :
            stale && reading != null ? F("LastReading", time) : T(statusKey);
        float left = HudWidth - 13 - TextWidth(graphics, status, 10, false);
        if (example != null || !demo)
        {
            using (var signal = new SolidBrush(example != null || reading != null && !stale ? Green : Amber))
                graphics.FillEllipse(signal, left - 10, y + 3, 6, 6);
        }
        Write(graphics, status, left, y, 10, Muted);

        if (lowCharge)
        {
            Fill(graphics, 13, y + 20, HudWidth - 26, 21, Color.FromArgb(66, 33, 47));
            Write(graphics, T("LowBattery"), 20, y + 24, 11, Red, true);
        }
    }

    private static string PowerText(double? power, bool approximate = false)
    {
        return power.HasValue ? (approximate ? "≈ " : "") + Math.Abs(power.Value).ToString("0", Culture) +
            " " + T("Watts") : "—";
    }

    private static float TextWidth(Graphics graphics, string text, float size, bool bold)
    {
        using (var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            return graphics.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width;
    }

    private static void WriteRight(Graphics graphics, string text, float right, float y, float size, Color color,
        bool bold = false)
    {
        Write(graphics, text, right - TextWidth(graphics, text, size, bold), y, size, color, bold);
    }
}
