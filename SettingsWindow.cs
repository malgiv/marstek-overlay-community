using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static Localization;

internal sealed partial class Hud
{
    private Form settingsWindow;
    private Action<string> showEditor;

    private void OpenEditor(string key)
    {
        OpenSettings();
        showEditor(key);
    }

    private void OpenSettings()
    {
        if (settingsWindow != null && !settingsWindow.IsDisposed)
        {
            settingsWindow.WindowState = FormWindowState.Normal;
            settingsWindow.Activate();
            return;
        }
        var window = new SettingsFrame {
            Text = "Marstek Overlay · " + T("AppSettings"), BackColor = Background, ForeColor = TextColor,
            StartPosition = FormStartPosition.Manual, Font = SystemFonts.MessageBoxFont
        };
        settingsWindow = window;
        var work = Screen.PrimaryScreen.WorkingArea;
        window.Size = new Size(Math.Min(Device(860), work.Width), Math.Min(Device(555), work.Height));
        window.Location = new Point(work.Left + (work.Width - window.Width) / 2,
            work.Top + (work.Height - window.Height) / 2);

        var nav = new FlowLayoutPanel { Dock = DockStyle.Left, Width = Device(170), Padding = new Padding(Device(12)),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.FromArgb(27, 32, 35) };
        var page = new SettingsPage { Dock = DockStyle.Fill, Padding = new Padding(Device(16)), AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false };
        window.Controls.Add(page);
        window.Controls.Add(nav);
        window.AddTitleBar();
        string[] sections = { "Appearance", "StationSection", "SystemSection" };
        string[][] groups = {
            new[] { "LayoutGroup", "InteractionGroup" },
            new[] { "ConnectionGroup", "MonitoringGroup" },
            new[] { "PreferencesGroup", "MaintenanceGroup" }
        };
        string[][][] actions = {
            new[] { new[] { "CompactRows", "ThinStrip", "AnimateChargeBar", "ShowTemperature" }, new[] { "PassClicks", "Show", "Hide" } },
            new[] { new[] { "BatteryDiagnostics", "ConnectMenu", "CopyApiReading", "Demo" }, new[] { "WarningSettings", "StatsMenu" } },
            new[] { new[] { "LanguageMenu", "About" }, new[] { "UpdateFromFile", "RemoveFromMenu", "Exit" } }
        };
        var cardColor = Color.FromArgb(31, 36, 40);
        var headingFont = new Font(window.Font.FontFamily, 16, FontStyle.Bold);
        var commands = menu.Items.OfType<ToolStripMenuItem>().ToList();
        commands.AddRange(commands.First(item => Equals(item.Tag, "Appearance")).DropDownItems.OfType<ToolStripMenuItem>());
        Button ButtonFor(string label, int width)
        {
            var button = new Button { Text = label, Width = Device(width), Height = Device(35),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 41, 45), ForeColor = TextColor,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }
        var example = new Reading { Model = StationModel.VenusA, BatteryTemperature = 25, Soc = 49, Grid = 0,
            Battery = -33, Backup = 33, Remaining = 1020, Rated = 2080, ObservedAt = DateTime.Now };
        void ShowSection(int index)
        {
            window.Text = "Marstek Overlay · " + T("AppSettings");
            for (int i = 0; i < sections.Length; i++)
            {
                nav.Controls[i].Text = T(sections[i]);
                nav.Controls[i].BackColor = i == index ? Color.FromArgb(41, 62, 56) : nav.BackColor;
                nav.Controls[i].ForeColor = i == index ? Green : TextColor;
            }
            page.SuspendLayout();
            while (page.Controls.Count > 0) page.Controls[0].Dispose();
            page.Controls.Add(new Label { Text = T(sections[index]), AutoSize = true,
                Font = headingFont, ForeColor = TextColor, Margin = new Padding(0, 0, 0, Device(16)) });
            if (index == 0)
            {
                var stage = new PreviewSurface { Height = Device(218), BackColor = Color.FromArgb(13, 16, 18),
                    AccessibleName = T("SamplePreview") };
                page.Controls.Add(stage);
                stage.Paint += (sender, args) => {
                    var g = args.Graphics;
                    float scale = stage.DeviceDpi / 96f;
                    var size = HudSize(example.Soc <= settings.WarningThreshold);
                    g.TranslateTransform((float)Math.Round((stage.Width - HudWidth * scale) / 2),
                        (float)Math.Round((stage.Height - size.Height * stage.DeviceDpi / (float)DeviceDpi) / 2));
                    g.ScaleTransform(scale, scale);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    PaintHud(g, example, true);
                };
                var motion = new Timer { Interval = 80 };
                motion.Tick += (s, e) => { if (window.WindowState != FormWindowState.Minimized) stage.Invalidate(); };
                if (animateEnergy) motion.Start();
                stage.Disposed += (s, e) => motion.Dispose();
                page.Controls.Add(new Label { Text = T("SamplePreview"), AutoSize = true, ForeColor = Muted,
                    Margin = new Padding(3, 2, 3, 10) });
            }
            for (int group = 0; group < groups[index].Length; group++)
            {
                var card = new TableLayoutPanel { BackColor = cardColor, Padding = new Padding(14),
                    AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                    Margin = new Padding(0, 0, 0, 14) };
                card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                page.Controls.Add(card);
                card.Controls.Add(new Label { Text = T(groups[index][group]), ForeColor = Green,
                    AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
                foreach (var key in actions[index][group])
                {
                    if (key == "ThinStrip") continue;
                    var command = commands.FirstOrDefault(item => Equals(item.Tag, key));
                    if (command == null) continue;
                    void Apply(ToolStripMenuItem item)
                    {
                        if (key == "BatteryDiagnostics" || key == "ConnectMenu" || key == "WarningSettings" || key == "LanguageMenu")
                        {
                            showEditor(key);
                            return;
                        }
                        item.PerformClick();
                        if (!window.IsDisposed) ShowSection(index);
                    }
                    bool layout = key == "CompactRows";
                    string label = T(layout ? "DisplayMode" : key).TrimEnd('…');
                    var row = new System.Windows.Forms.Panel { Height = Device(58), Dock = DockStyle.Fill,
                        Margin = Padding.Empty };
                    card.Controls.Add(row);
                    var caption = new Label { Text = label, Dock = DockStyle.Fill, AutoEllipsis = true,
                        TextAlign = ContentAlignment.MiddleLeft };
                    row.Controls.Add(caption);
                    Control editor;
                    if (layout)
                    {
                        var pair = new FlowLayoutPanel { Width = Device(185), WrapContents = false };
                        foreach (string mode in new[] { "CompactRows", "ThinStrip" })
                        {
                            var option = commands.First(item => Equals(item.Tag, mode));
                            var button = ButtonFor(T(mode == "CompactRows" ? "RowsShort" : "StripShort"), 84);
                            button.AccessibleName = T(mode);
                            button.TextAlign = ContentAlignment.MiddleCenter;
                            if (option.Checked) { button.ForeColor = Green; button.BackColor = Color.FromArgb(42, 73, 63); }
                            button.Click += (s, e) => Apply(option);
                            pair.Controls.Add(button);
                        }
                        editor = pair;
                    }
                    else if (key == "ShowTemperature" || key == "AnimateChargeBar" || key == "PassClicks" || key == "Demo")
                    {
                        var toggle = new CheckBox { Width = Device(48), AccessibleName = label,
                            Checked = key == "Demo" ? demo : command.Checked };
                        toggle.Paint += (s, e) => {
                            var g = e.Graphics;
                            g.Clear(cardColor);
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            float h = Device(20), w = Device(38), x = toggle.Width - w - 3, y = (toggle.Height - h) / 2;
                            using (var track = RoundedRectangle(x, y, w, h))
                            using (var brush = new SolidBrush(toggle.Checked ? Green : LayoutDivider))
                                g.FillPath(brush, track);
                            g.FillEllipse(Brushes.White, toggle.Checked ? x+w-h+3 : x+3, y+3, h-6, h-6);
                            if (toggle.Focused) ControlPaint.DrawFocusRectangle(g, toggle.ClientRectangle);
                        };
                        toggle.FlatStyle = FlatStyle.Flat;
                        toggle.Click += (s, e) => Apply(command);
                        editor = toggle;
                    }
                    else
                    {
                        var button = ButtonFor("›", 44);
                        button.AccessibleName = label;
                        button.TextAlign = ContentAlignment.MiddleCenter;
                        button.Click += (s, e) => Apply(command);
                        caption.Click += (s, e) => Apply(command);
                        editor = button;
                    }
                    if (layout || key == "AnimateChargeBar")
                    {
                        caption.TextAlign = ContentAlignment.TopLeft;
                        caption.Padding = new Padding(0, Device(5), 0, 0);
                        caption.Controls.Add(new Label { Text = T(layout ? "LayoutHint" : "MotionHint"),
                            ForeColor = Muted, Dock = DockStyle.Bottom, Height = Device(31), AutoEllipsis = true });
                    }
                    editor.Dock = DockStyle.Right;
                    row.Controls.Add(editor);
                    row.Controls.Add(new System.Windows.Forms.Panel { Height = 1, Dock = DockStyle.Top, BackColor = LayoutDivider });
                }
            }
            FitCards();
            page.ResumeLayout();
        }
        foreach (var section in sections)
        {
            int index = nav.Controls.Count;
            var button = ButtonFor(T(section), 140);
            button.Click += (s, e) => ShowSection(index);
            nav.Controls.Add(button);
        }
        void FitCards()
        {
            int width = Math.Max(Device(320), page.ClientSize.Width - page.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
            foreach (var stage in page.Controls.OfType<PreviewSurface>()) stage.Width = width;
            foreach (var card in page.Controls.OfType<TableLayoutPanel>())
            {
                card.MaximumSize = new Size(width, 0);
                card.MinimumSize = new Size(width, 0);
            }
        }
        page.ClientSizeChanged += (s, e) => FitCards();
        window.MinimumSize = new Size(Math.Min(work.Width, Device(750)), Math.Min(work.Height, Device(400)));
        showEditor = key => {
            while (page.Controls.Count > 0) page.Controls[0].Dispose();
            page.Controls.Add(new Label { Text = T(key).TrimEnd('…'), AutoSize = true, Font = headingFont });
            var host = new System.Windows.Forms.Panel { Width = Math.Max(Device(360), page.ClientSize.Width - page.Padding.Horizontal - 24),
                Height = Device(key == "ConnectMenu" ? 390 : 170), BackColor = cardColor };
            page.Controls.Add(host);
            Action done = () => ShowSection(key == "LanguageMenu" ? 2 : 1);
            if (key == "BatteryDiagnostics")
            {
                host.Height = Device(260);
                var label = new Label { Dock = DockStyle.Fill, Padding = new Padding(Device(16)) };
                host.Controls.Add(label);
                string Flag(bool? value) => value.HasValue ? T(value.Value ? "Permitted" : "Restricted") : "—";
                void RefreshData()
                {
                    var sample = reading;
                    if (sample?.ObservedAt == null) { label.Text = T("NoApiReading"); return; }
                    string status = F(statusKey == "NoData" ? "LastReading" : "Updated",
                        sample.ObservedAt.Value.ToString("HH:mm:ss", Culture));
                    string power = PowerText(sample.Battery, sample.Estimated);
                    if (sample.Battery > 0) power += " · " + T("Charging");
                    if (sample.Battery < 0) power += " · " + T("Discharging");
                    label.Text = string.Join(Environment.NewLine + Environment.NewLine, new[] {
                        status,
                        T("TempLabel") + "   " + (sample.BatteryTemperature?.ToString("0.#", Culture) ?? "—") + " °C",
                        T("ChargePermission") + "   " + Flag(sample.ChargeAllowed),
                        T("DischargePermission") + "   " + Flag(sample.DischargeAllowed),
                        T("Battery") + "   " + power,
                        T("ModeLabel") + "   " + (sample.Mode ?? "—"),
                        sample.ChargeAllowed == false || sample.DischargeAllowed == false ? T("UnknownCause") : ""
                    });
                }
                RefreshData();
                var refresh = new Timer { Interval = 1000 };
                refresh.Tick += (s, e) => RefreshData();
                host.Disposed += (s, e) => refresh.Dispose();
                refresh.Start();
            }
            else if (key == "ConnectMenu") ConnectionEditor(host, done);
            else if (key == "WarningSettings") WarningEditor(host, done);
            else {
                var list = new ComboBox { Left = 12, Top = 12, Width = Device(210), DropDownStyle = ComboBoxStyle.DropDownList };
                list.Items.AddRange(LanguageNames);
                list.SelectedIndex = Array.IndexOf(Languages, Language);
                list.SelectionChangeCommitted += (s, e) => {
                    SetLanguage(Languages[list.SelectedIndex]);
                    LocalizeMenu(menu.Items);
                    RefreshTray();
                    Invalidate();
                    done();
                };
                host.Controls.Add(list);
            }
        };
        ShowSection(0);
        window.FormClosed += (s, e) => { settingsWindow = null; headingFont.Dispose(); };
        window.Show();
    }
}

internal sealed class SettingsPage : FlowLayoutPanel
{
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr handle, string theme, string subIdList);

    protected override CreateParams CreateParams
    {
        get
        {
            var options = base.CreateParams;
            options.ExStyle |= 0x4000; // WS_EX_LEFTSCROLLBAR
            return options;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!SystemInformation.HighContrast) SetWindowTheme(Handle, "DarkMode_Explorer", null);
    }
}

internal sealed class PreviewSurface : Panel
{
    public PreviewSurface() { DoubleBuffered = true; }
}

internal sealed class SettingsFrame : Form
{
    public SettingsFrame()
    {
        Padding = new Padding(6);
        MaximizedBounds = Screen.PrimaryScreen.WorkingArea;
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int rounded = 2;
        DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
    }

    public void AddTitleBar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 44 * DeviceDpi / 96, BackColor = Color.FromArgb(28, 34, 37) };
        var title = new Label { Padding = new Padding(24 * DeviceDpi / 96, 0, 0, 0), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Text = Text };
        TextChanged += (s, e) => title.Text = Text;
        bar.Controls.Add(title);
        title.MouseDown += (s, e) => {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2) { ToggleMaximize(); return; }
            ReleaseCapture();
            SendMessage(Handle, 0xa1, (IntPtr)2, IntPtr.Zero);
        };
        foreach (var action in new[] { "Minimize", "Maximize", "CloseWindow" })
        {
            var button = new Button { Width = 46 * DeviceDpi / 96, Dock = DockStyle.Right,
                AccessibleName = T(action), FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                BackColor = bar.BackColor };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = action == "CloseWindow" ?
                Color.FromArgb(183, 51, 61) : Color.FromArgb(51, 60, 65);
            button.Paint += (s, e) => {
                var g = e.Graphics;
                var state = g.Save();
                g.TranslateTransform(button.Width / 2f, button.Height / 2f);
                g.ScaleTransform(DeviceDpi / 96f, DeviceDpi / 96f);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var pen = new Pen(ForeColor, 1.35f))
                {
                    if (action == "Minimize") g.DrawLine(pen, -5, 2, 5, 2);
                    else if (action == "CloseWindow")
                    {
                        g.DrawLine(pen, -5, -5, 5, 5);
                        g.DrawLine(pen, -5, 5, 5, -5);
                    }
                    else if (WindowState == FormWindowState.Maximized)
                    {
                        g.DrawLines(pen, new[] { new Point(-3,-4), new Point(-3,-6), new Point(6,-6),
                            new Point(6,3), new Point(4,3) });
                        g.DrawRectangle(pen, -5, -3, 9, 9);
                    }
                    else g.DrawRectangle(pen, -5, -5, 10, 10);
                }
                g.Restore(state);
            };
            Resize += (s, e) => {
                button.AccessibleName = T(action == "Maximize" && WindowState == FormWindowState.Maximized ?
                    "RestoreWindow" : action);
                button.Invalidate();
            };
            button.Click += (s, e) => {
                if (action == "CloseWindow") Close();
                else if (action == "Maximize") ToggleMaximize();
                else WindowState = FormWindowState.Minimized;
            };
            bar.Controls.Add(button);
            button.SendToBack();
        }
        Controls.Add(bar);
        bar.SendToBack();
    }

    private void ToggleMaximize() => WindowState = WindowState == FormWindowState.Maximized ?
        FormWindowState.Normal : FormWindowState.Maximized;

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; }
        base.WndProc(ref m);
        if (m.Msg != 0x84 || WindowState != FormWindowState.Normal) return;
        var p = PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
        bool l = p.X < 6, r = p.X >= ClientSize.Width - 6, t = p.Y < 6, b = p.Y >= ClientSize.Height - 6;
        if (l || r || t || b) m.Result = (IntPtr)(t ? (l ? 13 : r ? 14 : 12) : b ? (l ? 16 : r ? 17 : 15) : l ? 10 : 11);
    }
}
