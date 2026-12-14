$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$running = @(Get-Process -Name "Ahenk" -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Warning ("Calisan Ahenk sureci tespit edildi (" + $running.Count + "); hedef Ahenk.exe kilitlenebilir.")
}

$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("WindowsBase","PresentationCore","PresentationFramework") | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$refs += @("System.Runtime.WindowsRuntime","System.Windows.Forms","System.Drawing","System.Xaml","System.Runtime.InteropServices.WindowsRuntime","System.Net.Http","System.Web.Extensions") | ForEach-Object { "/r:$fx\$_.dll" }
$facades = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades"
$refs += @("System.Runtime","System.Threading.Tasks","System.Collections","System.IO") | ForEach-Object { "/r:$facades\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
$refs += "/r:$($sdk.FullName)"
$sources = Get-ChildItem -Path "src" -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }

$outExe = Join-Path $PSScriptRoot "Ahenk.exe"
$prevStamp = if (Test-Path -LiteralPath $outExe) { (Get-Item -LiteralPath $outExe).LastWriteTimeUtc } else { [DateTime]::MinValue }

& "$fx\csc.exe" /nologo /target:winexe /resource:Kiyida.jpg,Ahenk.Kiyida.jpg /win32icon:Ahenk.ico /platform:x64 /codepage:65001 /out:Ahenk.exe @refs @sources
if ($LASTEXITCODE -ne 0) {
    Write-Error ("BUILD FAILED (exit=" + $LASTEXITCODE + "). Eski Ahenk.exe yeni surum olarak kullanilmamali.")
    exit $LASTEXITCODE
}

$built = Get-Item -LiteralPath $outExe
Write-Output ("BUILD OK: " + $built.FullName + " | Updated=" + $built.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") + " | Size=" + $built.Length + " bytes")
