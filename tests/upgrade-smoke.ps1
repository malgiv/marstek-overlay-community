param([Parameter(Mandatory = $true)][string]$SetupExe)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies System.Windows.Forms -TypeDefinition @'
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;

public static class UpgradeDialog
{
    public static void ConfirmUpgrade(string setupExe)
    {
        var setup = Assembly.LoadFile(setupExe).GetType("Setup", true);
        var main = setup.GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static);
        bool clicked = false;
        var clock = Stopwatch.StartNew();
        using (var timer = new Timer { Interval = 100 })
        {
            timer.Tick += (sender, args) =>
            {
                foreach (Form form in Application.OpenForms)
                {
                    if (form.Text != "Marstek Overlay") continue;
                    foreach (Control control in form.Controls)
                    {
                        var button = control as Button;
                        if (button == null || button.Text != "Update") continue;
                        timer.Stop();
                        clicked = true;
                        button.PerformClick();
                        return;
                    }
                }
                if (clock.ElapsedMilliseconds >= 10000)
                {
                    timer.Stop();
                    while (Application.OpenForms.Count > 0)
                        Application.OpenForms[0].Close();
                }
            };
            timer.Start();
            main.Invoke(null, new object[] { new string[0] });
        }
        if (!clicked) throw new InvalidOperationException("The installer did not show Update.");
    }
}
'@

$baseline = Join-Path $env:RUNNER_TEMP 'Marstek 1.5'
$archive = "$baseline.zip"
git archive --format=zip -o $archive v1.5.1
if ($LASTEXITCODE -ne 0) { throw 'Could not export the previous release.' }
Expand-Archive -LiteralPath $archive -DestinationPath $baseline
dotnet build (Join-Path $baseline 'MarstekOverlaySetup.csproj') --configuration Release -m:1
if ($LASTEXITCODE -ne 0) { throw 'Could not build the previous release.' }

$install = Join-Path $env:LOCALAPPDATA 'Programs\Marstek Overlay'
$data = Join-Path $env:LOCALAPPDATA 'MarstekOverlay'
$oldExe = Join-Path $install 'MarstekOverlay.exe'
$installedSetup = Join-Path $install 'MarstekOverlaySetup.exe'
$settings = Join-Path $data 'windows-settings.json'
$language = Join-Path $data 'language.txt'
$history = Join-Path $data 'history-upgrade-test.csv'
$startup = Join-Path ([Environment]::GetFolderPath('Startup')) 'Marstek Overlay.lnk'
$registry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MarstekOverlay'
New-Item -ItemType Directory -Force -Path $install, $data, (Split-Path -Parent $startup) | Out-Null
Copy-Item (Join-Path $baseline 'bin\MarstekOverlay\Release\net48\MarstekOverlay.exe') $oldExe
Copy-Item (Join-Path $baseline 'bin\MarstekOverlaySetup\Release\net48\MarstekOverlaySetup.exe') $installedSetup
Set-Content -LiteralPath $settings -Encoding Ascii -Value '{"Host":"127.0.0.1","Port":32123,"Reserve":12}'
Set-Content -LiteralPath $language -Encoding Ascii -Value 'en'
Set-Content -LiteralPath $history -Encoding Ascii -Value '1760000000;49;-33;;;'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($startup)
$shortcut.TargetPath = $oldExe
$shortcut.Save()

$old = $null
$new = $null
try {
    $old = Start-Process $oldExe -ArgumentList '--demo' -PassThru
    if (!$old.WaitForInputIdle(10000)) { throw 'The previous overlay did not open.' }
    # This format was serialized by 1.2.0 after saving a window position.
    Set-Content -LiteralPath $settings -Encoding Ascii -Value '{"Host":"127.0.0.1","Port":32123,"Reserve":12,"Position":{"IsEmpty":false,"X":150,"Y":90}}'
    $hashes = Get-FileHash -LiteralPath $settings, $language, $history, $startup

    [UpgradeDialog]::ConfirmUpgrade($SetupExe)
    if (!$old.HasExited) { throw 'Setup did not close the previous overlay.' }
    $expectedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($SetupExe).ProductVersion
    foreach ($binary in @($oldExe, $installedSetup)) {
        if ([Diagnostics.FileVersionInfo]::GetVersionInfo($binary).ProductVersion -ne $expectedVersion) {
            throw "Setup did not install the expected version of $binary."
        }
    }
    if ((Get-ItemProperty -LiteralPath $registry).DisplayVersion -ne $expectedVersion) {
        throw 'Setup did not update the registered version.'
    }
    foreach ($file in $hashes) {
        if ((Get-FileHash -LiteralPath $file.Path).Hash -ne $file.Hash) {
            throw "Setup changed $($file.Path)."
        }
    }
    $new = Get-Process -Name MarstekOverlay -ErrorAction SilentlyContinue | Where-Object Path -eq $oldExe | Select-Object -First 1
    if ($null -eq $new -or !$new.WaitForInputIdle(10000)) {
        throw 'Setup did not reopen the upgraded overlay.'
    }
    Write-Host "Verified upgrade from 1.5.1 to $expectedVersion with settings, history, language and startup preserved."
} finally {
    foreach ($process in @($new, $old)) {
        if ($null -ne $process) {
            if (!$process.HasExited) { $process.Kill() }
            $process.Dispose()
        }
    }
}
