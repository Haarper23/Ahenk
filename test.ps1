param(
    [switch]$BenchmarkTriple,
    [switch]$LiveTriple,
    [switch]$ProbeSpotify,
    [switch]$ProfileAlbum,
    [switch]$LiveSpotifyLyrics,
    [switch]$LiveCurrent,
    [switch]$ExportPlayer,
    [switch]$ExportVisuals,
    [switch]$ExportPhase35Visuals,
    [switch]$ExportPhase4Visuals,
    [switch]$ExportPhase45Visuals,
    [switch]$ExportPhase451Visuals,
    [switch]$ExportPhase5Visuals,
    [switch]$ExportPhase7Visuals,
    [switch]$ExportPhase75Visuals,
    [switch]$ExportPhase751Visuals,
    [switch]$ExportPhase8Visuals,
    [string]$VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase3"),
    [string]$Phase35VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase3_5"),
    [string]$Phase4VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase4"),
    [string]$Phase45VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase45"),
    [string]$Phase451VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase451"),
    [string]$Phase5VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase5"),
    [string]$Phase7VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase7"),
    [string]$Phase75VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase75"),
    [string]$Phase751VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase751"),
    [string]$Phase8VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase8")
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$refs += @("System.Runtime.WindowsRuntime","System.Windows.Forms","System.Drawing","System.Xaml","System.Runtime.InteropServices.WindowsRuntime","System.Net.Http","System.Web.Extensions") | ForEach-Object { "/r:$fx\$_.dll" }
$facades = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades"
$refs += @("System.Runtime","System.Threading.Tasks","System.Collections","System.IO") | ForEach-Object { "/r:$facades\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
$refs += "/r:$($sdk.FullName)"

$srcFiles = Get-ChildItem -Path "src" -Recurse -Filter "*.cs" |
    Where-Object { $_.Name -ne "Program.cs" } |
    ForEach-Object { $_.FullName }
$testFiles = Get-ChildItem -Path "tests" -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$runDirName = "AhenkTests_" + [Guid]::NewGuid().ToString("N")
$runDir = Join-Path $tempRoot $runDirName
$outExe = Join-Path $runDir "AhenkTests.exe"

$exitCode = 1
try {
    New-Item -ItemType Directory -Path $runDir -Force | Out-Null
    & "$fx\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /out:$outExe @refs @srcFiles @testFiles
    $compileExit = $LASTEXITCODE
    if ($compileExit -ne 0) {
        $exitCode = $compileExit
    } else {
        if ($ProfileAlbum) {
            & $outExe "--profile-album"
            $exitCode = $LASTEXITCODE
        } elseif ($LiveCurrent) {
            & $outExe "--live-current"
            $exitCode = $LASTEXITCODE
        } elseif ($LiveSpotifyLyrics) {
            & $outExe "--live-spotify-lyrics"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPlayer) {
            & $outExe "--export-player" $Phase5VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ProbeSpotify) {
            & $outExe "--probe-spotify"
            $exitCode = $LASTEXITCODE
        } elseif ($LiveTriple) {
            & $outExe "--live-triple"
            $exitCode = $LASTEXITCODE
        } elseif ($BenchmarkTriple) {
            & $outExe "--benchmark-triple"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase8Visuals) {
            & $outExe "--export-phase8-visuals" $Phase8VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase751Visuals) {
            & $outExe "--export-phase751-visuals" $Phase751VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase75Visuals) {
            & $outExe "--export-phase75-visuals" $Phase75VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase7Visuals) {
            & $outExe "--export-phase7-visuals" $Phase7VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase5Visuals) {
            & $outExe "--export-phase5-visuals" $Phase5VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase451Visuals) {
            & $outExe "--export-phase451-visuals" $Phase451VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase45Visuals) {
            & $outExe "--export-phase45-visuals" $Phase45VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase4Visuals) {
            & $outExe "--export-phase4-visuals" $Phase4VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase35Visuals) {
            & $outExe "--export-phase35-visuals" $VisualOutDir $Phase35VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportVisuals) {
            & $outExe "--export-visuals" $VisualOutDir
            $exitCode = $LASTEXITCODE
        } else {
            & $outExe
            $exitCode = $LASTEXITCODE
        }
    }
} finally {
    try {
        if (Test-Path -LiteralPath $runDir) {
            $fullRun = [System.IO.Path]::GetFullPath($runDir)
            $normTemp = $tempRoot.TrimEnd('\', '/') + '\'
            if ($fullRun.StartsWith($normTemp, [System.StringComparison]::OrdinalIgnoreCase) -and $fullRun -ne $tempRoot) {
                $item = Get-Item -LiteralPath $fullRun -Force -ErrorAction SilentlyContinue
                if ($null -ne $item -and (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -eq 0)) {
                    Remove-Item -LiteralPath $fullRun -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
        }
    } catch { }
}
exit $exitCode
