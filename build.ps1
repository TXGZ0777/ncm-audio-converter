param(
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$assets = Join-Path $projectRoot 'assets'
$src = Join-Path $projectRoot 'src'
$outDir = Join-Path $projectRoot 'outputs'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Add-Type -AssemblyName System.Drawing
function New-RoundedPath([System.Drawing.RectangleF]$rect, [single]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $arc = New-Object System.Drawing.RectangleF($rect.X, $rect.Y, $d, $d)
    $path.AddArc($arc, 180, 90)
    $arc.X = $rect.Right - $d
    $path.AddArc($arc, 270, 90)
    $arc.Y = $rect.Bottom - $d
    $path.AddArc($arc, 0, 90)
    $arc.X = $rect.X
    $path.AddArc($arc, 90, 90)
    $path.CloseFigure()
    return $path
}
function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $pad = [single]($size * 0.035)
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($size - 2 * $pad), ($size - 2 * $pad))
    $path = New-RoundedPath $rect ([single]($size * 0.24))
    $gradRect = New-Object System.Drawing.RectangleF(0, 0, $size, $size)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($gradRect, [System.Drawing.Color]::FromArgb(255, 74, 133, 255), [System.Drawing.Color]::FromArgb(255, 32, 82, 222), 55.0)
    $g.FillPath($brush, $path)

    $s = [single]($size / 48.0)
    $white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $notePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, ([single](2.7 * $s)))
    $notePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $notePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $notePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.FillEllipse($white, ([single](10.5 * $s)), ([single](27.5 * $s)), ([single](9.5 * $s)), ([single](6.6 * $s)))
    $g.DrawLine($notePen, ([single](19.6 * $s)), ([single](29.8 * $s)), ([single](19.6 * $s)), ([single](13.0 * $s)))
    $g.DrawBezier($notePen, ([single](19.6 * $s)), ([single](13.0 * $s)), ([single](23.8 * $s)), ([single](12.0 * $s)), ([single](27.6 * $s)), ([single](13.6 * $s)), ([single](29.7 * $s)), ([single](16.2 * $s)))
    $g.DrawLine($notePen, ([single](29.7 * $s)), ([single](16.2 * $s)), ([single](29.7 * $s)), ([single](22.4 * $s)))

    $arrowPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(235, 244, 255), ([single](2.2 * $s)))
    $arrowPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $arrowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawLine($arrowPen, ([single](36.2 * $s)), ([single](27.0 * $s)), ([single](36.2 * $s)), ([single](37.0 * $s)))
    $g.DrawLine($arrowPen, ([single](32.6 * $s)), ([single](33.4 * $s)), ([single](36.2 * $s)), ([single](37.0 * $s)))
    $g.DrawLine($arrowPen, ([single](39.8 * $s)), ([single](33.4 * $s)), ([single](36.2 * $s)), ([single](37.0 * $s)))

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose(); $arrowPen.Dispose(); $notePen.Dispose(); $white.Dispose(); $brush.Dispose(); $path.Dispose(); $g.Dispose(); $bmp.Dispose()
    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = @()
foreach ($size in $sizes) { $images += ,(New-IconPng $size) }
$icoPath = Join-Path $assets 'app.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $size = $sizes[$i]
    $dimension = if ($size -ge 256) { [byte]0 } else { [byte]$size }
    $bw.Write($dimension); $bw.Write($dimension)
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$images[$i].Length); $bw.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $bw.Write($image) }
$bw.Dispose(); $fs.Dispose()

$dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
$roslynCsc = $null
$frameworkCsc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$frameworkDir = Split-Path -Parent $frameworkCsc
if ($dotnetCommand) {
    $bestVersion = $null
    $bestBase = $null
    foreach ($line in @(& $dotnetCommand.Source --list-sdks 2>$null)) {
        if ($line -match '^(\S+)\s+\[(.+)\]$') {
            $version = [version]$Matches[1]
            if (($null -eq $bestVersion) -or ($version -gt $bestVersion)) {
                $bestVersion = $version
                $bestBase = $Matches[2]
            }
        }
    }
    if ($bestBase) {
        $candidate = Join-Path (Join-Path $bestBase $bestVersion.ToString()) 'Roslyn\bincore\csc.dll'
        if (Test-Path -LiteralPath $candidate) { $roslynCsc = $candidate }
    }
}
if (-not $roslynCsc -and -not (Test-Path -LiteralPath $frameworkCsc)) {
    throw 'No C# compiler found. Install the .NET SDK or .NET Framework 4.x.'
}
if (-not (Test-Path -LiteralPath (Join-Path $frameworkDir 'mscorlib.dll'))) {
    throw 'The .NET Framework 4.x runtime directory was not found.'
}

$sources = Get-ChildItem -LiteralPath $src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
$output = Join-Path $outDir 'NCM-Audio-Converter.exe'
$compilerArgs = @(
    '/nologo', '/noconfig', '/nostdlib+', '/target:winexe', '/platform:x64', '/optimize+', '/deterministic+', '/debug-', '/codepage:65001',
    ('/win32icon:' + (Join-Path $assets 'app.ico')),
    ('/win32manifest:' + (Join-Path $assets 'app.manifest')),
    ('/resource:' + (Join-Path $assets 'ffmpeg.exe.gz') + ',ffmpeg.exe.gz'),
    ('/resource:' + (Join-Path $assets 'libopenh264.dll.gz') + ',libopenh264.dll.gz'),
    ('/reference:' + (Join-Path $frameworkDir 'mscorlib.dll')),
    ('/reference:' + (Join-Path $frameworkDir 'System.dll')),
    ('/reference:' + (Join-Path $frameworkDir 'System.Core.dll')),
    ('/reference:' + (Join-Path $frameworkDir 'System.Drawing.dll')),
    ('/reference:' + (Join-Path $frameworkDir 'System.Windows.Forms.dll')),
    ('/out:' + $output)
) + $sources
if ($roslynCsc) {
    & $dotnetCommand.Source $roslynCsc @compilerArgs
} else {
    & $frameworkCsc @compilerArgs
}
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
$item = Get-Item -LiteralPath $output
"Built: $($item.FullName) ($([math]::Round($item.Length / 1MB, 2)) MB)"
