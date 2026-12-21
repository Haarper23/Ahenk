param([switch]$Run)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot\..

$projectRoot = (Get-Location).Path
$outDir = Join-Path $projectRoot 'outputs\rc3perf'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$exe = Join-Path $outDir 'RC3PerfPhysicalMonitor.exe'
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$refs += @('System.Runtime.WindowsRuntime','System.Windows.Forms','System.Drawing','System.Xaml','System.Runtime.InteropServices.WindowsRuntime','System.Net.Http','System.Web.Extensions') | ForEach-Object { "/r:$fx\$_.dll" }
$facades = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades"
$refs += @('System.Runtime','System.Threading.Tasks','System.Collections','System.IO') | ForEach-Object { "/r:$facades\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
$refs += "/r:$($sdk.FullName)"
$sources = Get-ChildItem -Path (Join-Path $projectRoot 'src') -Recurse -Filter '*.cs' |
    Where-Object { $_.Name -ne 'Program.cs' } | ForEach-Object { $_.FullName }
$sources += (Join-Path $PSScriptRoot 'RC3PerfPhysicalMonitor.cs')

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /define:RC3PERF "/out:$exe" @refs @sources
if ($LASTEXITCODE -ne 0) { throw "RC3 benchmark compilation failed ($LASTEXITCODE)." }

if ($Run) {
    & $exe --run
} else {
    & $exe --plan
}
if ($LASTEXITCODE -ne 0) { throw "RC3 benchmark process failed ($LASTEXITCODE)." }
