# Prueba de integración del gateway (mock LLM + TIA MCP real).
# Ejecutar desde una consola con permisos para ver el proceso de TIA Portal
# (el gateway debe arrancar fuera de sandboxes que oculten TIA).
param(
  [string]$TiaMcpExe = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot              # ...\tiagent-ai
$mcp = $TiaMcpExe
if (-not $mcp) { $mcp = $env:TIAGENT_AI_TIA_MCP }
if (-not $mcp) { throw 'Indica el TiaMcpServer.exe con -TiaMcpExe o la variable TIAGENT_AI_TIA_MCP' }
if (-not (Test-Path $mcp)) { throw "No existe TiaMcpServer.exe: $mcp" }
$env:TIAGENT_AI_TIA_MCP = $mcp
$gw = Join-Path $root 'gateway'
$cfg = Join-Path $PSScriptRoot 'config.mock.json'
$logs = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $node)) { $node = (Get-Command node).Source }

$env:TIAGENT_AI_CONFIG = $cfg
$env:TIAGENT_AI_LOG_DIR = $logs
$env:TIAGENT_AI_CHECKPOINTS_DIR = Join-Path $logs 'checkpoints'
$env:TIAGENT_AI_CHATS_DIR = Join-Path $logs 'chats'
$env:TIAGENT_AI_CONTEXT_DIR = Join-Path $logs 'context'
$mockOut = Join-Path $logs 'mock.out.log'; $mockErr = Join-Path $logs 'mock.err.log'
$gwOut = Join-Path $logs 'gateway.out.log'; $gwErr = Join-Path $logs 'gateway.err.log'
Remove-Item $mockOut, $mockErr, $gwOut, $gwErr -ErrorAction SilentlyContinue

$mock = $null; $gateway = $null
try {
  $mock = Start-Process -FilePath $node -ArgumentList @('test\mock-llm.js', '47900') -WorkingDirectory $gw -PassThru -WindowStyle Hidden -RedirectStandardOutput $mockOut -RedirectStandardError $mockErr
  Start-Sleep -Milliseconds 400
  $gateway = Start-Process -FilePath $node -ArgumentList @('server.js') -WorkingDirectory $gw -PassThru -WindowStyle Hidden -RedirectStandardOutput $gwOut -RedirectStandardError $gwErr
  $ok = $false
  for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 500
    try {
      $h = Invoke-RestMethod -Uri 'http://127.0.0.1:47822/api/health' -TimeoutSec 2
      if ($h.ok) { $ok = $true; break }
    } catch { }
  }
  if (-not $ok) { throw 'El gateway no respondió en /api/health' }
  Write-Host 'Gateway y mock arrancados. Ejecutando tests...'
  & $node (Join-Path $gw 'test\run-tests.js') 47822
  $testExit = $LASTEXITCODE
  Write-Host "Tests exit=$testExit"
  if ($testExit -ne 0) { $global:LASTEXITCODE = $testExit }
}
finally {
  try { Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:47822/api/shutdown' -TimeoutSec 5 | Out-Null } catch { }
  Start-Sleep -Milliseconds 1800
  if ($gateway -and -not $gateway.HasExited) { try { Stop-Process -Id $gateway.Id -Force -ErrorAction SilentlyContinue } catch { } }
  if ($mock -and -not $mock.HasExited) { try { Stop-Process -Id $mock.Id -Force -ErrorAction SilentlyContinue } catch { } }
  Write-Host "Logs: $logs"
  foreach ($f in @('gateway.log','tia-mcp.log','gateway.err.log','mock.err.log')) {
    $p = Join-Path $logs $f
    if (Test-Path $p) { Write-Host ("--- $f (últimas 15 líneas) ---"); Get-Content $p -Tail 15 | ForEach-Object { Write-Host $_ } }
  }
}
if ($testExit) { exit $testExit }
