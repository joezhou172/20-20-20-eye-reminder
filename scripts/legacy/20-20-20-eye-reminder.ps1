param(
    [int]$IntervalMinutes = 20,
    [int]$BreakSeconds = 20,
    [int]$SnoozeMinutes = 5,
    [switch]$QuietStartup,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

if ($IntervalMinutes -lt 1) {
    throw 'IntervalMinutes must be 1 or greater.'
}

if ($BreakSeconds -lt 1) {
    throw 'BreakSeconds must be 1 or greater.'
}

if ($SnoozeMinutes -lt 1) {
    throw 'SnoozeMinutes must be 1 or greater.'
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

[System.Windows.Forms.Application]::EnableVisualStyles()

$createdNew = $false
$mutex = New-Object System.Threading.Mutex($true, 'Local\TwentyTwentyTwentyEyeReminder', [ref]$createdNew)

if (-not $createdNew) {
    return
}

try {
    $script:nextReminderAt = (Get-Date).AddMinutes($IntervalMinutes)
    $script:pausedUntil = $null
    $script:isPaused = $false
    $script:breakEndsAt = $null

    function Format-Clock([datetime]$value) {
        return $value.ToString('HH:mm:ss')
    }

    function Format-Remaining([timespan]$span) {
        if ($span.TotalSeconds -lt 0) {
            return '00:00'
        }

        $totalSeconds = [math]::Ceiling($span.TotalSeconds)
        $minutes = [math]::Floor($totalSeconds / 60)
        $seconds = $totalSeconds % 60
        return '{0:00}:{1:00}' -f $minutes, $seconds
    }

    function Schedule-NextReminder {
        $script:nextReminderAt = (Get-Date).AddMinutes($IntervalMinutes)
    }

    function Show-Reminder {
        $script:breakEndsAt = (Get-Date).AddSeconds($BreakSeconds)
        $title = '20-20-20 Eye Reminder'
        $message = "When convenient, look about 6 meters away for $BreakSeconds seconds. This reminder will not steal focus."
        $script:notifyIcon.ShowBalloonTip(12000, $title, $message, [System.Windows.Forms.ToolTipIcon]::Info)
        Schedule-NextReminder
    }

    function Show-Status {
        $now = Get-Date

        if ($script:isPaused -and $script:pausedUntil -and $script:pausedUntil -gt $now) {
            $remaining = Format-Remaining ($script:pausedUntil - $now)
            return "Paused, $remaining left"
        }

        if ($script:breakEndsAt -and $script:breakEndsAt -gt $now) {
            $remainingBreak = Format-Remaining ($script:breakEndsAt - $now)
            return "Resting, $remainingBreak left"
        }

        $remainingNext = Format-Remaining ($script:nextReminderAt - $now)
        return "Next reminder in $remainingNext"
    }

    function Update-TrayText {
        $status = Show-Status
        $text = "20-20-20 Eye Reminder - $status"

        if ($text.Length -gt 63) {
            $text = $text.Substring(0, 63)
        }

        $script:notifyIcon.Text = $text
        $script:statusItem.Text = $status
        $script:resumeItem.Enabled = $script:isPaused
    }

    $script:notifyIcon = New-Object System.Windows.Forms.NotifyIcon
    $script:notifyIcon.Icon = [System.Drawing.SystemIcons]::Information
    $script:notifyIcon.Text = '20-20-20 Eye Reminder'
    $script:notifyIcon.Visible = $true

    $menu = New-Object System.Windows.Forms.ContextMenuStrip

    $script:statusItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $script:statusItem.Enabled = $false
    $menu.Items.Add($script:statusItem) | Out-Null

    $menu.Items.Add((New-Object System.Windows.Forms.ToolStripSeparator)) | Out-Null

    $remindNowItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $remindNowItem.Text = 'Remind now'
    $remindNowItem.Add_Click({ Show-Reminder })
    $menu.Items.Add($remindNowItem) | Out-Null

    $snoozeItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $snoozeItem.Text = "Snooze $SnoozeMinutes minutes"
    $snoozeItem.Add_Click({
        $script:isPaused = $true
        $script:pausedUntil = (Get-Date).AddMinutes($SnoozeMinutes)
        Update-TrayText
        $script:notifyIcon.ShowBalloonTip(
            5000,
            '20-20-20 Eye Reminder',
            "Paused for $SnoozeMinutes minutes.",
            [System.Windows.Forms.ToolTipIcon]::Info
        )
    })
    $menu.Items.Add($snoozeItem) | Out-Null

    $pauseHourItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $pauseHourItem.Text = 'Pause 1 hour'
    $pauseHourItem.Add_Click({
        $script:isPaused = $true
        $script:pausedUntil = (Get-Date).AddHours(1)
        Update-TrayText
        $script:notifyIcon.ShowBalloonTip(
            5000,
            '20-20-20 Eye Reminder',
            'Paused for 1 hour.',
            [System.Windows.Forms.ToolTipIcon]::Info
        )
    })
    $menu.Items.Add($pauseHourItem) | Out-Null

    $script:resumeItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $script:resumeItem.Text = 'Resume reminders'
    $script:resumeItem.Add_Click({
        $script:isPaused = $false
        $script:pausedUntil = $null
        Schedule-NextReminder
        Update-TrayText
        $script:notifyIcon.ShowBalloonTip(
            5000,
            '20-20-20 Eye Reminder',
            'Reminders resumed.',
            [System.Windows.Forms.ToolTipIcon]::Info
        )
    })
    $menu.Items.Add($script:resumeItem) | Out-Null

    $menu.Items.Add((New-Object System.Windows.Forms.ToolStripSeparator)) | Out-Null

    $exitItem = New-Object System.Windows.Forms.ToolStripMenuItem
    $exitItem.Text = 'Exit'
    $exitItem.Add_Click({
        $script:notifyIcon.Visible = $false
        [System.Windows.Forms.Application]::Exit()
    })
    $menu.Items.Add($exitItem) | Out-Null

    $script:notifyIcon.ContextMenuStrip = $menu
    $script:notifyIcon.Add_DoubleClick({ Show-Reminder })

    $timer = New-Object System.Windows.Forms.Timer
    $timer.Interval = 1000
    $timer.Add_Tick({
        $now = Get-Date

        if ($script:isPaused) {
            if ($script:pausedUntil -and $script:pausedUntil -le $now) {
                $script:isPaused = $false
                $script:pausedUntil = $null
                Schedule-NextReminder
                $script:notifyIcon.ShowBalloonTip(
                    5000,
                    '20-20-20 Eye Reminder',
                    'Snooze ended. Reminders resumed.',
                    [System.Windows.Forms.ToolTipIcon]::Info
                )
            }

            Update-TrayText
            return
        }

        if ($script:nextReminderAt -le $now) {
            Show-Reminder
        }

        Update-TrayText
    })

    Update-TrayText

    if ($SelfTest) {
        Write-Output 'Self-test passed: Windows Forms loaded, tray menu created, timer configured.'
        return
    }

    if (-not $QuietStartup) {
        $script:notifyIcon.ShowBalloonTip(
            6000,
            '20-20-20 Eye Reminder started',
            "A reminder will appear every $IntervalMinutes minutes. Right-click the tray icon to pause or exit.",
            [System.Windows.Forms.ToolTipIcon]::Info
        )
    }

    $timer.Start()
    [System.Windows.Forms.Application]::Run()
}
finally {
    if ($timer) {
        $timer.Stop()
        $timer.Dispose()
    }

    if ($script:notifyIcon) {
        $script:notifyIcon.Visible = $false
        $script:notifyIcon.Dispose()
    }

    if ($mutex) {
        $mutex.ReleaseMutex()
        $mutex.Dispose()
    }
}
