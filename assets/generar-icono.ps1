# Genera assets\icono.ico: "MW3" en ambar sobre el fondo oscuro del tema.
# Multi-resolucion, con las imagenes codificadas en PNG dentro del .ico
# (soportado desde Windows Vista) para que el de 256 no infle el archivo.

Add-Type -AssemblyName System.Drawing

$destino  = Join-Path $PSScriptRoot "icono.ico"
$tamanos  = @(16, 20, 24, 32, 48, 64, 128, 256)

# Colores exactos de src\Ui\Theme.cs
$fondo    = [System.Drawing.Color]::FromArgb(255, 20, 21, 24)     # Theme.Bg
$ambar    = [System.Drawing.Color]::FromArgb(255, 214, 154, 46)   # Theme.Accent
$texto    = "MW3"

function Nueva-Imagen([int]$n) {
    $bmp = New-Object System.Drawing.Bitmap($n, $n, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode     = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    # Cuadrado de esquinas redondeadas. El radio crece con el tamano.
    $r = [Math]::Max(2, [int]($n * 0.18))
    $m = [Math]::Max(0.5, $n * 0.02)          # margen para que el borde no se corte
    $w = $n - 2 * $m
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($m, $m, 2*$r, 2*$r, 180, 90)
    $path.AddArc($m + $w - 2*$r, $m, 2*$r, 2*$r, 270, 90)
    $path.AddArc($m + $w - 2*$r, $m + $w - 2*$r, 2*$r, 2*$r, 0, 90)
    $path.AddArc($m, $m + $w - 2*$r, 2*$r, 2*$r, 90, 90)
    $path.CloseFigure()

    $brochaFondo = New-Object System.Drawing.SolidBrush($fondo)
    $g.FillPath($brochaFondo, $path)

    # Por debajo de 32 px el borde no compensa: se come el sitio que necesitan
    # las tres letras y "MW3" se vuelve ilegible justo en los tamanos que mas
    # se ven (barra de tareas y barra de titulo). Comprobado dibujando las dos
    # variantes y comparandolas ampliadas. Asi que el borde solo va de 32 en
    # adelante, y en los pequenos las letras se llevan casi todo el cuadro.
    $lapiz = $null
    if ($n -ge 32) {
        $anchoBorde = [Math]::Max(1.0, $n * 0.045)
        $lapiz = New-Object System.Drawing.Pen($ambar, $anchoBorde)
        $lapiz.Alignment = [System.Drawing.Drawing2D.PenAlignment]::Inset
        $g.DrawPath($lapiz, $path)
    }

    # "MW3" ajustado al ancho disponible. Se busca el tamano de fuente mayor
    # que quepa, en vez de fijar una proporcion a ojo.
    if ($n -ge 32) { $util = $w * 0.74 } else { $util = $w * 0.92 }
    $fuente = $null
    for ($pt = $n; $pt -ge 3; $pt--) {
        $f = New-Object System.Drawing.Font("Segoe UI", $pt, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $med = $g.MeasureString($texto, $f)
        if ($med.Width -le $util -and $med.Height -le $w * 0.72) { $fuente = $f; break }
        $f.Dispose()
    }
    if ($null -eq $fuente) {
        $fuente = New-Object System.Drawing.Font("Segoe UI", 4, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    }

    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment     = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
    $brochaTexto = New-Object System.Drawing.SolidBrush($ambar)
    $caja = New-Object System.Drawing.RectangleF(0, 0, $n, $n)
    $g.DrawString($texto, $fuente, $brochaTexto, $caja, $fmt)

    $g.Dispose(); $path.Dispose(); $brochaFondo.Dispose(); if ($null -ne $lapiz) { $lapiz.Dispose() }
    $brochaTexto.Dispose(); $fuente.Dispose(); $fmt.Dispose()
    return $bmp
}

# --- Ensamblar el .ico a mano: ICONDIR + ICONDIRENTRY[] + los PNG ---
$pngs = @()
foreach ($n in $tamanos) {
    $bmp = Nueva-Imagen $n
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,@($n, $ms.ToArray())
    $ms.Dispose(); $bmp.Dispose()
}

$salida = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($salida)

$w.Write([UInt16]0)                 # reservado
$w.Write([UInt16]1)                 # tipo 1 = icono
$w.Write([UInt16]$pngs.Count)

$desplazamiento = 6 + (16 * $pngs.Count)
foreach ($p in $pngs) {
    $n = $p[0]; $datos = $p[1]
    # 0 significa 256 en el formato ICO. Ojo: el cast a [Byte] de 256 lanza,
    # asi que hay que decidir ANTES de convertir, no despues.
    if ($n -ge 256) { $lado = [Byte]0 } else { $lado = [Byte]$n }
    $w.Write($lado)
    $w.Write($lado)
    $w.Write([Byte]0)               # colores de la paleta (0 = sin paleta)
    $w.Write([Byte]0)               # reservado
    $w.Write([UInt16]1)             # planos
    $w.Write([UInt16]32)            # bits por pixel
    $w.Write([UInt32]$datos.Length)
    $w.Write([UInt32]$desplazamiento)
    $desplazamiento += $datos.Length
}
foreach ($p in $pngs) { $w.Write($p[1]) }

$w.Flush()
[System.IO.File]::WriteAllBytes($destino, $salida.ToArray())
$w.Dispose(); $salida.Dispose()

$info = Get-Item $destino
"escrito: $($info.FullName)  ($($info.Length) bytes, $($pngs.Count) resoluciones: $($tamanos -join ', '))"
