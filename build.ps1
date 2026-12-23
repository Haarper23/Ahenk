param([switch]$Preview)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$running = @(Get-Process -Name "Ahenk" -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Warning ("Calisan Ahenk sureci tespit edildi (" + $running.Count + "); hedef Ahenk.exe kilitli olabilir.")
}

$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$refs += @("System.Runtime.WindowsRuntime","System.Windows.Forms","System.Drawing","System.Xaml","System.Runtime.InteropServices.WindowsRuntime","System.Net.Http","System.Web.Extensions") | ForEach-Object { "/r:$fx\$_.dll" }
$facades = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades"
$refs += @("System.Runtime","System.Threading.Tasks","System.Collections","System.IO") | ForEach-Object { "/r:$facades\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
$refs += "/r:$($sdk.FullName)"
$sources = Get-ChildItem -Path "src" -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

# Step 1: Compile into an isolated staging directory on the same volume as Ahenk.exe (required for NTFS File.Replace)
$stagingRoot = Join-Path $PSScriptRoot "outputs\staging"
$runStaging = Join-Path $stagingRoot ("build_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $runStaging | Out-Null
$stagedExe = Join-Path $runStaging "Ahenk.exe"

& "$fx\csc.exe" /nologo /target:winexe /resource:Kiyida.jpg,Ahenk.Kiyida.jpg /win32icon:Ahenk.ico /platform:x64 /codepage:65001 "/out:$stagedExe" @refs @sources
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $stagedExe)) {
    Write-Error ("BUILD FAILED (exit=" + $LASTEXITCODE + "). Eski Ahenk.exe korunuyor.")
    exit $LASTEXITCODE
}

$stagedInfo = Get-Item -LiteralPath $stagedExe
$stagedFv = $stagedInfo.VersionInfo.FileVersion
$stagedPv = $stagedInfo.VersionInfo.ProductVersion
$stagedSha = (Get-FileHash -LiteralPath $stagedExe -Algorithm SHA256).Hash
if ($stagedInfo.Length -le 0 -or [string]::IsNullOrWhiteSpace($stagedFv)) {
    Write-Error "BUILD FAILED: Staged EXE dogrulamasi basarisiz."
    exit 3
}

$outExe = Join-Path $PSScriptRoot "Ahenk.exe"
if ($Preview -or $stagedPv -like '10.1.*-preview.*' -or $stagedPv -like '*-preview.*') { $outExe = Join-Path $PSScriptRoot "Ahenk.AlbumCinema.exe" }
$backupExe = Join-Path $stagingRoot ("Ahenk.prev." + (Get-Date -Format "yyyyMMdd_HHmmss") + ".backup.exe")
$hadExisting = Test-Path -LiteralPath $outExe
$oldSha = if ($hadExisting) { (Get-FileHash -LiteralPath $outExe -Algorithm SHA256).Hash } else { "" }

# Step 2: True NTFS atomic replacement via System.IO.File.Replace with verified backup and GUARANTEED rollback on ANY post-replace failure
$replaced = $false
try {
    if ($hadExisting) {
        [System.IO.File]::Replace($stagedExe, $outExe, $backupExe, $true)
        $replaced = $true
        if (-not (Test-Path -LiteralPath $backupExe)) {
            throw "Atomic replace sonrasi yedek dosyasi olusmadi."
        }
        $bakSha = (Get-FileHash -LiteralPath $backupExe -Algorithm SHA256).Hash
        if ($bakSha -ne $oldSha) {
            throw ("Yedek SHA-256 uyusmadi! Beklenen=" + $oldSha + " Gercek=" + $bakSha)
        }
    } else {
        [System.IO.File]::Move($stagedExe, $outExe)
        $replaced = $true
    }

    $built = Get-Item -LiteralPath $outExe
    $newSha = (Get-FileHash -LiteralPath $outExe -Algorithm SHA256).Hash
    if ($newSha -ne $stagedSha) {
        throw ("Hedef EXE SHA-256 dogrulamasi basarisiz! Beklenen=" + $stagedSha + " Gercek=" + $newSha)
    }
    if ($built.Length -le 0 -or [string]::IsNullOrWhiteSpace($built.VersionInfo.FileVersion)) {
        throw "Hedef EXE surum veya boyut dogrulamasi basarisiz."
    }
    Remove-Item -LiteralPath $runStaging -Recurse -Force -ErrorAction SilentlyContinue
} catch {
    $errMsg = $_.Exception.Message
    $rollbackInfo = "Rollback gerekmedi."
    if ($replaced -and $hadExisting -and (Test-Path -LiteralPath $backupExe)) {
        try {
            if (Test-Path -LiteralPath $outExe) {
                [System.IO.File]::Replace($backupExe, $outExe, [NullString]::Value, $true)
            } else {
                [System.IO.File]::Move($backupExe, $outExe)
            }
            $restoredSha = (Get-FileHash -LiteralPath $outExe -Algorithm SHA256).Hash
            if ($restoredSha -eq $oldSha) {
                $rollbackInfo = "ROLLBACK OK (SHA256 dogrulandi=" + $restoredSha + ")."
            } else {
                $rollbackInfo = "ROLLBACK SHA MISMATCH (Beklenen=" + $oldSha + " Gercek=" + $restoredSha + ")."
            }
        } catch {
            $rollbackInfo = "ROLLBACK ERROR: " + $_.Exception.Message
        }
    }
    $preserved = Join-Path $stagingRoot ("Ahenk." + $stagedFv + ".staged.exe")
    if (Test-Path -LiteralPath $stagedExe) {
        Copy-Item -LiteralPath $stagedExe -Destination $preserved -Force -ErrorAction SilentlyContinue
    }
    Write-Error ("ATOMIC REPLACE FAILED: " + $errMsg + " | " + $rollbackInfo + " | Staged EXE korundu: " + $preserved)
    exit 2
}

Write-Output ("BUILD OK (ATOMIC File.Replace): " + $built.FullName + " | FileVersion=" + $built.VersionInfo.FileVersion + " | ProductVersion=" + $built.VersionInfo.ProductVersion + " | Updated=" + $built.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") + " | Size=" + $built.Length + " bytes | SHA256=" + $newSha + " | Backup=" + $backupExe)
