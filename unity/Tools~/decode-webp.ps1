# Decodes every *.webp in a folder to a PNG of the same name in another, with the Windows Imaging Component (WPF's BitmapDecoder): no
# downloads, no resampling, the pixel size kept, straight (not premultiplied) alpha as the codec gives it. Used by gen-armourtex.mjs.
#   powershell -NoProfile -ExecutionPolicy Bypass -File unity/Tools~/decode-webp.ps1 -From <dir> -To <dir>
# Needs the Windows WebP codec (the Microsoft WebP Image Extension, in Windows 10 1809+ and Windows 11); stops if it is missing.
param([Parameter(Mandatory = $true)][string]$From, [Parameter(Mandatory = $true)][string]$To)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore
New-Item -ItemType Directory -Force -Path $To | Out-Null
$count = 0
foreach ($file in Get-ChildItem -LiteralPath $From -Filter '*.webp' | Sort-Object Name) {
  $stream = [System.IO.File]::OpenRead($file.FullName)
  try {
    try {
      $decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create($stream, [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat, [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    } catch {
      throw "No WebP codec available to decode $($file.Name): $($_.Exception.Message)"
    }
    # (Bgra32, straight alpha, whatever the codec's own format: the PNG always has the alpha the WebP had.)
    $frame = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap($decoder.Frames[0], [System.Windows.Media.PixelFormats]::Bgra32, $null, 0)
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Interlace = [System.Windows.Media.Imaging.PngInterlaceOption]::Off
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($frame))
    $out = [System.IO.File]::Create((Join-Path $To ($file.BaseName + '.png')))
    try { $encoder.Save($out) } finally { $out.Dispose() }
    $count++
  } finally { $stream.Dispose() }
}
Write-Host "Decoded $count WebP images to $To"
