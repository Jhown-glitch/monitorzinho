# limpar-loops.ps1 - lista e encerra somente os processos do atualizar.ps1
$lista = @(Get-CimInstance Win32_Process |
  Where-Object { $_.Name -match '^(powershell|pwsh)\.exe$' -and $_.CommandLine -match 'atualizar\.ps1' -and $_.ProcessId -ne $PID })
if (-not $lista) { 'Nenhum loop encontrado.'; return }
$lista | Format-Table ProcessId, ParentProcessId, CreationDate, CommandLine -Wrap
if ((Read-Host "Encerrar $($lista.Count) processo(s)? (s/n)") -eq 's') {
  $lista | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction Continue }
  'Encerrados.'
}
