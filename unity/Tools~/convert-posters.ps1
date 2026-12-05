# Converts the menu's battle posters (assets/battles/*.webp) to PNGs Unity imports: unity/Assets/Hacs/Menu/Posters/<name>.png.
# Windows PowerShell 5.1: no downloads; decodes with the Windows Imaging Component (WPF), no resampling, same pixel size.
# Run from anywhere: powershell -ExecutionPolicy Bypass -File unity/Tools~/convert-posters.ps1
# Needs the Windows WebP codec (Windows 10 1809+ with the WebP Image Extensions, or Windows 11); stops if it is missing.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$src = Join-Path $root 'assets\battles'
$dst = Join-Path $root 'unity\Assets\Hacs\Menu\Posters'
New-Item -ItemType Directory -Force -Path $dst | Out-Null

$count = 0
foreach ($file in Get-ChildItem -LiteralPath $src -Filter *.webp | Sort-Object Name) {
  $stream = [System.IO.File]::OpenRead($file.FullName)
  try {
    try {
      $decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create($stream, [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat, [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    } catch {
      throw "No WebP codec available to decode $($file.Name): $($_.Exception.Message)"
    }
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Interlace = [System.Windows.Media.Imaging.PngInterlaceOption]::Off
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($decoder.Frames[0]))
    $target = Join-Path $dst ($file.BaseName + '.png')
    $out = [System.IO.File]::Create($target)
    try { $encoder.Save($out) } finally { $out.Dispose() }
    $count++
  } finally { $stream.Dispose() }
}
Write-Host "Wrote $count PNGs to $dst"
