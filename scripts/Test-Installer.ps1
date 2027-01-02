<#
Installs VietnamNest on this computer, tries it, and removes it again. Meant for a throwaway computer:
the installer build runs it on a fresh one, which has had nothing of ours on it.

Checks that the app installs without questions, opens its window and the original nesting window, runs on
its own .NET, asks nothing of the network, makes cut files, leaves OpenNest's settings alone, and is gone
after removal while the shop's own data stays.

  ./scripts/Test-Installer.ps1 -Setup VietnamNest-win-Setup.exe -Pictures shots
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Setup,
    [string] $Pictures = 'installer-shots',
    # The first look for an update would come one minute after the start.
    [int] $WatchSeconds = 80
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$app = 'VietnamNest'
$home_ = Join-Path $env:LOCALAPPDATA $app
$exe = Join-Path $home_ "current/$app.exe"
$data = Join-Path $env:APPDATA $app
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$app"
$menuEntry = Join-Path $env:APPDATA "Microsoft/Windows/Start Menu/Programs/$app.lnk"
$desktopEntry = Join-Path ([Environment]::GetFolderPath('Desktop')) "$app.lnk"

function Assert([bool] $holds, [string] $what) {
    if (-not $holds) { throw "FAILED: $what" }
    Write-Host "ok  $what"
}

function Wait-Until([scriptblock] $condition, [int] $seconds) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 250
    }
    return $false
}

function Stop-App { Get-Process $app -ErrorAction SilentlyContinue | Stop-Process -Force }

function Save-Screen([string] $name) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    New-Item -ItemType Directory $Pictures -Force | Out-Null
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [Drawing.Bitmap]::new($screen.Width, $screen.Height)
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $graphics.CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
    $picture.Save((Join-Path (Resolve-Path $Pictures) "$name.png"))
    $graphics.Dispose(); $picture.Dispose()
}

# Starts the app, waits for its window and returns the process.
function Open-App([string[]] $arguments, [string] $picture) {
    $start = @{ FilePath = $exe; PassThru = $true }
    if ($arguments) { $start.ArgumentList = $arguments }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $process = Start-Process @start
    $isOpen = Wait-Until { $process.Refresh(); $process.HasExited -or $process.MainWindowHandle -ne 0 } 60
    $openedAfter = $clock.Elapsed.TotalSeconds
    Start-Sleep -Seconds 3
    $process.Refresh()
    Save-Screen $picture
    Assert ($isOpen -and -not $process.HasExited) ('{0} {1} opens a window in {2:0.0} s' -f $app, "$arguments", $openedAfter)
    Assert ($process.MainWindowTitle -like "$app*") "its title is '$($process.MainWindowTitle)'"
    return $process
}

function Close-App([Diagnostics.Process] $process) {
    $null = $process.CloseMainWindow()
    Assert ($process.WaitForExit(20000)) 'it closes when asked'
    Assert ($process.ExitCode -eq 0) "its exit code is $($process.ExitCode)"
}

function Test-Install {
    # Settings of an OpenNest the shop may also have.
    $theirs = Join-Path $env:APPDATA 'OpenNest/user-settings.json'
    New-Item -ItemType Directory (Split-Path $theirs) -Force | Out-Null
    Set-Content $theirs '{ "DefaultUnit": "Inches" }'

    $clock = [Diagnostics.Stopwatch]::StartNew()
    $installer = Start-Process (Resolve-Path $Setup) -ArgumentList '--silent' -PassThru
    Assert ($installer.WaitForExit(180000)) 'the installer ends by itself'
    Assert ($installer.ExitCode -eq 0) "it took $([int]$clock.Elapsed.TotalSeconds) s, exit code $($installer.ExitCode)"
    Start-Sleep -Seconds 3
    Stop-App
    Assert (Test-Path $exe) "$exe is there"
    Assert (Test-Path $uninstallKey) 'Windows lists it among installed apps'
    Assert (Test-Path $menuEntry) 'the Start menu has it'
    Assert ((Get-Item $exe).VersionInfo.ProductName -eq $app) 'Windows shows its name'
    return $theirs
}

function Test-Window {
    $process = Open-App @() 'shop-window'
    $runtime = $process.Modules | Where-Object ModuleName -eq 'coreclr.dll'
    Assert ($runtime.FileName -like "$home_*") 'it runs on the .NET it brought along'

    $seen = [Collections.Generic.HashSet[string]]::new()
    $deadline = [DateTime]::UtcNow.AddSeconds($WatchSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        Get-NetTCPConnection -OwningProcess $process.Id -ErrorAction SilentlyContinue |
            ForEach-Object { [void]$seen.Add("TCP $($_.RemoteAddress):$($_.RemotePort)") }
        Get-NetUDPEndpoint -OwningProcess $process.Id -ErrorAction SilentlyContinue |
            ForEach-Object { [void]$seen.Add("UDP $($_.LocalPort)") }
        Start-Sleep -Milliseconds 200
    }
    Assert ($seen.Count -eq 0) "no connection in $WatchSeconds s $($seen -join ', ')"
    Close-App $process
}

function Test-NestWindow {
    $process = Open-App @('--nest') 'nest-window'
    Close-App $process
}

function Test-CutFiles {
    $folder = Join-Path ([IO.Path]::GetTempPath()) 'vietnamnest-tu-kiem'
    $check = Start-Process $exe -ArgumentList '--tu-kiem', $folder -PassThru
    Assert ($check.WaitForExit(180000)) 'the self check ends'
    Get-Content (Join-Path $folder 'ket-qua.txt') -Encoding utf8 | ForEach-Object { Write-Host "    $_" }
    Assert ($check.ExitCode -eq 0) 'the self check is good'
    Assert ((Get-Item (Join-Path $folder 'bao-gia.pdf')).Length -gt 10KB) 'there is a quote to print'
    Assert ((Get-ChildItem (Join-Path $folder 'file-cat') -Recurse -File).Count -gt 0) 'there are cut files'
}

function Test-Removal([string] $theirs) {
    $mine = Join-Path $data 'xuong/thu-giu-lai.txt'
    New-Item -ItemType Directory (Split-Path $mine) -Force | Out-Null
    Set-Content $mine 'x'

    Start-Process (Join-Path $home_ 'Update.exe') -ArgumentList '--silent', '--uninstall' -Wait
    Assert (Wait-Until { -not (Test-Path $exe) } 60) 'the program files are gone'
    Assert (-not (Test-Path $uninstallKey)) 'Windows no longer lists it'
    Assert (-not (Test-Path $menuEntry) -and -not (Test-Path $desktopEntry)) 'no shortcut is left'
    $left = @(Get-ChildItem $home_ -Recurse -File -ErrorAction SilentlyContinue)
    $left | ForEach-Object { Write-Host "    left: $($_.FullName)" }
    Assert ($left.Count -eq 0 -or ($left | Measure-Object Length -Sum).Sum -lt 1MB) 'nothing large is left behind'
    Assert (Test-Path $mine) "the shop's own data is still there"
    Assert ((Get-Content $theirs) -eq '{ "DefaultUnit": "Inches" }') "OpenNest's settings are as they were"
}

Assert (-not (Test-Path $home_) -and -not (Test-Path $data)) 'this computer has never had the app'
$theirs = Test-Install
try {
    Test-Window
    Test-NestWindow
    Test-CutFiles
}
finally { Stop-App }
Test-Removal $theirs
Write-Host "PASS: $app installs, works and is removed."
