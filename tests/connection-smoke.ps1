param([Parameter(Mandatory = $true)][string]$OverlayExe)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$server = [Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback, 0))
$hud = $null
try {
    $settings = Join-Path $env:LOCALAPPDATA 'MarstekOverlay\windows-settings.json'
    $port = $server.Client.LocalEndPoint.Port
    Set-Content -LiteralPath $settings -Encoding Ascii -Value ('{"Host":"127.0.0.1","Port":' + $port + '}')

    $type = [Reflection.Assembly]::LoadFile($OverlayExe).GetType('Hud', $true)
    $hud = [Activator]::CreateInstance($type, [object[]]@($false))
    $flags = [Reflection.BindingFlags]'NonPublic,Instance'
    $report = $type.GetMethod('DiagnosticReport', $flags).Invoke($hud, @()) | ConvertFrom-Json
    if ($report.has_sample -ne $false -or $null -ne $report.bat_power -or !$report.version -or !$report.capturedAt) {
        throw 'Missing or misleading diagnostic data before the first station reply.'
    }

    $poll = $type.GetMethod('TickAsync', $flags)
    $nextPoll = $type.GetField('nextPoll', $flags)
    $status = $type.GetField('statusKey', $flags)
    $reading = $type.GetField('reading', $flags)
    $retry = $type.GetField('retryScheduled', $flags)
    $estimate = $type.GetMethod('EstimateTo', $flags)
    $preferences = $type.GetField('settings', $flags).GetValue($hud)
    if ($preferences.WarningThreshold -ne 30 -or !$preferences.NotifyLowCharge -or $preferences.ShowTrayStatus) {
        throw 'The new warning and tray defaults were not applied to an existing settings file.'
    }
    if ($preferences.Layout.ToString() -ne 'Rows' -or !$preferences.AnimateChargeBar) {
        throw 'The appearance defaults were not applied to an existing settings file.'
    }
    $preferences.NotifyLowCharge = $false
    $preferences.ShowTrayStatus = $true
    $tray = $type.GetField('tray', $flags).GetValue($hud)
    if ($preferences.Model -ne 'VenusA') { throw 'Existing settings lost their Venus A profile.' }
    $preferences.Model = 'Auto'
    $parseModel = $type.Assembly.GetType('StationModels', $true).GetMethod('Parse')
    foreach ($entry in @(@('VenusC-aabbccddeeff','VenusC'), @('VNSD-0','VenusD'), @('VNSE3-0','VenusE3'),
        @('VNSEM-0','VenusEMini'), @('Venus E 4.0','VenusE4'), @('Venus E Max','VenusEMax'), @('Venus X','VenusX'))) {
        if ($parseModel.Invoke($null, @($entry[0])).ToString() -ne $entry[1]) {
            throw "Model identifier $($entry[0]) was not recognized."
        }
    }

    function Invoke-Poll([int]$soc = -1, [int]$watts = 33, [int]$remaining = 1020, $mode = $null,
        [string]$stationName = 'VenusA') {
        $nextPoll.SetValue($hud, [DateTime]::MinValue)
        $task = $poll.Invoke($hud, @())
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while (!$task.IsCompleted -and $clock.ElapsedMilliseconds -lt 5000) {
            if ($server.Available -gt 0) {
                $sender = [Net.IPEndPoint]::new([Net.IPAddress]::Any, 0)
                $packet = $server.Receive([ref]$sender)
                if ($soc -ge 0) {
                    $request = [Text.Encoding]::UTF8.GetString($packet) | ConvertFrom-Json
                    $result = @{ bat_soc = $soc; bat_temp = 0; charg_flag = $false; dischrg_flag = $true; bat_power = -$watts; offgrid_power = 27; bat_capacity = $remaining; rated_capacity = 2080 }
                    if ($null -ne $mode) {
                        if ($request.method -eq 'ES.GetStatus') {
                            $result = @{ bat_soc = $soc; ongrid_power = -451; offgrid_power = 167; pv_power = 0 }
                        } elseif ($request.method -eq 'ES.GetMode') {
                            $result = @{ mode = $mode }
                        }
                    }
                    if ($soc -eq 65 -and $mode -eq 'Manual' -and $request.method -eq 'ES.GetStatus') {
                        $result = @{ bat_soc = 65; ongrid_power = 0; offgrid_power = 338; pv_power = 0; bat_cap = 2080 }
                    }
                    if ($soc -eq 100 -and $request.method -eq 'ES.GetStatus') {
                        $result = @{ bat_soc = 100; ongrid_power = 0; offgrid_power = 316; pv_power = 0 }
                        if ($watts -gt 0) { $result.bat_power = -$watts }
                    }
                    if ($soc -eq 64 -and $request.method -eq 'ES.GetStatus') {
                        $result = @{ bat_soc = 64; ongrid_power = -513; offgrid_power = $watts; pv_power = 0 }
                    }
                    if ($stationName -eq 'VenusE3' -or $stationName -eq 'VenusC') {
                        if ($request.method -eq 'ES.GetStatus') {
                            $result = @{ bat_soc = $soc; ongrid_power = -451; bat_cap = 2080 }
                        }
                    }
                    $reply = @{ id = $request.id; result = $result; src = "$stationName-aabbccddeeff" } | ConvertTo-Json -Compress
                    $bytes = [Text.Encoding]::UTF8.GetBytes($reply)
                    [void]$server.Send($bytes, $bytes.Length, $sender)
                }
            }
            [Windows.Forms.Application]::DoEvents()
            Start-Sleep -Milliseconds 10
        }
        if (!$task.IsCompleted) { throw 'Station poll did not finish.' }
        $task.GetAwaiter().GetResult()
    }

    Invoke-Poll 49
    if ($status.GetValue($hud) -ne 'Updated' -or $reading.GetValue($hud).Soc -ne 49) {
        throw 'The initial station reading was not displayed.'
    }
    $diag = $reading.GetValue($hud)
    if ($diag.BatteryTemperature -ne 0 -or $diag.ChargeAllowed -ne $false -or $diag.DischargeAllowed -ne $true) {
        throw 'Battery diagnostics lost zero temperature or a permission flag.'
    }
    if ($tray.Text -notmatch '49%' -or !$tray.Text.Contains(([string][char]0x2212 + "33")) -or $tray.Text -notmatch '27' -or
        $null -eq $type.GetField('trayBatteryIcon', $flags).GetValue($hud)) {
        throw 'The tray icon did not show charge, battery power and backup load.'
    }
    if ([Math]::Abs($estimate.Invoke($hud, @(30)) - 720) -gt 0.001 -or
        [Math]::Abs($estimate.Invoke($hud, @(12)) - 1400.7272727) -gt 0.001) {
        throw 'The estimates to the warning and discharge thresholds are incorrect.'
    }
    Invoke-Poll
    if (!$retry.GetValue($hud) -or $status.GetValue($hud) -ne 'Updated' -or $reading.GetValue($hud).Soc -ne 49) {
        throw 'A dropped reply interrupted live readings instead of scheduling a retry.'
    }
    Invoke-Poll
    if ($status.GetValue($hud) -ne 'NoData' -or $reading.GetValue($hud).Soc -ne 49) {
        throw 'The overlay cleared the last reading when it lost contact.'
    }
    if ($null -ne $estimate.Invoke($hud, @(30))) { throw 'Stale telemetry was used for a live estimate.' }
    Invoke-Poll 48 300 998
    if ($retry.GetValue($hud) -or $status.GetValue($hud) -ne 'Updated' -or $reading.GetValue($hud).Soc -ne 48) {
        throw 'The overlay did not recover when the station replied again.'
    }
    if ([Math]::Abs($estimate.Invoke($hud, @(30)) - 74.8) -gt 0.001) {
        throw 'The time estimate did not reflect the new discharge power.'
    }
    Invoke-Poll 30 300 624
    if ($estimate.Invoke($hud, @(30)) -ne 0) { throw 'The reached warning threshold still has a countdown.' }
    Write-Host 'Verified retry, automatic recovery, and runtime estimates at 33 W and 300 W.'

    $preferences.WarningThreshold = 45
    $preferences.NotifyLowCharge = $true
    $sample = $reading.GetValue($hud)
    $shouldNotify = $type.GetMethod('ShouldNotifyLowCharge', $flags)
    $sample.Soc = 45
    if (!$shouldNotify.Invoke($hud, @($sample)) -or $shouldNotify.Invoke($hud, @($sample))) {
        throw 'The selected warning threshold did not trigger exactly once.'
    }
    $sample.Soc = 46
    [void]$shouldNotify.Invoke($hud, @($sample))
    $sample.Soc = 45
    if ($shouldNotify.Invoke($hud, @($sample))) { throw 'The warning repeated near the threshold.' }
    $sample.Soc = 47
    [void]$shouldNotify.Invoke($hud, @($sample))
    $sample.Soc = 45
    if (!$shouldNotify.Invoke($hud, @($sample))) { throw 'The warning did not reset after charging.' }
    $type.GetMethod('SaveSettings', $flags).Invoke($hud, @())
    $saved = Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
    if ($saved.WarningThreshold -ne 45 -or !$saved.NotifyLowCharge -or !$saved.ShowTrayStatus) {
        throw 'The warning and tray settings were not saved.'
    }
    Write-Host 'Verified selectable warning, reset behavior, tray telemetry and preference persistence.'

    Invoke-Poll 100 0 2080 'Manual'
    $sample = $reading.GetValue($hud)
    if ($sample.Grid -ne -316 -or $sample.Battery -ne 0 -or !$sample.GridEstimated -or !$sample.Estimated -or
        $null -ne $estimate.Invoke($hud, @(30))) { throw 'Full Venus A bypass showed false discharge.' }
    Invoke-Poll 100 316 2080 'Manual'
    $sample = $reading.GetValue($hud)
    if ($sample.Battery -ne -316 -or $sample.Estimated) { throw 'Full SOC masked measured discharge.' }
    Invoke-Poll 65 0 1352 'Manual'
    $sample = $reading.GetValue($hud)
    $direction = $type.GetMethod('EnergyDirection', [Reflection.BindingFlags]'Static,NonPublic')
    if ($sample.Battery -ne -338 -or !$sample.Estimated -or $null -eq $estimate.Invoke($hud, @(30)) -or
        $direction.Invoke($null, @($sample.Battery)) -ne -1) {
        throw 'The first Venus A sample must activate discharge animation and reserve forecast.'
    }
    foreach ($loadWatts in 380,391) {
        Invoke-Poll 64 $loadWatts 1352 'Manual'
        $sample = $reading.GetValue($hud)
        if ($sample.Grid -ne (-513 - $loadWatts) -or $sample.Battery -ne 513 -or !$sample.GridEstimated) {
            throw 'Venus A confirmed UPS bypass counted outlet load against charger power.'
        }
    }
    Invoke-Poll 64 391 1352 $null
    $sample = $reading.GetValue($hud)
    if ($sample.Grid -ne -904 -or $sample.Battery -ne 513 -or !$sample.GridEstimated) {
        throw 'Missing mode interrupted automatic Venus A bypass accounting.'
    }
    Invoke-Poll 99 0 2050 'Ups'
    $sample = $reading.GetValue($hud)
    if ($sample.Grid -ne -618 -or $sample.Battery -ne 451 -or $sample.Backup -ne 167 -or
        !$sample.GridEstimated -or !$sample.Estimated -or $sample.ReportedGrid -ne -451 -or
        $sample.ReportedRemaining -ne 2050 -or $null -eq $sample.ObservedAt) {
        throw 'UPS charging power or its raw API snapshot did not match the expected readings.'
    }
    Invoke-Poll 99 0 2050 4
    $sample = $reading.GetValue($hud)
    if ($sample.Grid -ne -618 -or $sample.Battery -ne 451) {
        throw 'Numeric UPS mode was not recognized.'
    }
    Invoke-Poll 99 0 2050 'Auto'
    $sample = $reading.GetValue($hud)
    if ($sample.Grid -ne -451 -or $sample.Battery -ne 284 -or $sample.GridEstimated) {
        throw 'Non-UPS charging unexpectedly used the UPS calculation.'
    }
    Invoke-Poll 99 0 2050 $null 'VenusE3'
    $sample = $reading.GetValue($hud)
    if ($sample.Model.ToString() -ne 'VenusE3' -or $sample.Grid -ne -451 -or $sample.Battery -ne 451 -or
        $sample.GridEstimated -or $null -ne $sample.Backup) {
        throw 'The AC-only profile did not handle unavailable solar and backup values.'
    }
    Invoke-Poll 99 0 2050 $null 'VenusC'
    if ($reading.GetValue($hud).Model.ToString() -ne 'VenusC' -or
        ($nextPoll.GetValue($hud) - [DateTime]::UtcNow).TotalSeconds -lt 25) {
        throw 'The Venus C profile did not select the slower poll interval.'
    }
    function Paint-Overlay {
        $bitmap = [Drawing.Bitmap]::new($hud.ClientSize.Width, $hud.ClientSize.Height)
        try {
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            try {
                $paintArgs = [Windows.Forms.PaintEventArgs]::new($graphics, $hud.ClientRectangle)
                $type.GetMethod('OnPaint', $flags).Invoke($hud, @($paintArgs))
            } finally { $graphics.Dispose() }
        } finally { $bitmap.Dispose() }
    }

    Invoke-Poll 49
    $rowsSize = $hud.ClientSize
    Paint-Overlay
    $menu = $type.GetField('menu', $flags).GetValue($hud)
    $appearance = $menu.Items | Where-Object Tag -eq 'Appearance'
    $rowsItem = $appearance.DropDownItems | Where-Object Tag -eq 'CompactRows'
    $stripItem = $appearance.DropDownItems | Where-Object Tag -eq 'ThinStrip'
    $animationItem = $appearance.DropDownItems | Where-Object Tag -eq 'AnimateChargeBar'
    $stripItem.PerformClick()
    if (!$stripItem.Checked -or $rowsItem.Checked -or $hud.ClientSize.Width -le $rowsSize.Width -or
        $hud.ClientSize.Height -ge $rowsSize.Height) { throw 'Switching to Thin strip did not resize the overlay.' }
    Invoke-Poll 99 0 2050 'Ups'
    Paint-Overlay
    $animationItem.PerformClick()
    Paint-Overlay
    $loadSettings = $type.GetMethod('LoadSettings', [Reflection.BindingFlags]'NonPublic,Static')
    $restored = $loadSettings.Invoke($null, @())
    if ($animationItem.Checked -or $restored.AnimateChargeBar -or $restored.Layout.ToString() -ne 'Strip') {
        throw 'The layout or animation preference did not persist.'
    }
    $rowsItem.PerformClick()
    if (!$rowsItem.Checked -or $stripItem.Checked -or $hud.ClientSize -ne $rowsSize) {
        throw 'Switching back to Compact rows did not restore its dimensions.'
    }
    $type.GetMethod('OpenSettings', $flags).Invoke($hud, @())
    $window = $type.GetField('settingsWindow', $flags).GetValue($hud)
    function Find-SettingControl($parent, $predicate) {
        foreach ($child in $parent.Controls) {
            if (& $predicate $child) { return $child }
            $result = Find-SettingControl $child $predicate
            if ($null -ne $result) { return $result }
        }
    }
    foreach ($choice in @($rowsItem, $stripItem)) {
        $button = Find-SettingControl $window { param($c) $c.AccessibleName -eq $choice.Text }
        $button.PerformClick()
        [Windows.Forms.Application]::DoEvents()
        $stage = Find-SettingControl $window { param($c) $c.GetType().Name -eq 'PreviewSurface' }
        if (!$stage -or $stage.Width -lt $hud.Width) { throw 'The preview cannot fit the actual HUD.' }
        $stage.Parent.AutoScrollPosition = [Drawing.Point]::Empty
        $preview = [Drawing.Bitmap]::new($stage.Width, $stage.Height)
        try {
            $stage.DrawToBitmap($preview, $stage.ClientRectangle)
            $bounds = [Drawing.Rectangle]::new([int](($stage.Width - $hud.Width) / 2), [int](($stage.Height - $hud.Height) / 2), $hud.Width, $hud.Height)
            $layout = $preview.Clone($bounds, $preview.PixelFormat)
            try { $layout.Save((Join-Path $env:RUNNER_TEMP ($choice.Tag + '.png')), [Drawing.Imaging.ImageFormat]::Png) }
            finally { $layout.Dispose() }
        } finally { $preview.Dispose() }
        if ($choice -ne $stripItem) { continue }
        $capture = [Drawing.Bitmap]::new($window.ClientSize.Width, $window.ClientSize.Height)
        try {
            # Capture the app's client controls without the native non-client frame added by Form.DrawToBitmap.
            foreach ($child in $window.Controls) {
                if ($child.Visible) { $child.DrawToBitmap($capture, $child.Bounds) }
            }
            $capture.Save((Join-Path $env:RUNNER_TEMP 'Settings.png'), [Drawing.Imaging.ImageFormat]::Png)
        } finally { $capture.Dispose() }
    }
    $window.Close()
    Write-Host 'Verified both overlay layouts, their paint paths, and appearance preference persistence.'

    Write-Host 'Verified the UPS sample from the report and that other modes keep their existing calculation.'
} finally {
    if ($null -ne $hud) { $hud.Dispose() }
    $server.Dispose()
}
