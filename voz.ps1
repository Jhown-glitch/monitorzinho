# voz.ps1 - assistente push-to-talk do monitorzinho (v9.51).
# Quem escuta e o notebook: reconhecimento nativo do Windows
# (System.Speech pt-BR), gramatica fechada de comandos, sem Python e
# sem instalar nada. Disparado escondido pelo servidor a cada toque no
# tablet; bloqueia so neste processo, nunca trava o servidor.
# Microfone so abre durante a escuta (~6s); nada e gravado.
param([int]$Porta = 8765)

$ErrorActionPreference = 'Continue'
$Pasta = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Pasta) { $Pasta = (Get-Location).Path }

function Gravar-Status($Estado, $Mensagem, $Acao, $Tela) {
    try {
        $obj = [ordered]@{ estado = $Estado; mensagem = $Mensagem; acao = $Acao; tela = $Tela
                           quando = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') }
        Set-Content -LiteralPath (Join-Path $Pasta 'voz-status.json') `
            -Value ($obj | ConvertTo-Json) -Encoding UTF8
    } catch {}
}
function Chamar-Servidor($Rota, $Corpo) {
    try {
        Invoke-RestMethod -Method Post -Uri ('http://127.0.0.1:' + $Porta + $Rota) `
            -ContentType 'application/json' -Body ($Corpo | ConvertTo-Json) -TimeoutSec 5 | Out-Null
        return $true
    } catch { return $false }
}

try { Add-Type -AssemblyName System.Speech } catch {
    Gravar-Status 'erro' 'reconhecimento de fala do Windows indisponivel' $null $null
    exit 1
}
$info = [System.Speech.Recognition.SpeechRecognitionEngine]::InstalledRecognizers() |
    Where-Object { $_.Culture.Name -eq 'pt-BR' } | Select-Object -First 1
if (-not $info) {
    Gravar-Status 'erro' 'reconhecedor pt-BR nao instalado: Configuracoes > Hora e idioma > Portugues > Opcoes > Reconhecimento de fala' $null $null
    exit 1
}

# Comandos: frase falada -> acao. Acoes: midia:<cmd>, abrir:<nome>, tela:<id>
$comandos = @(
    @{ frase = 'pausar';            acao = 'midia:play' }
    @{ frase = 'continuar';         acao = 'midia:play' }
    @{ frase = 'tocar';             acao = 'midia:play' }
    @{ frase = 'próxima música';    acao = 'midia:proxima' }
    @{ frase = 'música anterior';   acao = 'midia:anterior' }
    @{ frase = 'aumenta o volume';  acao = 'midia:volmais' }
    @{ frase = 'abaixa o volume';   acao = 'midia:volmenos' }
    @{ frase = 'abrir spotify';     acao = 'spotify' }
    @{ frase = 'mostrar clima';     acao = 'tela:clima' }
    @{ frase = 'mostrar agenda';    acao = 'tela:agenda' }
    @{ frase = 'mostrar mapa';      acao = 'tela:mapa' }
    @{ frase = 'mostrar fotos';     acao = 'tela:descanso' }
    @{ frase = 'mostrar spotify';   acao = 'tela:spotify' }
    @{ frase = 'mostrar créditos';  acao = 'tela:mucia' }
    @{ frase = 'mostrar desempenho'; acao = 'tela:stats' }
    @{ frase = 'modo gaming';       acao = 'tela:gaming' }
    @{ frase = 'modo streamer';     acao = 'tela:streamer' }
    @{ frase = 'abrir menu';        acao = 'tela:menu' }
)
# Abrir programas: frases geradas da whitelist local atalhos.json.
try {
    $arqAtalhos = Join-Path $Pasta 'atalhos.json'
    if (Test-Path -LiteralPath $arqAtalhos) {
        $lista = Get-Content -LiteralPath $arqAtalhos -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($grupo in $lista.grupos) {
            foreach ($item in $grupo.itens) {
                $nome = ([string]$item.nome).Trim()
                if ($nome) {
                    $comandos += @{ frase = ('abrir ' + $nome.ToLower()); acao = ('abrir:' + $nome) }
                }
            }
        }
    }
} catch {}

$rec = $null
try {
    $rec = New-Object System.Speech.Recognition.SpeechRecognitionEngine($info)
    $rec.SetInputToDefaultAudioDevice()
    $rec.InitialSilenceTimeout = [TimeSpan]::FromSeconds(5)
    $rec.EndSilenceTimeout = [TimeSpan]::FromSeconds(0.8)
    $rec.BabbleTimeout = [TimeSpan]::FromSeconds(4)
    $escolhas = New-Object System.Speech.Recognition.Choices
    foreach ($c in $comandos) {
        $gb = New-Object System.Speech.Recognition.GrammarBuilder($c.frase)
        $escolhas.Add((New-Object System.Speech.Recognition.SemanticResultValue($gb, $c.acao)))
    }
    $gramatica = New-Object System.Speech.Recognition.Grammar(
        (New-Object System.Speech.Recognition.GrammarBuilder($escolhas)))
    $rec.LoadGrammar($gramatica)
    Gravar-Status 'ouvindo' 'fala ai' $null $null
    $r = $rec.Recognize()
    if (-not $r -or $r.Confidence -lt 0.55) {
        Gravar-Status 'erro' 'nao entendi, tenta de novo (microfone padrao do Windows?)' $null $null
        exit 0
    }
    $acao = [string]$r.Semantics.Value
    if ($acao -like 'midia:*') {
        $ok = Chamar-Servidor '/api/musica/comando' @{ comando = $acao.Substring(6) }
        Gravar-Status $(if ($ok) { 'pronto' } else { 'erro' }) `
            $(if ($ok) { 'entendi: ' + $r.Text } else { 'Spotify fechado?' }) $acao $null
    } elseif ($acao -like 'abrir:*') {
        $nome = $acao.Substring(6)
        $ok = Chamar-Servidor '/api/abrir' @{ nome = $nome }
        Gravar-Status $(if ($ok) { 'pronto' } else { 'erro' }) `
            $(if ($ok) { 'abrindo ' + $nome } else { 'nao consegui abrir ' + $nome }) $acao $null
    } elseif ($acao -eq 'spotify') {
        $ok = Chamar-Servidor '/api/spotify/abrir' @{}
        Gravar-Status $(if ($ok) { 'pronto' } else { 'erro' }) `
            $(if ($ok) { 'abrindo o Spotify' } else { 'nao achei o Spotify' }) $acao $null
    } elseif ($acao -like 'tela:*') {
        Gravar-Status 'pronto' ('mostrando ' + $r.Text.Replace('mostrar ','')) $acao $acao.Substring(5)
    } else {
        Gravar-Status 'erro' 'comando desconhecido' $acao $null
    }
} catch {
    Gravar-Status 'erro' ('falha na escuta: ' + $_.Exception.Message) $null $null
} finally {
    if ($rec) { try { $rec.Dispose() } catch {} }
}
