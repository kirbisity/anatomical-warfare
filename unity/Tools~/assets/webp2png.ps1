# Decodes WebP files losslessly to PNG with Windows' own codec (WIC, the Microsoft WebP Image Extension), no resampling.
# Used by unity/Tools~/assets/convert.mjs; also runnable by hand:
#   powershell -NoProfile -ExecutionPolicy Bypass -File webp2png.ps1 -List <file>
# <file> has one job per line: "<source.webp>|<target.png>" (absolute paths, ASCII).
# For each job it writes the PNG (the decoded frame as it is, same pixel size, no interlace) and prints one JSON line:
#   {"source":..,"target":..,"width":..,"height":..,"decodedFormat":..,"pixelsSha256":..}
# pixelsSha256 is the SHA-256 of the decoded picture as straight (non-premultiplied) RGBA, 8 bits a channel, rows top to bottom:
# what convert.mjs --check and the Unity tests compare the PNG's own pixels with (a lossless round trip).
# Windows PowerShell 5.1; stops with a message where the WebP codec is missing.

param([Parameter(Mandatory = $true)][string]$List)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore
$sha = [System.Security.Cryptography.SHA256]::Create()

foreach ($line in [System.IO.File]::ReadAllLines($List)) {
  if ($line.Trim().Length -eq 0) { continue }
  $parts = $line.Split('|')
  $source = $parts[0]
  $target = $parts[1]
  $stream = [System.IO.File]::OpenRead($source)
  try {
    try {
      $decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create($stream, [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat, [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    } catch {
      throw "No WebP codec available to decode ${source}: $($_.Exception.Message)"
    }
    $frame = $decoder.Frames[0]
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Interlace = [System.Windows.Media.Imaging.PngInterlaceOption]::Off
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($frame))
    New-Item -ItemType Directory -Force -Path ([System.IO.Path]::GetDirectoryName($target)) | Out-Null
    $out = [System.IO.File]::Create($target)
    try { $encoder.Save($out) } finally { $out.Dispose() }

    # The pixels as straight BGRA, then RGBA.
    $converted = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap
    $converted.BeginInit()
    $converted.Source = $frame
    $converted.DestinationFormat = [System.Windows.Media.PixelFormats]::Bgra32
    $converted.EndInit()
    $width = $converted.PixelWidth
    $height = $converted.PixelHeight
    $bytes = New-Object byte[] ($width * $height * 4)
    $converted.CopyPixels($bytes, $width * 4, 0)
    for ($at = 0; $at -lt $bytes.Length; $at += 4) {
      $b = $bytes[$at]
      $bytes[$at] = $bytes[$at + 2]
      $bytes[$at + 2] = $b
    }
    $hash = ([System.BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant()
    $json = '{"source":"' + $source.Replace('\', '/') + '","target":"' + $target.Replace('\', '/') + '","width":' + $width + ',"height":' + $height + ',"decodedFormat":"' + $frame.Format.ToString() + '","pixelsSha256":"' + $hash + '"}'
    [Console]::Out.WriteLine($json)
  } finally { $stream.Dispose() }
}
