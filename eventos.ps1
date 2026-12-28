# Monitorzinho - feed de eventos da Twitch (v9.52).
# IRC anonimo (justinfan): le subs, raids e bits do canal sem login.
# Grava eventos.jsonl local (fora do GitHub). Um processo so (mutex).
param([string]$Canal = 'weelziin')

$ErrorActionPreference = 'Continue'
$Pasta = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Pasta) { $Pasta = (Get-Location).Path }
$Arquivo = Join-Path $Pasta 'eventos.jsonl'

$mutex = $null
try {
    $criou = $false
    $mutex = [System.Threading.Mutex]::new($true, 'MonitorzinhoEventos', [ref]$criou)
    if (-not $criou) { exit 0 }
} catch {}

function Gravar-Evento([string]$Tipo, [string]$Texto) {
    try {
        $obj = [ordered]@{
            plataforma = 'Twitch'; tipo = $Tipo; texto = $Texto
            quando = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
        }
        Add-Content -LiteralPath $Arquivo -Value ($obj | ConvertTo-Json -Compress) -Encoding UTF8
    } catch {}
}

while ($true) {
    $cliente = $null; $leitor = $null; $escritor = $null
    try {
        $cliente = [System.Net.Sockets.TcpClient]::new()
        $cliente.ReceiveTimeout = 0
        $cliente.Connect('irc.chat.twitch.tv', 6667)
        $stream = $cliente.GetStream()
        $leitor = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::UTF8)
        $escritor = [System.IO.StreamWriter]::new($stream, [System.Text.Encoding]::UTF8)
        $escritor.AutoFlush = $true
        $escritor.WriteLine('CAP REQ :twitch.tv/tags twitch.tv/commands')
        $escritor.WriteLine('NICK justinfan' + (Get-Random -Minimum 10000 -Maximum 99999))
        $escritor.WriteLine('JOIN #' + $Canal)
        while ($true) {
            $linha = $leitor.ReadLine()
            if ($null -eq $linha) { break }
            if ($linha.StartsWith('PING')) {
                $escritor.WriteLine('PONG :tmi.twitch.tv')
                continue
            }
            $tags = @{}
            $resto = $linha
            if ($linha.StartsWith('@')) {
                $corte = $linha.IndexOf(' ')
                foreach ($par in ($linha.Substring(1, $corte - 1) -split ';')) {
                    $kv = $par -split '=', 2
                    if ($kv.Count -eq 2) { $tags[$kv[0]] = $kv[1] }
                }
                $resto = $linha.Substring($corte + 1)
            }
            $quem = ''
            if ($tags['display-name']) { $quem = $tags['display-name'] }
            elseif ($resto -match '^:([^!]+)!') { $quem = $Matches[1] }
            if ($resto -match ' USERNOTICE ') {
                $msgId = [string]$tags['msg-id']
                $sistema = ([string]$tags['system-msg']) -replace '\\s', ' '
                if ($msgId -in @('sub','resub','subgift','submysterygift','raid','announcement')) {
                    $texto = $sistema
                    if (-not $texto) { $texto = "$quem - $msgId" }
                    Gravar-Evento $msgId $texto
                }
            } elseif ($resto -match ' PRIVMSG ' -and $tags['bits']) {
                Gravar-Evento 'bits' ("$quem mandou " + $tags['bits'] + ' bits')
            }
        }
    } catch {
    } finally {
        try { if ($escritor) { $escritor.Dispose() } } catch {}
        try { if ($leitor) { $leitor.Dispose() } } catch {}
        try { if ($cliente) { $cliente.Close() } } catch {}
    }
    Start-Sleep -Seconds 20
}
