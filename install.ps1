param(
  [switch]$SkipBuild,
  [string]$TiaRoot = 'C:\Program Files\Siemens\Automation',
  [string]$TiaMcpRoot = '',
  [string]$TiaMcpExe = '',
  [string[]]$TiaVersions = @()
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

# Versiones de TIA Portal instaladas en este equipo.
$installed = @()
if ($TiaVersions.Count -gt 0) {
  $installed = @($TiaVersions)
} else {
  foreach ($v in '19','20','21') {
    if (Test-Path (Join-Path $TiaRoot "Portal V$v")) { $installed += $v }
  }
}
if ($installed.Count -eq 0) { throw 'No se encontró TIA Portal V19, V20 ni V21 en ' + $TiaRoot }

$installedOk = @()
foreach ($v in $installed) {
  try {
    if ($SkipBuild) {
      $pkg = Join-Path $root "addin\dist\v$v\TIAgentAI.AddIn.addin"
      if (-not (Test-Path $pkg)) { throw "No existe el paquete precompilado $pkg" }
      $userAddins = Join-Path $env:APPDATA "Siemens\Automation\Portal V$v\UserAddIns"
      if (-not (Test-Path $userAddins)) { New-Item -ItemType Directory -Force -Path $userAddins | Out-Null }
      $old = Join-Path $userAddins 'TiaAgente.AddIn.addin'
      if (Test-Path $old) { Remove-Item $old -Force }
      Copy-Item $pkg (Join-Path $userAddins 'TIAgentAI.AddIn.addin') -Force
      Write-Host "Add-In V$v instalado desde $pkg"
    } else {
      & (Join-Path $root 'addin\build.ps1') -TiaVersion $v -Install
      if ($LASTEXITCODE -ne 0) { throw 'Build/Publisher falló para V' + $v }
    }
    $installedOk += $v
  } catch {
    Write-Warning ("TIA Portal V${v}: no se pudo instalar el Add-In. " + $_.Exception.Message)
  }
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
if (Test-Path (Join-Path $src 'scripts')) { Copy-Item (Join-Path $src 'scripts') $dest -Recurse -Force }
Write-Host "Gateway copiado a: $dest"

$node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $node)) {
  $cmd = Get-Command node -ErrorAction SilentlyContinue
  if ($cmd) { $node = $cmd.Source }
}
if (-not $TiaMcpRoot -and $env:TIAGENT_AI_TIA_MCP_ROOT) { $TiaMcpRoot = $env:TIAGENT_AI_TIA_MCP_ROOT }
if (-not $TiaMcpExe -and $env:TIAGENT_AI_TIA_MCP) { $TiaMcpExe = $env:TIAGENT_AI_TIA_MCP }
if ($TiaMcpRoot -and -not (Test-Path $TiaMcpRoot)) { throw "No existe la carpeta TiaMcpRoot: $TiaMcpRoot" }
if ($TiaMcpExe -and -not (Test-Path $TiaMcpExe)) { throw "No existe el TiaMcpServer.exe indicado: $TiaMcpExe" }

if (Test-Path $node) {
  Write-Host ('Node: ' + (& $node --version))
  Push-Location $dest
  try {
    $helper = Join-Path $dest 'scripts\install-config.js'
    if (Test-Path $helper) {
      & $node $helper $TiaMcpRoot $TiaMcpExe
    } else {
      & $node -e "const c=require('./lib/config'); c.loadConfig(); console.log('Config: '+c.CONFIG_FILE)"
    }
  } finally { Pop-Location }
} else {
  Write-Warning 'No se encontro Node.js. Instalalo para que el Add-In arranque el gateway.'
}

Write-Host ''
Write-Host 'Instalacion terminada.'
if ($installedOk.Count -gt 0) { Write-Host ('Add-In instalado para TIA: ' + ($installedOk -join ', ')) }
if (-not $TiaMcpRoot -and -not $TiaMcpExe) {
  Write-Host 'Configura los motores MCP por version:'
  Write-Host '  .\install.ps1 -TiaMcpRoot "C:\ruta\a\TIA_Portal_Openness_MCP"'
  Write-Host '  o edita tiaMcpVersions en %APPDATA%\TIAgentAI\config.json.'
}
Write-Host '1. Cierra TIA Portal de las versiones afectadas (guarda antes el proyecto).'
Write-Host '2. Abre TIA Portal y el proyecto.'
Write-Host '3. En la tarjeta Add-Ins -> User Add-Ins, activa TIAgentAI.AddIn.addin si aparece desactivado.'
Write-Host '4. Clic derecho en el arbol del proyecto > TIAgent AI > Abrir TIAgent AI...'
Write-Host '5. En "Configurar claves" elige proveedor e introduce su clave API.'
Write-Host 'El gateway se arranca solo al abrir el Add-In. Logs: %LOCALAPPDATA%\TIAgentAI\logs'
