<#
Builds the VietnamNest installer: a self-contained copy for 64-bit Windows, packed with Velopack.

Writes to -OutputDirectory (artifacts/ by default):
  VietnamNest/                        the files as installed
  installer/VietnamNest-win-Setup.exe the installer; no .NET, Python or network needed to run it
  installer/VietnamNest-win-Portable.zip, *-full.nupkg, releases.win.json, RELEASES
                                      a copy to run from a folder, and the feed for updates
  installer/SHA256.txt

Examples:
  ./scripts/Publish-Windows.ps1                              # the version in OpenNest.csproj
  ./scripts/Publish-Windows.ps1 -Version 1.0.0 -LicensePublicKey (Get-Content khoa-cong-khai.txt)

Needs PowerShell 7 on Windows, the .NET SDK and Python 3. See docs/releasing.md.
#>
[CmdletBinding()]
param(
    # X.Y.Z, or X.Y.Z-thu.N for a build to try out.
    [ValidatePattern('^((0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-thu\.(0|[1-9]\d*))?)?$')]
    [string] $Version,
    [string] $OutputDirectory = 'artifacts',
    # The seller's public key (docs/ban-hang.md). Blank makes a test copy without limits.
    [string] $LicensePublicKey = $env:VIETNAMNEST_LICENSE_PUBLIC_KEY,
    # A built help site. By default help/vi.
    [string] $HelpDirectory
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Set-StrictMode -Version Latest

$app = 'VietnamNest'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/OpenNest/OpenNest.csproj'

function Invoke-Checked([string] $what, [scriptblock] $command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE." }
}

function Publish-App([string] $package) {
    $properties = @(
        "-p:Version=$Version", '-p:DebugType=None', '-p:DebugSymbols=false', '-p:InstallHelp=false',
        # Without this a build on a PC with no Python would quietly be in English.
        '-p:RequireLocalizedTexts=true',
        # Compiled ahead of time, the first sign after a start is priced in about half the time.
        '-p:PublishReadyToRun=true', "-p:LicensePublicKey=$LicensePublicKey")
    Invoke-Checked 'Publish' {
        dotnet publish $project -c Release -r win-x64 --self-contained true -o $package @properties
    }
}

# Files that come along with libraries and that this app never uses.
function Remove-UnusedFiles([string] $package) {
    # OpenNest can guess part angles with a trained model through ONNX Runtime, and skips it when the
    # model is not there. None is shipped, so the 10 MB runtime would never be loaded.
    if (Get-ChildItem $package -Recurse -Filter *.onnx) { throw 'A trained model is shipped: keep onnxruntime.dll.' }
    $unused = @(
        'onnxruntime.dll', 'onnxruntime_providers_shared.dll', 'onnxruntime.lib', 'onnxruntime_providers_shared.lib',
        'Microsoft.Web.WebView2.Wpf.dll', 'Machines/cincinnati-*.json')
    foreach ($file in $unused) { Remove-Item (Join-Path $package $file) -ErrorAction SilentlyContinue }
    Get-ChildItem $package -Filter *.xml -File | Remove-Item
    Remove-Item (Join-Path $package 'Models') -Recurse -ErrorAction SilentlyContinue
    # Settings of the writers for American machines, which come along without the writers themselves.
    Get-ChildItem $package -Recurse -Filter 'OpenNest.Posts.*' | Remove-Item
    Remove-Wpf $package
    Remove-MissingFromManifest $package
}

# The names of the libraries that a .NET library uses. A native library has none.
function Get-UsedLibraries([string] $file) {
    $reader = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($file))
    try {
        if (-not $reader.HasMetadata) { return }
        $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
        foreach ($handle in $metadata.AssemblyReferences) {
            $metadata.GetString($metadata.GetAssemblyReference($handle).Name)
        }
    }
    finally { $reader.Dispose() }
}

# .NET for Windows comes with two window systems. This app uses Windows Forms, so the other one goes,
# except for any library of it that something we keep is built on.
function Remove-Wpf([string] $package) {
    Add-Type -AssemblyName System.Reflection.Metadata
    $names = 'Presentation(Core|Framework|UI).*', 'ReachFramework', 'System\.Printing', 'UIAutomation.*',
        'System\.Windows\.(Controls\.Ribbon|Input\.Manipulations|Presentation)', 'WindowsFormsIntegration',
        'DirectWriteForwarder'
    $wpf = @(Get-ChildItem $package -File | Where-Object Name -match "^($($names -join '|'))\.dll$")
    # From .NET 10 on, publishing leaves them out by itself.
    if ($wpf.Count -eq 0) { return }
    $going = [Collections.Generic.HashSet[string]]::new([string[]] $wpf.BaseName)
    $libraries = Get-ChildItem $package -Filter *.dll -File
    do {
        $kept = $libraries | Where-Object { -not $going.Contains($_.BaseName) }
        $needed = @($kept | ForEach-Object { Get-UsedLibraries $_.FullName } | Sort-Object -Unique |
            Where-Object { $going.Contains($_) })
        foreach ($name in $needed) {
            Write-Host "Kept $name.dll: something uses it."
            [void]$going.Remove($name)
        }
    } while ($needed.Count -gt 0)
    foreach ($name in $going) { Remove-Item (Join-Path $package "$name.dll") }
    if ($going.Contains('PresentationCore')) {
        $native = 'wpfgfx_cor3', 'PresentationNative_cor3', 'PenImc_cor3', 'D3DCompiler_47_cor3',
            'vcruntime140_cor3'
        foreach ($name in $native) { Remove-Item (Join-Path $package "$name.dll") -ErrorAction SilentlyContinue }
    }
    Write-Host "Left out $($going.Count) libraries of WPF."
}

# .NET refuses to start an app whose manifest lists a file that is not there.
function Remove-MissingFromManifest([string] $package) {
    $path = Join-Path $package "$app.deps.json"
    $manifest = Get-Content $path -Raw | ConvertFrom-Json -AsHashtable
    foreach ($target in @($manifest['targets'].Values)) {
        foreach ($library in @($target.Values)) {
            foreach ($kind in 'runtime', 'native') {
                if (-not $library.Contains($kind)) { continue }
                foreach ($file in @($library[$kind].Keys)) {
                    if (Test-Path (Join-Path $package (Split-Path $file -Leaf))) { continue }
                    $library[$kind].Remove($file)
                }
            }
        }
    }
    $manifest | ConvertTo-Json -Depth 20 | Set-Content $path -Encoding utf8NoBOM
}

function Add-Papers([string] $package) {
    Copy-Item (Join-Path $root 'LICENSE') $package
    Invoke-Checked 'Library licenses' {
        python (Join-Path $PSScriptRoot 'third_party_notices.py') `
            (Join-Path $root 'src/OpenNest/obj/project.assets.json') (Join-Path $package 'THIRD-PARTY-NOTICES.txt')
    }
    @{
        version = $Version
        sourceCommit = (git -C $root rev-parse HEAD).Trim()
        isTestCopy = -not $LicensePublicKey
    } | ConvertTo-Json | Set-Content (Join-Path $package 'build-info.json') -Encoding utf8NoBOM
}

function Add-Help([string] $package) {
    $help = if ($HelpDirectory) { $HelpDirectory } else { Join-Path $root 'help/vi' }
    if (-not (Test-Path (Join-Path $help 'index.html'))) {
        throw "No guide in $help (index.html is missing). python help/vi/build.py makes it."
    }
    Copy-Item $help (Join-Path $package 'Help') -Recurse
    # What the pages are made from.
    Get-ChildItem (Join-Path $package 'Help') | Where-Object Name -in 'nguon', 'build.py', '__pycache__' |
        Remove-Item -Recurse
}

function Assert-Package([string] $package) {
    $required = @(
        "$app.exe", "$app.dll", 'VietnamNest.Shop.dll', 'OpenNest.Engine.dll', 'OpenNest.Localization.dll',
        'coreclr.dll', 'System.Windows.Forms.dll', 'WebView2Loader.dll', 'Configurations/PipeFlangeShape.json',
        'LICENSE', 'THIRD-PARTY-NOTICES.txt', 'build-info.json', 'Help/index.html', 'Help/topics.json')
    foreach ($file in $required) {
        if (-not (Test-Path (Join-Path $package $file) -PathType Leaf)) { throw "The package has no $file." }
    }
    $assembly = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $package "$app.dll")).Version
    if ("$assembly" -ne "$($Version -replace '-.*$').0") { throw "Wrong version in $app.dll: $assembly" }
}

# The app must ask nothing of the original author's addresses, or of any we did not mean to ship.
function Assert-Addresses([string] $package) {
    $found = Get-ChildItem $package -File | Where-Object Name -match '^(OpenNest|VietnamNest).*\.(dll|exe)$' |
        ForEach-Object {
            $bytes = [IO.File]::ReadAllBytes($_.FullName)
            # Texts in a library are UTF-16 and may begin at an odd byte.
            $texts = [Text.Encoding]::Unicode.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1),
                [Text.Encoding]::Latin1.GetString($bytes)
            $texts | ForEach-Object { [regex]::Matches($_, 'https?://[\x21-\x7e]{4,}') } | ForEach-Object Value
        } | Sort-Object -Unique
    Write-Host "Addresses in the app's own files:`n  $($found -join "`n  ")"
    $forbidden = @($found | Where-Object { $_ -match 'ajisaacs|opennest' })
    if ($forbidden.Count -gt 0) { throw "The app holds addresses of OpenNest's author: $($forbidden -join ', ')" }
}

function Assert-Engines([string] $package) {
    $checker = Join-Path $PSScriptRoot 'ReleaseSmoke/ReleaseSmoke.csproj'
    Invoke-Checked 'Nesting engine check' { dotnet run --project $checker -c Release -- $package }
}

function New-Installer([string] $package, [string] $installer) {
    Push-Location $root
    try {
        Invoke-Checked 'Restoring the vpk tool' { dotnet tool restore }
        $icon = Join-Path $root "src/OpenNest/Resources/$app.ico"
        Invoke-Checked 'Packing' {
            dotnet tool run vpk pack -u $app -v $Version -p $package -e "$app.exe" -o $installer `
                --packTitle $app --packAuthors $app --icon $icon
        }
    }
    finally { Pop-Location }
    $files = @("$app-win-Setup.exe", "$app-win-Portable.zip", "$app-$Version-full.nupkg", 'releases.win.json', 'RELEASES')
    $files | ForEach-Object {
        "$((Get-FileHash (Join-Path $installer $_) -Algorithm SHA256).Hash.ToLowerInvariant())  $_"
    } | Set-Content (Join-Path $installer 'SHA256.txt') -Encoding ascii
}

function Show-Sizes([string] $package, [string] $installer) {
    $size = (Get-ChildItem $package -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
    Write-Host ('Installed size {0:0} MB. Largest files:' -f $size)
    Get-ChildItem $package -Recurse -File | Sort-Object Length -Descending | Select-Object -First 25 |
        ForEach-Object { Write-Host ('  {0,7:0.0} MB  {1}' -f ($_.Length / 1MB), $_.Name) }
    Get-ChildItem $installer -File | ForEach-Object { Write-Host ('{0,7:0.0} MB  {1}' -f ($_.Length / 1MB), $_.Name) }
}

if (-not $IsWindows) { throw 'The installer can be built only on Windows.' }
if (-not $Version) { $Version = ([xml](Get-Content $project)).SelectSingleNode('//Version').InnerText }
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path $output) { throw "$output already exists. Delete it or name another -OutputDirectory." }
$package = Join-Path $output $app
$installer = Join-Path $output 'installer'

Publish-App $package
Remove-UnusedFiles $package
Add-Papers $package
Add-Help $package
Assert-Package $package
Assert-Addresses $package
Assert-Engines $package
New-Installer $package $installer
Show-Sizes $package $installer
if (-not $LicensePublicKey) { Write-Warning 'No license public key: this is a test copy without limits.' }
Write-Host "Built $app $Version in $installer"
