<#
Makes a key pair and a license key with the seller's tool, the way a person would answer it, and checks
that it refuses a wrong password and a second pair. Everything happens in a temporary folder.

  ./scripts/Test-KeyMaker.ps1 -Tool artifacts/cap-khoa/CapKhoa.exe
#>
[CmdletBinding()]
param([Parameter(Mandatory)] [string] $Tool)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
[Console]::OutputEncoding = $OutputEncoding = [Text.UTF8Encoding]::new($false)

$folder = Join-Path ([IO.Path]::GetTempPath()) "khoa-$([guid]::NewGuid())"

function Invoke-Tool([int] $exitCode, [string[]] $answers) {
    $said = ($answers -join "`n") | & $Tool $folder 2>&1 | Out-String
    if ($LASTEXITCODE -ne $exitCode) { throw "Exit code $LASTEXITCODE, expected $exitCode.`n$said" }
    return $said
}

try {
    $null = Invoke-Tool 0 'mat-khau-dai', 'mat-khau-dai'
    $sold = Invoke-Tool 0 '1', 'Quảng cáo Ánh Dương', '2', '7k2m9qxa, 0000-0001', 'mat-khau-dai'
    $key = [regex]::Match($sold, 'VN1-[0-9A-Z-]+').Value
    $read = Invoke-Tool 0 '2', $key
    foreach ($part in 'Quảng cáo Ánh Dương', '2 máy', '7K2M-9QXA, 0000-0001') {
        if (-not $read.Contains($part)) { throw "The key does not say '$part'.`n$read" }
    }
    $null = Invoke-Tool 1 '1', 'X', '1', '', 'sai-mat-khau'
    $null = Invoke-Tool 1 '2', ($key -replace '.{3}$', '000')
    if ((Get-Content (Join-Path $folder 'khoa-rieng.pem') -Raw) -notmatch 'ENCRYPTED') { throw 'The private key is not locked.' }
    if (@(Get-Content (Join-Path $folder 'khoa-da-cap.csv')).Count -ne 2) { throw 'The list should hold one key.' }
    Write-Host "PASS: the key tool makes keys that read back right ($($key.Length) letters)."
    # The last answers were meant to be refused, and their exit code would become this script's.
    $global:LASTEXITCODE = 0
}
finally { Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue }
