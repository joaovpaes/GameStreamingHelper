# Moonlight on the tablet, for tablet_adb.ps1: which screen is in front, its lists, and starting, pausing, resuming and ending the stream the way a
# person does. Only functions.

# ---- Moonlight screens ------------------------------------------------------------------------------------------------

# Which Moonlight screen is in front: Game (the stream), AppView (the PC's apps), PcView (the PCs), or '' (none).
function Get-MoonlightScreen {
    $m = [regex]::Match((Invoke-Shell 'dumpsys activity activities'), 'ResumedActivity.*?com\.limelight/\.(\w+)')
    if ($m.Success) { return $m.Groups[1].Value } else { return '' }
}
function Wait-MoonlightScreen([string]$Pattern, [int]$TimeoutSeconds = 8) {
    $until = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        if ((Get-MoonlightScreen) -match $Pattern) { return $true }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $until)
    return $false
}

# Screen of the tablet as uiautomator sees it: text, id and center of each node.
function Get-UiNodes {
    Invoke-Shell 'uiautomator dump /sdcard/sh-ui.xml' | Out-Null
    [xml]$doc = Invoke-Shell 'cat /sdcard/sh-ui.xml'
    Invoke-Shell 'rm /sdcard/sh-ui.xml' | Out-Null
    foreach ($n in $doc.SelectNodes('//node')) {
        if ($n.bounds -match '\[(\d+),(\d+)\]\[(\d+),(\d+)\]') {
            [pscustomobject]@{
                Text = $n.text; Id = $n.'resource-id'
                X = [int](([int]$Matches[1] + [int]$Matches[3]) / 2); Y = [int](([int]$Matches[2] + [int]$Matches[4]) / 2)
            }
        }
    }
}
function Find-UiNode([string]$Pattern, [int]$TimeoutMs = 6000) {
    $until = (Get-Date).AddMilliseconds($TimeoutMs)
    do {
        $node = Get-UiNodes | Where-Object { "$($_.Text)|$($_.Id)" -match $Pattern } | Select-Object -First 1
        if ($node) { return $node }
        Start-Sleep -Milliseconds 700
    } while ((Get-Date) -lt $until)
    return $null
}
function Invoke-TapNode($Node, [int]$Hold = 0) {
    if ($Hold -gt 0) { Invoke-Shell "input swipe $($Node.X) $($Node.Y) $($Node.X) $($Node.Y) $Hold" | Out-Null }
    else { Invoke-Shell "input tap $($Node.X) $($Node.Y)" | Out-Null }
}

# Moonlight's app list of this PC, opened the way a person does: open Moonlight (it comes back where it was), tap the PC.
function Open-AppList {
    $screen = Get-MoonlightScreen
    if ($screen -eq 'Game') { throw 'a stream is on screen: pause it first.' }
    if (-not $screen) {
        Invoke-Shell "monkey -p $moonlight -c android.intent.category.LAUNCHER 1" | Out-Null
        if (-not (Wait-MoonlightScreen '^(PcView|AppView)$')) { throw 'Moonlight did not open.' }
    }
    if ((Get-MoonlightScreen) -eq 'PcView') {
        # While Moonlight still looks for the PC (just opened, the network waking up), a tap on it opens the menu of a PC
        # that is off, over the list: close it and tap again.
        $tile = "(?i)^$([regex]::Escape($env:COMPUTERNAME))\|.*grid_text"
        foreach ($try in 1..3) {
            $pc = Find-UiNode $tile
            if (-not $pc) { throw "the PC '$env:COMPUTERNAME' is not in Moonlight's list." }
            Invoke-TapNode $pc
            if (Wait-MoonlightScreen '^AppView$') { break }
            if (-not (Find-UiNode $tile 1500)) { Invoke-Shell 'input keyevent KEYCODE_BACK' | Out-Null; Start-Sleep -Milliseconds 800 }
        }
        if ((Get-MoonlightScreen) -ne 'AppView') { throw "Moonlight did not open the PC's app list." }
    }
    if (-not (Find-UiNode 'grid_(image|text)$' 10000)) { throw "Moonlight's app list is empty (is Sunshine running?)." }
}

# The app's tile in Moonlight's list. With a cover the tile has no text: Moonlight sorts the apps by name, so the
# tile is found by the app's place in Sunshine's apps.json sorted the same way.
function Find-AppTile([string]$Name) {
    $nodes = @(Get-UiNodes)
    $named = $nodes | Where-Object { $_.Id -match 'grid_text$' -and $_.Text -eq $Name } | Select-Object -First 1
    if ($named) { return $named }
    $names = @((Get-Content (Join-Path $SunshineConfig 'apps.json') -Raw | ConvertFrom-Json).apps |
            ForEach-Object { $_.name } | Sort-Object { $_.ToLowerInvariant() })
    $index = [array]::IndexOf($names, $Name)
    $tiles = @($nodes | Where-Object { $_.Id -match 'grid_image$' })
    if ($index -lt 0 -or $tiles.Count -ne $names.Count) { return $null }
    return $tiles[$index]
}

# The stream screen (Moonlight's Game activity) is in front on the tablet.
function Test-StreamShown { return (Get-MoonlightScreen) -eq 'Game' }
function Wait-StreamShown([int]$TimeoutSeconds = 30) {
    if (-not (Wait-MoonlightScreen '^Game$' $TimeoutSeconds)) {
        throw "stream: not on screen after $TimeoutSeconds s (is Sunshine running?)."
    }
    Start-Sleep -Seconds 2   # the first second of the stream is black
    Write-Host 'stream: on screen'
}

# Whether the PC heard of the stream asked for since $From (Get-TabletClock), by Moonlight's own log. Only "it gave up, and could not connect" is a
# no: with anything else, the PC was asked, and the checks that follow judge what it did.
function Test-PcReached([string]$From) {
    foreach ($look in 1..10) {
        $log = (Invoke-Shell "logcat -d -v brief -t '$From' com.limelight.LimeLog:I System.err:W '*:S'") -join "`n"
        if ($log -match 'Launched new game session|Resumed existing game session') { return $true }
        if ($log -match 'LimeLog.*? failed: \d') { return $log -notmatch 'SocketTimeoutException: failed to connect' }
        Start-Sleep 1
    }
    return $true
}

# Does $Tap, which opens the stream, and waits for its screen. As it opens, the tablet's Wi-Fi goes quiet now and then, for about 1 s; on 2026-12-27 it
# took more than 5 s, and Moonlight gave up with a message (D-E2E-WIFI-PISCA). Then it closes the message and tries once more, as a person would.
function Open-StreamScreen([scriptblock]$Tap) {
    foreach ($try in 1, 2) {
        $from = Get-TabletClock
        & $Tap
        Wait-StreamShown
        if (Test-PcReached $from) { return }
        $ok = Find-UiNode 'android:id/button1'   # Back does not close this message
        if ($ok) { Invoke-TapNode $ok }
        if (-not (Wait-MoonlightScreen '^(AppView|PcView)$')) { throw 'stream: the tablet did not reach the PC, and Moonlight stayed on the message.' }
        $told = 'the tablet did not reach the PC as the stream opened (its Wi-Fi): it was tried once more'
        if ($try -eq 1) { if (Get-Command Note -ErrorAction SilentlyContinue) { Note $told } else { Write-Host "stream: $told" } }
    }
    throw 'stream: the tablet did not reach the PC, twice (its Wi-Fi?).'
}

function Invoke-Stream {
    Invoke-Unlock
    if (Test-StreamShown) { Write-Host 'stream: already on screen'; Wait-PadReady; return }
    if (-not $App) {
        $apps = Join-Path $SunshineConfig 'apps.json'
        $App = @((Get-Content $apps -Raw | ConvertFrom-Json).apps)[0].name
        if (-not $App) { throw "No app in ${apps}: give -App." }
    }
    Save-SessionMark
    Open-StreamScreen {
        Open-AppList
        $node = Find-AppTile $App
        if (-not $node) { throw "stream: no app '$App' in Moonlight's list." }
        $script:streamTappedAt = Get-Date
        Invoke-TapNode $node
        Write-Host "stream: tapped '$App' in Moonlight's list"
    }
    # Nothing is sent before the PC recognizes the controller (it takes a while after the stream starts).
    # tablet_e2e.ps1 sets $script:holdPad to watch the stream's first seconds with no controller (I33).
    if (-not $script:holdPad) { Wait-PadReady }
}

# The tablet's Back key during the stream: Moonlight leaves the stream and shows the app list; the game, Playnite and
# the session stay open on the PC (Sunshine shows "paused"), ready to resume.
function Invoke-Pause {
    if (-not (Test-StreamShown)) { throw 'pause: no stream on screen.' }
    Invoke-Shell 'input keyevent KEYCODE_BACK' | Out-Null
    if (-not (Wait-MoonlightScreen '^(AppView|PcView)$')) { throw 'pause: Moonlight did not leave the stream after Back.' }
    Write-Host 'pause: back in Moonlight, session left open on the PC'
}

# The PC still has the streamed app open: Sunshine's program for it is the gate, which stays until the session ends for good.
function Test-PcSession { return [bool](Get-Process -Name GameStreamingHelper.LaunchWait -ErrorAction SilentlyContinue) }

# The play mark on the app that is running. Moonlight shows it once the PC answers again: usually 1 s after the stream, 4 s on 2026-12-27. Taken
# for "no session", that one stayed open, and every stream after it opened the app's menu instead. -Expected: a stream was on screen just now.
function Find-RunningApp([switch]$Expected) {
    $until = (Get-Date).AddSeconds(15)
    do { $mark = Find-UiNode 'grid_overlay' 2500 } while (-not $mark -and ($Expected -or (Test-PcSession)) -and (Get-Date) -lt $until)
    return $mark
}

function Invoke-Resume {
    Invoke-Unlock
    if (Test-StreamShown) { Write-Host 'resume: already on screen'; Wait-PadReady; return }
    Open-StreamScreen {
        Open-AppList
        $running = Find-RunningApp
        if (-not $running) { throw 'resume: no session running on the PC.' }
        Invoke-TapNode $running   # opens the app's menu
        $back = Find-UiNode '^(Retornar ao Jogo|Resume Session|Resume Game)\|'
        if (-not $back) { throw 'resume: no "Resume game" in the app menu.' }
        $script:streamTappedAt = Get-Date
        Invoke-TapNode $back
        Write-Host 'resume: Moonlight > the running app > Resume game'
    }
    Wait-PadReady
}

# Whether Moonlight gave up on "Quit" without reaching the PC, since $From: seen on 2026-12-31, when the tablet's Wi-Fi went away right after the
# stream (D-E2E-WIFI-PISCA). Its search for the PC, in the background, may fail too: only the request to quit counts.
function Test-QuitLost([string]$From) {
    $log = (Invoke-Shell "logcat -d -v brief -t '$From' System.err:W '*:S'") -join "`n"
    return $log -match 'SocketTimeoutException: failed to connect' -and $log -match 'NvHTTP\.quitApp'
}

# Ends the session for good, as a person does: Back, hold the running app in Moonlight's list, Quit game, Yes. -Again: asked once already.
function Invoke-Quit([switch]$Again) {
    Invoke-Unlock   # a locked tablet shows no Moonlight; the session may still be open on the PC
    $left = Test-StreamShown
    if ($left) { Invoke-Pause }
    Open-AppList
    $running = Find-RunningApp -Expected:$left
    if (-not $running) {
        if (Test-PcSession) { throw 'quit: the session is still open on the PC, but Moonlight does not show it.' }
        Write-Host 'quit: no session running'; return
    }
    Invoke-TapNode $running 900
    $quit = Find-UiNode '^(Sair do Jogo|Quit Session|Quit Game)\|'
    if (-not $quit) { throw 'quit: no "Quit game" in the app menu.' }
    Invoke-TapNode $quit
    $yes = Find-UiNode 'android:id/button1'
    if (-not $yes) { throw 'quit: no confirmation button.' }
    $from = Get-TabletClock
    Invoke-TapNode $yes
    # Moonlight clears the "running" mark only after Sunshine answers, and one try that fails takes 5 s: up to 20 s.
    $until = (Get-Date).AddSeconds(20)
    while (Get-UiNodes | Where-Object { $_.Id -match 'grid_overlay' }) {
        if ((Get-Date) -gt $until) {
            if (-not (Test-QuitLost $from)) { throw 'quit: the app still shows as running after 20 s.' }
            if ($Again) { throw 'quit: the tablet did not reach the PC, twice (its Wi-Fi?).' }
            $told = 'the tablet did not reach the PC as the session was quit (its Wi-Fi): it was asked once more'
            if (Get-Command Note -ErrorAction SilentlyContinue) { Note $told } else { Write-Host "quit: $told" }
            return Invoke-Quit -Again
        }
        Start-Sleep -Milliseconds 800
    }
    Write-Host 'quit: session ended on the PC'
}

# Leaves Moonlight with Back, as a person does (app list > PCs > out).
function Exit-Moonlight {
    for ($i = 0; $i -lt 3 -and (Get-MoonlightScreen); $i++) {
        Invoke-Shell 'input keyevent KEYCODE_BACK' | Out-Null
        Start-Sleep -Milliseconds 800
    }
}

function Invoke-Stop {
    try { Invoke-Quit } finally { Stop-Pad }
    Exit-Moonlight
    Write-Host 'stop: out of Moonlight'
}
