param(
  [switch]$SkipBuild,
  [string]$TiaMcpExe = ''
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

if (-not $SkipBuild) {
  & (Join-Path $root 'addin\build.ps1') -Install
  if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion/publicacion del Add-In' }
}

$local = [Environment]::GetFolderPath('LocalApplicationData')
$dest = Join-Path $local 'TIAgentAI\gateway'
$src = Join-Path $root 'gateway'
if (-not (Test-Path (Join-Path $src 'server.js'))) { throw "No se encuentra el gateway en $src" }

if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item (Join-Path $src 'server.js') $dest -Force
Copy-Item (Join-Path $src 'package.json') $dest -Force
Copy-Item (Join-Path $src 'lib') $dest -Recurse -Force
Copy-Item (Join-Path $src 'public') $dest -Recurse -Force
Write-Host "Gateway copiado a: $dest"

$node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $node)) {
  $cmd = Get-Command node -ErrorAction SilentlyContinue
  if ($cmd) { $node = $cmd.Source }
}
$mcp = $TiaMcpExe
if (-not $mcp) { $mcp = $env:TIAGENT_AI_TIA_MCP }
if ($mcp -and -not (Test-Path $mcp)) { throw "No existe el TiaMcpServer.exe indicado: $mcp" }

if (Test-Path $node) {
  Write-Host ('Node: ' + (& $node --version))
  Push-Location $dest
  try {
    # Crea %APPDATA%\TIAgentAI\config.json con la configuración por defecto si no existe.
    & $node -e "const c=require('./lib/config'); c.loadConfig(); console.log('Config: '+c.CONFIG_FILE)"
    if ($mcp) {
      $env:TIAGENT_AI_MCP_INSTALL = $mcp
      & $node -e "const c=require('./lib/config'),p=require('path'); const cfg=c.loadConfig(); cfg.tiaMcp=cfg.tiaMcp||{}; cfg.tiaMcp.exe=process.env.TIAGENT_AI_MCP_INSTALL; cfg.tiaMcp.cwd=p.dirname(cfg.tiaMcp.exe); c.saveConfig(cfg); console.log('TIA MCP configurado: '+cfg.tiaMcp.exe)"
    }
  } finally { Pop-Location }
} else {
  Write-Warning 'No se encontro Node.js. Instalalo (por ejemplo en C:\Program Files\nodejs) para que el Add-In arranque el gateway.'
}

$userAddins = Join-Path $env:APPDATA 'Siemens\Automation\Portal V21\UserAddIns'
$old = Join-Path $userAddins 'TiaAgente.AddIn.addin'
if (Test-Path $old) { Remove-Item $old -Force }
$target = Join-Path $userAddins 'TIAgentAI.AddIn.addin'
if (-not (Test-Path $target)) {
  $built = Join-Path $root 'addin\TIAgentAI.AddIn.addin'
  if (Test-Path $built) { Copy-Item $built $target -Force }
}

Write-Host ''
Write-Host 'Instalacion terminada.'
Write-Host '1. Configura el servidor TIA Portal Openness MCP:'
Write-Host '   .\install.ps1 -TiaMcpExe "C:\ruta\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"'
Write-Host '   (o edita tiaMcp.exe en %APPDATA%\TIAgentAI\config.json).'
Write-Host '2. Cierra TIA Portal por completo (guarda antes el proyecto).'
Write-Host '3. Abre TIA Portal y el proyecto.'
Write-Host '4. Abre la tarjeta Add-Ins, abre User Add-Ins y activa "TIAgentAI.AddIn.addin".'
Write-Host '5. Clic derecho en el arbol del proyecto > TIAgent AI > Abrir TIAgent AI...'
Write-Host '6. En "Configurar claves" introduce la clave API del proveedor.'
Write-Host 'El gateway se arranca solo la primera vez. Logs: %LOCALAPPDATA%\TIAgentAI\logs'
