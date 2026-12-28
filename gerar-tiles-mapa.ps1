# gerar-tiles-mapa.ps1 - gera tiles leves do mapa GTA 6 pro monitorzinho.
# Uso: coloque mapa.jpg (ex.: mapa oficial de Leonida, variante tela
# 2805x3840) nesta mesma pasta e rode:
#   powershell -ExecutionPolicy Bypass -File gerar-tiles-mapa.ps1
# A imagem mapa.jpg e os tiles ficam SO no notebook (nunca vao pro GitHub).
# Saida: mapa-tiles\z0|z1|z2\{x}_{y}.jpg + mapa-tiles\meta.json
param([string]$Mapa = '')

$ErrorActionPreference = 'Stop'
$Pasta = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Pasta) { $Pasta = (Get-Location).Path }
if (-not $Mapa) { $Mapa = Join-Path $Pasta 'mapa.jpg' }

if (-not (Test-Path -LiteralPath $Mapa -PathType Leaf)) {
    Write-Host "mapa.jpg nao encontrado em $Pasta"
    Write-Host "Baixe o mapa oficial de Leonida (rockstargames.com/VI/media,"
    Write-Host "Artwork & Wallpapers, variante tela), salve como mapa.jpg aqui"
    Write-Host "e rode este script de novo."
    exit 1
}

Add-Type -AssemblyName System.Drawing

$Tile = 512
# Larguras por nivel: z0 visao geral, z1 medio, z2 resolucao cheia.
$Larguras = @(1024, 2048, 0)
$Destino = Join-Path $Pasta 'mapa-tiles'
New-Item -ItemType Directory -Force -Path $Destino | Out-Null

$codecJpeg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() |
    Where-Object { $_.MimeType -eq 'image/jpeg' } | Select-Object -First 1
$encoderParams = New-Object System.Drawing.Imaging.EncoderParameters(1)
$encoderParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter(
    [System.Drawing.Imaging.Encoder]::Quality, [long]85)

$fonte = [System.Drawing.Image]::FromFile($Mapa)
try {
    $niveis = @()
    for ($z = 0; $z -lt $Larguras.Count; $z++) {
        $largura = $Larguras[$z]
        if ($largura -le 0 -or $largura -gt $fonte.Width) { $largura = $fonte.Width }
        $altura = [int][math]::Round($fonte.Height * $largura / $fonte.Width)
        $colunas = [int][math]::Ceiling($largura / $Tile)
        $linhas = [int][math]::Ceiling($altura / $Tile)
        $pastaZ = Join-Path $Destino ('z' + $z)
        New-Item -ItemType Directory -Force -Path $pastaZ | Out-Null

        $redim = New-Object System.Drawing.Bitmap($largura, $altura)
        try {
            $g = [System.Drawing.Graphics]::FromImage($redim)
            try {
                $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.DrawImage($fonte, 0, 0, $largura, $altura)
            } finally { $g.Dispose() }

            for ($ty = 0; $ty -lt $linhas; $ty++) {
                for ($tx = 0; $tx -lt $colunas; $tx++) {
                    $w = [math]::Min($Tile, $largura - $tx * $Tile)
                    $h = [math]::Min($Tile, $altura - $ty * $Tile)
                    $recorte = New-Object System.Drawing.Bitmap($Tile, $Tile)
                    try {
                        $gr = [System.Drawing.Graphics]::FromImage($recorte)
                        try {
                            $gr.Clear([System.Drawing.Color]::FromArgb(13, 21, 32))
                            $gr.DrawImage($redim,
                                (New-Object System.Drawing.Rectangle(0, 0, $w, $h)),
                                (New-Object System.Drawing.Rectangle(($tx * $Tile), ($ty * $Tile), $w, $h)),
                                [System.Drawing.GraphicsUnit]::Pixel)
                        } finally { $gr.Dispose() }
                        $arq = Join-Path $pastaZ ('{0}_{1}.jpg' -f $tx, $ty)
                        $recorte.Save($arq, $codecJpeg, $encoderParams)
                    } finally { $recorte.Dispose() }
                }
            }
        } finally { $redim.Dispose() }

        $niveis += @{
            z = $z; largura = $largura; altura = $altura; tile = $Tile
            colunas = $colunas; linhas = $linhas
        }
        Write-Host ("z{0}: {1}x{2}, {3}x{4} tiles" -f $z, $largura, $altura, $colunas, $linhas)
    }
    $meta = @{ niveis = $niveis } | ConvertTo-Json -Depth 4
    Set-Content -LiteralPath (Join-Path $Destino 'meta.json') -Value $meta -Encoding UTF8
    Write-Host "Pronto: tiles em $Destino"
} finally {
    $fonte.Dispose()
    $encoderParams.Dispose()
}
