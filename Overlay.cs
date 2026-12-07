using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using static Localization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;

internal static class Program
{
    internal static readonly string Data = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarstekOverlay");
    internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    private static readonly string StartupLog = Path.Combine(Data, "startup-error.log");

    [STAThread]
    private static void Main(string[] args)
    {
        bool smokeTest = args.Contains("--smoke-test");
        try
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Directory.CreateDirectory(Data);
            using (var hud = new Hud(args.Contains("--demo")))
            using (var smokeTimer = smokeTest ? new Timer { Interval = 2000 } : null)
            {
                if (smokeTimer != null)
                {
                    smokeTimer.Tick += (s, e) => {
                        smokeTimer.Stop();
                        if (!hud.Visible || !hud.IsHandleCreated)
                            throw new InvalidOperationException("The overlay window did not open.");
                        foreach (Form dialog in Application.OpenForms.Cast<Form>().Where(form => form != hud).ToArray())
                            dialog.Close();
                        hud.Close();
                    };
                    hud.Shown += (s, e) => smokeTimer.Start();
                }
                Application.Run(hud);
            }
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            string message = T("StartupFailed") + Environment.NewLine + error.Message;
            try
            {
                File.WriteAllText(StartupLog, DateTimeOffset.Now.ToString("o") + Environment.NewLine + error);
                message += Environment.NewLine + StartupLog;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (!smokeTest)
                MessageBox.Show(message, "Marstek Overlay", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

public sealed class Preferences
{
    public const int DefaultWarningThreshold = 30;
    public string Host = "";
    public string Model;
    public int Port = 30000;
    public int Reserve;
    public bool ReverseBattery;
    public bool ReverseGrid;
    public bool VenusAUpsBypass;
    public int WarningThreshold = DefaultWarningThreshold;
    public bool NotifyLowCharge = true;
    public bool ShowTrayStatus;
    public OverlayLayout Layout;
    public bool ShowTemperature;
    public bool AnimateChargeBar = true;
    public WindowPosition Position;
}

public enum OverlayLayout { Rows, Strip }

public sealed class WindowPosition
{
    public int X;
    public int Y;
}

internal sealed partial class Hud : Form
{
    private static readonly Color Background = Color.FromArgb(17, 20, 22);
    private static readonly Color TextColor = Color.FromArgb(242, 247, 252);
    private static readonly Color Muted = Color.FromArgb(165, 185, 204);
    private static readonly Color Green = Color.FromArgb(79, 222, 171);
    private static readonly Color Amber = Color.FromArgb(255, 184, 80);
    private static readonly Color Red = Color.FromArgb(255, 111, 131);
    private static readonly string SettingsFile = Path.Combine(Program.Data, "windows-settings.json");

    private readonly Timer timer = new Timer { Interval = 80 };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly ToolStripMenuItem clickItem;
    private readonly Queue<Tuple<DateTime, double>> discharge = new Queue<Tuple<DateTime, double>>();
    private readonly Preferences settings;
    private Reading reading;
    private StationModel ActiveModel => reading?.Model ?? StationModels.Parse(settings.Model);
    private double? averageDischarge;
    private bool demo, pending, clickThrough, retryScheduled;
    private int demoIndex, generation;
    private DateTime nextPoll, lastSample;
    private string statusKey = "ConnectMenu";
    private DateTime lastUpdate;
    private Point? dragOrigin;

    public Hud(bool startDemo)
    {
        settings = LoadSettings();
        demo = startDemo;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Opacity = 0.96;
        BackColor = Background;
        Text = "Marstek Overlay";
        SizeChanged += (s, e) => {
            if (ClientSize.Width < 1 || ClientSize.Height < 1) return;
            using (var outline = RoundedRectangle(0, 0, ClientSize.Width, ClientSize.Height, Device(16)))
                Region = new Region(outline);
        };
        ClientSize = HudSize(false);
        StartPosition = FormStartPosition.Manual;
        Point? savedPosition = settings.Position == null ? (Point?)null :
            new Point(settings.Position.X, settings.Position.Y);
        var savedScreen = savedPosition.HasValue ? Screen.AllScreens.FirstOrDefault(
            screen => screen.WorkingArea.Contains(savedPosition.Value)) : null;
        Rectangle work = (savedScreen ?? Screen.PrimaryScreen).WorkingArea;
        Point preferred = savedScreen != null ? savedPosition.Value :
            new Point(work.Right - Width - Device(24), work.Top + Device(24));
        Location = new Point(Math.Max(work.Left, Math.Min(preferred.X, work.Right - Width)),
                             Math.Max(work.Top, Math.Min(preferred.Y, work.Bottom - Height)));
        AddMenu("AppSettings", OpenSettings);
        AddMenu("Show", Reveal);
        AddMenu("Hide", Hide);
        clickItem = AddMenu("PassClicks", () => SetClickThrough(!clickThrough));
        AddMenu("ConnectMenu", Configure);
        AddAppearanceMenu();
        AddMenu("WarningSettings", ConfigureWarnings);
        AddMenu("StatsMenu", ShowStatistics);
        AddMenu("BatteryDiagnostics", () => OpenEditor("BatteryDiagnostics"));
        AddMenu("CopyApiReading", CopyApiReading);
        AddMenu("Demo", () => SwitchMode(!demo));
        AddMenu("LanguageMenu", ChangeLanguage);
        AddMenu("UpdateFromFile", UpdateFromFile);
        AddMenu("About", () => MessageBox.Show(Text + " " + ProductVersion, T("About")));
        menu.Items.Add(new ToolStripSeparator());
        if (string.Equals(Application.ExecutablePath, Installation.App, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Installation.Uninstaller))
            AddMenu("RemoveFromMenu", StartUninstall);
        AddMenu("Exit", Close);
        tray = new NotifyIcon { Icon = SystemIcons.Information, Text = "Marstek Overlay",
            Visible = true, ContextMenuStrip = menu };
        RefreshTray();
        tray.DoubleClick += (s, e) => { SetClickThrough(false); Reveal(); };
        MouseDown += HandleMouseDown;
        MouseMove += HandleMouseMove;
        MouseUp += (s, e) => { if (dragOrigin.HasValue) SaveSettings(); dragOrigin = null; };
        Shown += (s, e) => {
            timer.Start();
            if (!demo && string.IsNullOrEmpty(settings.Host)) BeginInvoke(new Action(Configure));
        };
        FormClosed += (s, e) => { timer.Dispose(); tray.Dispose(); trayBatteryIcon?.Dispose(); menu.Dispose(); };
        timer.Tick += async (s, e) => await TickAsync();
    }

    private ToolStripMenuItem AddMenu(string key, Action action, ToolStripItemCollection items = null)
    {
        var item = new ToolStripMenuItem(T(key)) { Tag = key };
        if (action != null) item.Click += (s, e) => action();
        (items ?? menu.Items).Add(item);
        return item;
    }

    private void ChangeLanguage()
    {
        string selected = ChooseLanguage();
        if (selected == null) return;
        if (!SetLanguage(selected)) statusKey = "SaveError";
        LocalizeMenu(menu.Items);
        RefreshTray();
        Invalidate();
    }

    private static void LocalizeMenu(ToolStripItemCollection items)
    {
        foreach (ToolStripMenuItem item in items.OfType<ToolStripMenuItem>())
        {
            item.Text = T((string)item.Tag);
            if (item.HasDropDownItems) LocalizeMenu(item.DropDownItems);
        }
    }

    private int Device(int value) { return value * DeviceDpi / 96; }

    private string DiagnosticReport()
    {
        var sample = reading;
        var diagnostic = new
        {
            version = ProductVersion,
            capturedAt = DateTimeOffset.Now.ToString("o"),
            status = statusKey,
            demo,
            has_sample = sample != null,
            profile = StationModels.Parse(settings.Model).ToString(),
            port = settings.Port,
            fixed_port = sample?.FixedPort,
            reverse_grid = settings.ReverseGrid,
            reverse_battery = settings.ReverseBattery,
            ups_bypass = settings.VenusAUpsBypass,
            warning_percent = settings.WarningThreshold,
            reserve_percent = settings.Reserve,
            average_discharge_w = averageDischarge,
            minutes_to_warning = settings.Reserve > settings.WarningThreshold ? null : EstimateTo(settings.WarningThreshold),
            layout = settings.Layout.ToString(),
            animate_bar = settings.AnimateChargeBar,
            model = StationModels.Name(ActiveModel),
            observedAt = sample?.ObservedAt?.ToString("o"),
            stale = statusKey == "NoData",
            mode = sample?.Mode,
            bat_soc = sample?.Soc,
            bat_power = sample?.ReportedBattery,
            bat_temp = sample?.BatteryTemperature,
            charg_flag = sample?.ChargeAllowed,
            dischrg_flag = sample?.DischargeAllowed,
            ongrid_power = sample?.ReportedGrid,
            offgrid_power = sample?.Backup,
            pv_power = sample?.ReportedSolar,
            bat_capacity = sample?.ReportedRemaining,
            rated_capacity = sample?.Rated,
            total_grid_input_energy = sample?.GridIn,
            total_load_energy = sample?.Load,
            displayed_grid = sample?.Grid,
            displayed_battery = sample?.Battery,
            grid_estimated = sample?.GridEstimated,
            battery_estimated = sample?.Estimated
        };
        return Program.Json.Serialize(diagnostic);
    }

    private void CopyApiReading()
    {
        try
        {
            Clipboard.SetText(DiagnosticReport());
            MessageBox.Show(T("ApiReadingCopied"), Text);
        }
        catch (ExternalException) { MessageBox.Show(T("ApiReadingCopyError"), Text); }
    }

    private void StartUninstall()
    {
        try
        {
            using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                Installation.Uninstaller, "--uninstall") { UseShellExecute = true, WorkingDirectory = Installation.Folder })) { }
        }
        catch (System.ComponentModel.Win32Exception)
        { MessageBox.Show(T("RemoveLaunchError"), Text); }
    }

    private void UpdateFromFile()
    {
        using (var dialog = new OpenFileDialog { Title = T("UpdateFromFile"),
            Filter = "MarstekOverlaySetup (*.exe)|*.exe", CheckFileExists = true, RestoreDirectory = true })
        {
            if (dialog.ShowDialog() != DialogResult.OK) return;
            try
            {
                if (!string.Equals(Path.GetExtension(dialog.FileName), ".exe", StringComparison.OrdinalIgnoreCase) ||
                    System.Reflection.AssemblyName.GetAssemblyName(dialog.FileName).Name != "MarstekOverlaySetup")
                {
                    MessageBox.Show(T("InvalidUpdate"), Text);
                    return;
                }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) {
                    UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(dialog.FileName)
                });
            }
            catch (Exception error) when (error is IOException || error is BadImageFormatException ||
                                          error is UnauthorizedAccessException || error is System.Security.SecurityException)
            { MessageBox.Show(T("InvalidUpdate"), Text); }
            catch (System.ComponentModel.Win32Exception error) when (error.NativeErrorCode == 1223) { }
            catch (System.ComponentModel.Win32Exception error)
            { MessageBox.Show(error.Message, Text); }
        }
    }

    private static Preferences LoadSettings()
    {
        try
        {
            var preferences = Program.Json.Deserialize<Preferences>(File.ReadAllText(SettingsFile)) ?? new Preferences();
            // Existing installations only offered Venus A through discovery.
            if (preferences.Model == null && !string.IsNullOrWhiteSpace(preferences.Host))
                preferences.Model = StationModel.VenusA.ToString();
            if (preferences.WarningThreshold < 1 || preferences.WarningThreshold > 99)
                preferences.WarningThreshold = Preferences.DefaultWarningThreshold;
            return preferences;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is ArgumentException || error is InvalidOperationException)
        { return new Preferences(); }
    }

    private void SaveSettings()
    {
        settings.Position = new WindowPosition { X = Location.X, Y = Location.Y };
        try { File.WriteAllText(SettingsFile, Program.Json.Serialize(settings)); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        { statusKey = "SaveError"; }
    }

    private void Reveal() { Show(); TopMost = true; }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int style);

    private void SetClickThrough(bool enabled)
    {
        const int extendedStyle = -20, transparent = 0x20;
        int style = GetWindowLong(Handle, extendedStyle);
        SetWindowLong(Handle, extendedStyle, enabled ? style | transparent : style & ~transparent);
        clickThrough = enabled;
        clickItem.Checked = enabled;
    }

    private void HandleMouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right ||
            (e.Button == MouseButtons.Left && e.X >= ClientSize.Width - Device(37) && e.Y < Device(27)))
            OpenSettings();
        else if (e.Button == MouseButtons.Left)
            dragOrigin = e.Location;
    }

    private void HandleMouseMove(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && dragOrigin.HasValue)
            Location = new Point(Cursor.Position.X - dragOrigin.Value.X, Cursor.Position.Y - dragOrigin.Value.Y);
    }

    private void SwitchMode(bool useDemo)
    {
        demo = useDemo;
        generation++;
        nextPoll = DateTime.MinValue;
        reading = null;
        averageDischarge = null;
        retryScheduled = false;
        lowChargeNotified = false;
        discharge.Clear();
        statusKey = demo ? "Demo" : "ConnectMenu";
        RefreshTray();
        ResizeHud();
    }

    private void Configure()
    {
        OpenEditor("ConnectMenu");
    }

    private void ConnectionEditor(Control host, Action done)
    {
            var form = host;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12),
                AutoScroll = true };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            var ip = new TextBox { Text = settings.Host, Dock = DockStyle.Fill };
            var port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Max(1, Math.Min(65535, settings.Port)) };
            var model = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var models = (StationModel[])Enum.GetValues(typeof(StationModel));
            model.Items.AddRange(models.Select(option => option == StationModel.Auto ? T("AutoModel") :
                StationModels.Name(option) + (StationModels.Experimental(option) ? " · " + T("ExperimentalModel") : ""))
                .ToArray());
            model.SelectedIndex = (int)StationModels.Parse(settings.Model);
            var find = new Button { Text = T("FindStation"), AutoSize = true };
            var found = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
                Enabled = false };
            var searchStatus = new Label { AutoSize = true, MaximumSize = new Size(395, 0) };
            var reserve = new NumericUpDown { Minimum = 0, Maximum = 99, Value = Math.Max(0, Math.Min(99, settings.Reserve)) };
            var reverseBattery = new CheckBox { Checked = settings.ReverseBattery, AutoSize = true };
            var reverseGrid = new CheckBox { Checked = settings.ReverseGrid, AutoSize = true };
            var upsBypass = new CheckBox { Checked = settings.VenusAUpsBypass, AutoSize = true };
            foreach (var row in new[] { Tuple.Create(T("StationIP"), (Control)ip),
                Tuple.Create(T("Port"), (Control)port), Tuple.Create(T("StationModel"), (Control)model),
                Tuple.Create(T("FoundStations"), (Control)found),
                Tuple.Create(T("Reserve"), (Control)reserve),
                Tuple.Create(T("ReverseBattery"), (Control)reverseBattery),
                Tuple.Create(T("ReverseGrid"), (Control)reverseGrid), Tuple.Create(T("VenusAUpsBypass"), (Control)upsBypass) })
            {
                layout.Controls.Add(new Label { Text = row.Item1, AutoSize = true, Anchor = AnchorStyles.Left });
                layout.Controls.Add(row.Item2);
            }
            var apply = new Button { Text = T("Connect"), AutoSize = true };
            apply.Click += (s, e) => {
                IPAddress parsed;
                if (!IPAddress.TryParse(ip.Text.Trim(), out parsed) ||
                    parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    MessageBox.Show(form, T("InvalidIP"), "Marstek");
                    return;
                }
                settings.Host = parsed.ToString();
                settings.Port = (int)port.Value;
                settings.Model = models[model.SelectedIndex].ToString();
                settings.Reserve = (int)reserve.Value;
                settings.ReverseBattery = reverseBattery.Checked;
                settings.ReverseGrid = reverseGrid.Checked;
                settings.VenusAUpsBypass = upsBypass.Checked;
                SaveSettings();
                SwitchMode(false);
                done();
            };
            found.SelectionChangeCommitted += (s, e) => {
                if (found.SelectedItem is DiscoveredStation selected)
                {
                    ip.Text = selected.Address.ToString();
                    model.SelectedIndex = (int)selected.Model;
                }
            };
            port.ValueChanged += (s, e) => {
                found.Items.Clear();
                found.Enabled = false;
                searchStatus.Text = "";
            };
            find.Click += async (s, e) => {
                int requestedPort = (int)port.Value;
                found.Items.Clear();
                found.Enabled = false;
                find.Enabled = false;
                searchStatus.Text = T("SearchingStation");
                try
                {
                    var stations = await Telemetry.Discover(requestedPort);
                    if (form.IsDisposed || (int)port.Value != requestedPort) return;
                    found.Items.AddRange(stations);
                    found.Enabled = stations.Length > 0;
                    if (stations.Length == 1 && string.IsNullOrWhiteSpace(ip.Text))
                    {
                        found.SelectedIndex = 0;
                        ip.Text = stations[0].Address.ToString();
                        model.SelectedIndex = (int)stations[0].Model;
                        searchStatus.Text = T("StationReady");
                    }
                    else searchStatus.Text = stations.Length == 0 ? T("NoStationFound") : T("SelectStation");
                }
                catch (System.Net.NetworkInformation.NetworkInformationException)
                {
                    if (!form.IsDisposed && (int)port.Value == requestedPort)
                        searchStatus.Text = T("NoStationFound");
                }
                finally
                {
                    if (!form.IsDisposed) find.Enabled = true;
                }
            };
            layout.Controls.Add(find);
            layout.Controls.Add(apply);
            layout.Controls.Add(searchStatus);
            layout.SetColumnSpan(searchStatus, 2);
            form.Controls.Add(layout);
            if (string.IsNullOrWhiteSpace(ip.Text)) find.PerformClick();
    }

    private async System.Threading.Tasks.Task TickAsync()
    {
        if (Visible && animateEnergy && statusKey != "NoData" && reading != null &&
            (GridRouteDirection(reading) != 0 || HasBackupFlow(reading) ||
             (settings.AnimateChargeBar && reading.Soc > 0 && EnergyDirection(reading.Battery) != 0)))
            Invalidate(new Rectangle(0, Device(29), ClientSize.Width, Device(107)));
        if (pending || DateTime.UtcNow < nextPoll) return;
        nextPoll = DateTime.UtcNow.AddSeconds(demo ? 6 : StationModels.SlowPolling(ActiveModel) ? 30 : 5);
        if (demo)
        {
            var samples = new[] {
                new Reading { Model = StationModel.VenusA, Soc = 49, Remaining = 1020, Rated = 2080, Grid = 0, Battery = -33, Backup = 33 },
                new Reading { Model = StationModel.VenusD, Soc = 76, Remaining = 1581, Rated = 2080, Grid = -430, Battery = 320, Backup = 90 },
                new Reading { Model = StationModel.VenusE3, Soc = 30, Remaining = 624, Rated = 2080, Grid = 0, Battery = -260, Backup = 248 }
            };
            discharge.Clear();
            UpdateReading(samples[demoIndex++ % samples.Length]);
            return;
        }
        IPAddress ip;
        if (!IPAddress.TryParse(settings.Host, out ip))
        {
            statusKey = "NeedsConnection";
            Invalidate();
            return;
        }

        int requestGeneration = generation;
        pending = true;
        try
        {
            var response = await Telemetry.Read(new IPEndPoint(ip, settings.Port),
                settings.ReverseBattery ? -1 : 1, settings.ReverseGrid ? -1 : 1,
                StationModels.Parse(settings.Model), reading?.FixedPort, settings.VenusAUpsBypass);
            if (!IsDisposed && generation == requestGeneration)
            {
                if (StationModels.SlowPolling(response.Model)) nextPoll = DateTime.UtcNow.AddSeconds(30);
                UpdateReading(response);
            }
        }
        catch (Exception error) when (error is TimeoutException || error is System.Net.Sockets.SocketException ||
                                      error is FormatException || error is ArgumentException ||
                                      error is InvalidOperationException)
        {
            if (!IsDisposed && generation == requestGeneration)
            {
                if (!retryScheduled)
                {
                    retryScheduled = true;
                    nextPoll = DateTime.UtcNow.AddSeconds(StationModels.SlowPolling(ActiveModel) ? 10 : 1);
                }
                else
                {
                    averageDischarge = null;
                    discharge.Clear();
                    statusKey = "NoData";
                    RefreshTray();
                    Invalidate();
                }
            }
        }
        finally { pending = false; }
    }

    private void UpdateReading(Reading next)
    {
        reading = next;
        retryScheduled = false;
        averageDischarge = null;
        DateTime now = DateTime.UtcNow;
        if (next.Battery < -1)
        {
            discharge.Enqueue(Tuple.Create(now, -next.Battery.Value));
            while (discharge.Peek().Item1 < now.AddMinutes(-1)) discharge.Dequeue();
            averageDischarge = discharge.Average(value => value.Item2);
        }
        else discharge.Clear();
        lastUpdate = next.ObservedAt ?? DateTime.Now;
        statusKey = demo ? "Demo" : "Updated";
        if (!demo && now >= lastSample.AddMinutes(1)) RecordSample(now);
        RefreshTray();
        NotifyIfLowCharge();
        ResizeHud();
    }

    private void ResizeHud()
    {
        var size = HudSize(reading != null && reading.Soc <= settings.WarningThreshold);
        if (size != ClientSize)
        {
            Rectangle work = Screen.FromRectangle(Bounds).WorkingArea;
            ClientSize = size;
            Location = new Point(Math.Max(work.Left, Math.Min(Left, work.Right - Width)),
                                 Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }
        Invalidate();
    }

    private double? EstimateTo(int threshold)
    {
        return averageDischarge.HasValue ? Telemetry.Minutes(reading, averageDischarge.Value, threshold) : null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.ScaleTransform(DeviceDpi / 96f, DeviceDpi / 96f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        PaintHud(g, reading ?? new Reading());
    }

    private static void Fill(Graphics g, float x, float y, float w, float h, Color color)
    {
        using (var brush = new SolidBrush(color)) g.FillRectangle(brush, x, y, w, h);
    }

    private static void Write(Graphics g, string value, float x, float y, float size, Color color, bool bold = false)
    {
        using (var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(color))
            g.DrawString(value, font, brush, x, y, StringFormat.GenericTypographic);
    }

    private static string FormatTime(double? value)
    {
        if (!value.HasValue) return "—";
        int minutes = (int)Math.Min(int.MaxValue, Math.Round(value.Value));
        if (minutes == 0) return T("UnderMinute");
        if (minutes < 60) return F("Minutes", minutes);
        return F("HoursMinutes", minutes / 60, minutes % 60);
    }
}
