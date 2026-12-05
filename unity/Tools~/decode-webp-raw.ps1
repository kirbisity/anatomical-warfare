# Decodes WebP files to raw pixels with Windows' own codec (WIC: the Microsoft WebP Image Extension), for unity/Tools~/convert-helmsheets.mjs (decode-webp.ps1 beside it writes PNGs, for gen-armourtex.mjs).
#   powershell -File decode-webp-raw.ps1 <in.webp> <out.bgra> [<in2.webp> <out2.bgra> ...]     (absolute paths)
# Each output: int32 width, int32 height (little endian), then width*height*4 bytes of straight (not premultiplied) B, G, R, A, top row first.
# Chrome decodes WebP with libwebp; WIC's decoder may differ from it in the last bit of a pixel (a look difference, not a geometry one).
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Pairs)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore
for ($i = 0; $i -lt $Pairs.Count; $i += 2) {
  $in = $Pairs[$i]
  $out = $Pairs[$i + 1]
  $decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create([Uri]$in, [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat, [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
  $frame = $decoder.Frames[0]
  $converted = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap($frame, [System.Windows.Media.PixelFormats]::Bgra32, $null, 0)
  $w = $converted.PixelWidth
  $h = $converted.PixelHeight
  $pixels = New-Object byte[] (8 + $w * $h * 4)
  [BitConverter]::GetBytes([int]$w).CopyTo($pixels, 0)
  [BitConverter]::GetBytes([int]$h).CopyTo($pixels, 4)
  $bgra = New-Object byte[] ($w * $h * 4)
  $converted.CopyPixels($bgra, $w * 4, 0)
  [Array]::Copy($bgra, 0, $pixels, 8, $bgra.Length)
  [System.IO.File]::WriteAllBytes($out, $pixels)
}
