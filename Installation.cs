using System;
using System.IO;

internal static class Installation
{
    internal static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Marstek Overlay");
    internal static readonly string App = Path.Combine(Folder, "MarstekOverlay.exe");
    internal static readonly string Uninstaller = Path.Combine(Folder, "MarstekOverlaySetup.exe");
}
