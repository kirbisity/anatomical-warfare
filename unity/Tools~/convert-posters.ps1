# Converts the menu's pictures to PNGs Unity imports:
#   the battle posters  assets/battles/*.webp           -> unity/Assets/Hacs/Menu/Posters/<name>.png
#   the emblem sheet    assets/factions/emblems.webp    -> unity/Assets/Hacs/Menu/Emblems/emblems.png
# Windows PowerShell 5.1: no downloads; decodes with the Windows Imaging Component (WPF), no resampling, same pixel size.
# Run from anywhere: powershell -ExecutionPolicy Bypass -File unity/Tools~/convert-posters.ps1
# Needs the Windows WebP codec (Windows 10 1809+ with the WebP Image Extensions, or Windows 11); stops if it is missing.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$menu = Join-Path $root 'unity\Assets\Hacs\Menu'

function Convert-Folder($from, $to, $filter) {
  New-Item -ItemType Directory -Force -Path $to | Out-Null
  $count = 0
  foreach ($file in Get-ChildItem -LiteralPath $from -Filter $filter | Sort-Object Name) {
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
      $target = Join-Path $to ($file.BaseName + '.png')
      $out = [System.IO.File]::Create($target)
      try { $encoder.Save($out) } finally { $out.Dispose() }
      $count++
    } finally { $stream.Dispose() }
  }
  Write-Host "Wrote $count PNGs to $to"
}

Convert-Folder (Join-Path $root 'assets\battles') (Join-Path $menu 'Posters') '*.webp'
Convert-Folder (Join-Path $root 'assets\factions') (Join-Path $menu 'Emblems') 'emblems.webp'
