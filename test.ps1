param(
    [switch]$AlbumCinema,
    [switch]$TimingOnly,
    [switch]$ExportPhase9Visuals,
    [switch]$BenchmarkTriple,
    [switch]$LiveTriple,
    [switch]$LiveAmbient,
    [switch]$LiveDual,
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
    [switch]$ExportPhase96Visuals,
    [switch]$Phase96Benchmark,
    [switch]$Phase96MotionTests,
    [switch]$ExportPhase961Visuals,
    [switch]$Phase961Benchmark,
    [switch]$Phase961Only,
    [switch]$ExportPhase97Visuals,
    [switch]$Phase97Benchmark,
    [switch]$Phase97Only,
    [switch]$CapturePhase976Baseline,
    [switch]$ExportPhase975Visuals,
    [switch]$Phase975Benchmark,
    [switch]$Phase975Only,
    [switch]$ExportPhase977Hotfix,
    [switch]$ExportPhase977Visuals,
    [switch]$Phase977Benchmark,
    [switch]$Phase977Only,
    [switch]$ExportPhase98Visuals,
    [switch]$Phase98Only,
    [switch]$ExportPhase981Visuals,
    [switch]$Phase981Only,
    [switch]$ExportPhase982Visuals,
    [switch]$Phase982Only,
    [switch]$ExportPhase983Visuals,
    [switch]$Phase983Only,
    [switch]$ExportPhase985Visuals,
    [switch]$Phase985Only,
    [switch]$ExportPhase9851Visuals,
    [switch]$Phase9851Only,
    [switch]$ExportPhase99Visuals,
    [switch]$Phase99Only,
    [switch]$ExportPhase995Visuals,
    [switch]$Phase995Only,
    [switch]$ExportPhase996Visuals,
    [switch]$Phase996Only,
    [switch]$ExportPhase997Visuals,
    [switch]$Phase997Only,
    [switch]$ExportPhase100BetaVisuals,
    [switch]$Phase100BetaOnly,
    [switch]$ExportPhase100Beta2Visuals,
    [switch]$Phase100Beta2Only,
    [switch]$ExportPhase100Beta2HotfixVisuals,
    [switch]$Phase100Beta2HotfixOnly,
    [switch]$ExportPhase100RC1Visuals,
    [switch]$Phase100RC1Only,
    [switch]$ExportPhase100RC2Visuals,
    [switch]$Phase100RC2Only,
    [string]$VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase3"),
    [string]$Phase35VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase3_5"),
    [string]$Phase4VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase4"),
    [string]$Phase45VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase45"),
    [string]$Phase451VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase451"),
    [string]$Phase5VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase5"),
    [string]$Phase7VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase7"),
    [string]$Phase75VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase75"),
    [string]$Phase751VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase751"),
    [string]$Phase8VisualOutDir = (Join-Path $PSScriptRoot "docs\visuals\phase8"),
    [string]$Phase96VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase96"),
    [string]$Phase961VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase961"),
    [string]$Phase97VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase97"),
    [string]$Phase976BaselineOutDir = (Join-Path $PSScriptRoot "outputs\phase977\_baseline976"),
    [string]$Phase975VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase975"),
    [string]$Phase977HotfixOutDir = (Join-Path $PSScriptRoot "outputs\phase977_hotfix"),
    [string]$Phase977VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase977"),
    [string]$Phase98VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase98"),
    [string]$Phase981VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase981"),
    [string]$Phase982VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase982"),
    [string]$Phase983VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase983"),
    [string]$Phase9851VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase9851"),
    [string]$Phase99VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase99"),
    [string]$Phase995VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase995"),
    [string]$Phase996VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase996"),
    [string]$Phase997VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase997"),
    [string]$Phase100BetaVisualOutDir = (Join-Path $PSScriptRoot "outputs\phase100beta"),
    [string]$Phase100Beta2VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase100beta2"),
    [string]$Phase100Beta2HotfixVisualOutDir = (Join-Path $PSScriptRoot "outputs\phase100beta2hotfix"),
    [string]$Phase100RC1VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase100rc1"),
    [string]$Phase100RC2VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase100rc2"),
    [string]$Phase985VisualOutDir = (Join-Path $PSScriptRoot "outputs\phase985")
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
        if ($AlbumCinema) {
            & $outExe "--album-cinema" (Join-Path $PSScriptRoot "outputs\album-cinema")
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase9Visuals) {
            & $outExe "--phase9" (Join-Path $PSScriptRoot "outputs\phase9")
            $exitCode = $LASTEXITCODE
        } elseif ($TimingOnly) {
            & $outExe "--timing-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ProfileAlbum) {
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
        } elseif ($LiveDual) {
            & $outExe "--live-dual"
            $exitCode = $LASTEXITCODE
        } elseif ($LiveAmbient) {
            & $outExe "--live-ambient"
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
        } elseif ($ExportPhase96Visuals) {
            & $outExe "--export-phase96-visuals" $Phase96VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase961Visuals) {
            & $outExe "--export-phase961-visuals" $Phase961VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase961Benchmark) {
            & $outExe "--phase961-benchmark"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase961Only) {
            & $outExe "--phase961-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase97Visuals) {
            & $outExe "--export-phase97-visuals" $Phase97VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase97Benchmark) {
            & $outExe "--phase97-benchmark"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase97Only) {
            & $outExe "--phase97-only"
            $exitCode = $LASTEXITCODE
        } elseif ($CapturePhase976Baseline) {
            & $outExe "--capture-phase976-baseline" $Phase976BaselineOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase975Visuals) {
            & $outExe "--export-phase975-visuals" $Phase975VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase975Benchmark) {
            & $outExe "--phase975-benchmark"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase975Only) {
            & $outExe "--phase975-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase977Hotfix) {
            & $outExe "--export-phase977-hotfix" $Phase977HotfixOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase977Visuals) {
            & $outExe "--export-phase977-visuals" $Phase977VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase977Benchmark) {
            & $outExe "--phase977-benchmark"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase977Only) {
            & $outExe "--phase977-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase98Visuals) {
            & $outExe "--export-phase98-visuals" $Phase98VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase98Only) {
            & $outExe "--phase98-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase981Visuals) {
            & $outExe "--export-phase981-visuals" $Phase981VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase981Only) {
            & $outExe "--phase981-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase982Visuals) {
            & $outExe "--export-phase982-visuals" $Phase982VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase982Only) {
            & $outExe "--phase982-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase983Visuals) {
            & $outExe "--export-phase983-visuals" $Phase983VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase983Only) {
            & $outExe "--phase983-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase985Visuals) {
            & $outExe "--export-phase985-visuals" $Phase985VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase985Only) {
            & $outExe "--phase985-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase9851Visuals) {
            & $outExe "--export-phase9851-visuals" $Phase9851VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase9851Only) {
            & $outExe "--phase9851-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase99Visuals) {
            & $outExe "--export-phase99-visuals" $Phase99VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase99Only) {
            & $outExe "--phase99-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase995Visuals) {
            & $outExe "--export-phase995-visuals" $Phase995VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase995Only) {
            & $outExe "--phase995-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase996Visuals) {
            & $outExe "--export-phase996-visuals" $Phase996VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase996Only) {
            & $outExe "--phase996-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase997Visuals) {
            & $outExe "--export-phase997-visuals" $Phase997VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase997Only) {
            & $outExe "--phase997-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase100BetaVisuals) {
            & $outExe "--export-phase100beta-visuals" $Phase100BetaVisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase100BetaOnly) {
            & $outExe "--phase100beta-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase100Beta2Visuals) {
            & $outExe "--export-phase100beta2-visuals" $Phase100Beta2VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase100Beta2Only) {
            & $outExe "--phase100beta2-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase100Beta2HotfixVisuals) {
            & $outExe "--export-phase100beta2hotfix-visuals" $Phase100Beta2HotfixVisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase100Beta2HotfixOnly) {
            & $outExe "--phase100beta2hotfix-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase100RC1Visuals) {
            & $outExe "--export-phase100rc1-visuals" $Phase100RC1VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase100RC1Only) {
            & $outExe "--phase100rc1-only"
            $exitCode = $LASTEXITCODE
        } elseif ($ExportPhase100RC2Visuals) {
            & $outExe "--export-phase100rc2-visuals" $Phase100RC2VisualOutDir
            $exitCode = $LASTEXITCODE
        } elseif ($Phase100RC2Only) {
            & $outExe "--phase100rc2-only"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase96Benchmark) {
            & $outExe "--phase96-benchmark"
            $exitCode = $LASTEXITCODE
        } elseif ($Phase96MotionTests) {
            & $outExe "--phase96-motion"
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
