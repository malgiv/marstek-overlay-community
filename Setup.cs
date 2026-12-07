using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using static Installation;
using static Localization;

internal static class Setup
{
    private const string AppName = "Marstek Overlay";
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MarstekOverlay";
    private static readonly string SetupPath = Assembly.GetExecutingAssembly().Location;
    private static readonly string Shortcut = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    private static readonly string StartupShortcut = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup), AppName + ".lnk");

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool ownsMutex = false;
        using (var instance = new Mutex(false, @"Local\MarstekOverlaySetup"))
        try
        {
            try { ownsMutex = instance.WaitOne(5000); }
            catch (AbandonedMutexException) { ownsMutex = true; }
            if (!ownsMutex) throw new InvalidOperationException(T("SetupBusy"));
            if (args.Length == 2 && args[0] == "--cleanup")
            {
                try
                {
                    using (var parent = Process.GetProcessById(int.Parse(args[1])))
                        if (!parent.WaitForExit(5000)) throw new InvalidOperationException(T("SetupBusy"));
                }
                catch (ArgumentException) { }
                File.Delete(App);
                File.Delete(Uninstaller);
                File.Delete(StartupShortcut);
                File.Delete(Shortcut);
                Registry.CurrentUser.DeleteSubKeyTree(RegistryPath, false);
                if (Directory.Exists(Folder) && Directory.GetFileSystemEntries(Folder).Length == 0)
                    Directory.Delete(Folder);
                return;
            }
            if (args.Length == 1 && args[0] == "--uninstall")
            {
                if (!Confirm(AppName, "RemovePrompt", "Remove", "Cancel", true)) return;
                EnsureClosed(requestClose: true);
                string helper = Path.Combine(Path.GetTempPath(), "MarstekOverlayUninstall-" + Guid.NewGuid() + ".exe");
                File.Copy(SetupPath, helper);
                Process.Start(helper, "--cleanup " + Process.GetCurrentProcess().Id);
                return;
            }

            bool update = File.Exists(App);
            if (update)
            {
                if (!Confirm(AppName, "UpdatePrompt", "Update", "Cancel", false)) return;
            }
            else
            {
                string selectedLanguage = ChooseLanguage();
                if (selectedLanguage == null) return;
                SetLanguage(selectedLanguage, persist: false);
                if (!Confirm(AppName, "InstallPrompt", "Install", "Cancel", false)) return;
                if (!SetLanguage(selectedLanguage)) throw new IOException(T("SaveError"));
            }

            InstallBinaries(update);
            using (var key = Registry.CurrentUser.CreateSubKey(RegistryPath))
            {
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", FileVersionInfo.GetVersionInfo(SetupPath).ProductVersion);
                key.SetValue("DisplayIcon", App);
                key.SetValue("UninstallString", "\"" + Uninstaller + "\" --uninstall");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
            if (!update)
            {
                CreateShortcut(Shortcut);
                if (Confirm(AppName, "StartupPrompt", "Yes", "No", true))
                    CreateShortcut(StartupShortcut);
                else
                    File.Delete(StartupShortcut);
            }
            using (var overlay = Process.Start(new ProcessStartInfo(App) {
                WorkingDirectory = Folder, UseShellExecute = true
            }))
            {
                if (overlay == null || (overlay.WaitForExit(2000) && overlay.ExitCode != 0))
                    throw new InvalidOperationException(T("LaunchAfterSetupFailed"));
            }
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (ownsMutex) instance.ReleaseMutex();
        }
    }

    private static void InstallBinaries(bool update)
    {
        Directory.CreateDirectory(Folder);
        string pendingApp = Path.Combine(Folder, Guid.NewGuid() + ".tmp");
        string pendingSetup = Path.Combine(Folder, Guid.NewGuid() + ".tmp");
        string setupBackup = Path.Combine(Folder, Guid.NewGuid() + ".bak");
        bool replaceSetup = !string.Equals(SetupPath, Uninstaller, StringComparison.OrdinalIgnoreCase);
        bool installedSetup = false;
        try
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MarstekOverlay.exe"))
            using (var file = File.Create(pendingApp)) stream.CopyTo(file);
            if (replaceSetup) File.Copy(SetupPath, pendingSetup);
            EnsureClosed(requestClose: update);
            if (replaceSetup)
            {
                if (File.Exists(Uninstaller)) File.Replace(pendingSetup, Uninstaller, setupBackup);
                else File.Move(pendingSetup, Uninstaller);
                installedSetup = true;
            }
            try
            {
                if (update) File.Replace(pendingApp, App, null);
                else File.Move(pendingApp, App);
            }
            catch
            {
                if (installedSetup)
                {
                    if (File.Exists(setupBackup)) File.Replace(setupBackup, Uninstaller, null);
                    else File.Delete(Uninstaller);
                }
                throw;
            }
            DeleteTemporaryFile(setupBackup);
        }
        finally
        {
            DeleteTemporaryFile(pendingApp);
            DeleteTemporaryFile(pendingSetup);
        }
    }

    private static void DeleteTemporaryFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private delegate bool WindowCallback(IntPtr handle, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr handle, System.Text.StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);

    private static void EnsureClosed(bool requestClose = false)
    {
        foreach (var process in Process.GetProcessesByName("MarstekOverlay"))
        {
            using (process)
            {
                try
                {
                    if (process.HasExited || !string.Equals(process.MainModule.FileName, App, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (requestClose)
                    {
                        EnumWindows((handle, parameter) => {
                            uint owner;
                            GetWindowThreadProcessId(handle, out owner);
                            if (owner != process.Id) return true;
                            var title = new System.Text.StringBuilder(64);
                            GetWindowText(handle, title, title.Capacity);
                            if (title.ToString() != AppName) return true;
                            PostMessage(handle, 0x10, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                            return false;
                        }, IntPtr.Zero);
                        if (process.WaitForExit(5000)) continue;
                    }
                }
                catch (InvalidOperationException) when (process.HasExited) { continue; }
                catch (System.ComponentModel.Win32Exception) when (process.HasExited) { continue; }
                throw new InvalidOperationException(T("CloseFirst"));
            }
        }
    }

    private static void CreateShortcut(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null,
            shell, new object[] { path });
        shortcut.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { App });
        shortcut.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Folder });
        shortcut.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
    }
}
