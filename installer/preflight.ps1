# Deteccion previa del instalador de TIAgent AI.
# Escribe el resultado en HKCU\Software\TIAgentAI\InstallerDetect.
# Solo lectura: no instala, no copia y no modifica la configuracion.
param([switch]$StopGateways)
$ErrorActionPreference = 'SilentlyContinue'

if ($StopGateways) {
    foreach ($p in 47821, 47831, 47832) {
        try {
            Invoke-RestMethod -Method Post -Uri ("http://127.0.0.1:" + $p + "/api/shutdown") -TimeoutSec 1 | Out-Null
        } catch { }
    }
    Start-Sleep -Milliseconds 700
    exit 0
}

$result = @{
    TIA_RUNNING  = '0'
    TIA_VERSIONS = ''
    NODE_PATH    = ''
    NODE_VERSION = ''
    NODE_OK      = '0'
    MCP_ROOT     = ''
    MCP_FOUND    = '0'
    CONFIG_FILE  = (Join-Path $env:APPDATA 'TIAgentAI\config.json')
}

function Get-NodeCandidatePaths {
    $list = New-Object System.Collections.Generic.List[string]
    $cmd = Get-Command node.exe -ErrorAction SilentlyContinue
    if ($cmd -and $cmd.Source) { $list.Add($cmd.Source) }
    $pf = [Environment]::GetFolderPath('ProgramFiles')
    $pf86 = [Environment]::GetFolderPath('ProgramFilesX86')
    if ($pf) { $list.Add((Join-Path $pf 'nodejs\node.exe')) }
    if ($pf86) { $list.Add((Join-Path $pf86 'nodejs\node.exe')) }
    if ($env:LOCALAPPDATA) { $list.Add((Join-Path $env:LOCALAPPDATA 'Programs\nodejs\node.exe')) }
    # Un Node ya configurado por el Add-In tambien es una fuente valida.
    $cfgFile = Join-Path $env:APPDATA 'TIAgentAI\config.json'
    if (Test-Path -LiteralPath $cfgFile) {
        try {
            $cfg = Get-Content -LiteralPath $cfgFile -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($cfg.addin -and $cfg.addin.nodePath) { $list.Add([string]$cfg.addin.nodePath) }
        } catch { }
    }
    return $list
}

function Find-Node {
    foreach ($candidate in (Get-NodeCandidatePaths)) {
        if ($candidate -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            try { return (Get-Item -LiteralPath $candidate).FullName } catch { }
        }
    }
    return ''
}

function Get-McpRootFromConfig {
    $cfgFile = Join-Path $env:APPDATA 'TIAgentAI\config.json'
    if (-not (Test-Path -LiteralPath $cfgFile)) { return '' }
    try {
        $cfg = Get-Content -LiteralPath $cfgFile -Raw -Encoding UTF8 | ConvertFrom-Json
    } catch { return '' }
    $exes = New-Object System.Collections.Generic.List[string]
    if ($cfg.tiaMcp -and $cfg.tiaMcp.exe) { $exes.Add([string]$cfg.tiaMcp.exe) }
    if ($cfg.tiaMcpVersions) {
        foreach ($prop in $cfg.tiaMcpVersions.PSObject.Properties) {
            if ($prop.Value -and $prop.Value.exe) { $exes.Add([string]$prop.Value.exe) }
        }
    }
    foreach ($exe in $exes) {
        if ($exe -match '(?i)^(.*)[\\/]runtime[\\/]v\d{2}[\\/]TiaMcpServer\.exe$') {
            $root = $Matches[1]
            if (Test-Path -LiteralPath (Join-Path $root 'runtime')) { return $root }
        }
    }
    return ''
}

function Test-McpRoot([string]$root) {
    if (-not $root) { return $false }
    foreach ($v in @('19', '20', '21')) {
        if (Test-Path -LiteralPath (Join-Path $root "runtime\v$v\TiaMcpServer.exe")) { return $true }
    }
    return $false
}

# TIA Portal abierto.
$procs = Get-Process -Name 'Siemens.Automation.Portal', 'Siemens.Engineering.AddIn.Loader.x64' -ErrorAction SilentlyContinue
if ($procs) { $result.TIA_RUNNING = '1' }

# Versiones de TIA Portal instaladas.
$versions = New-Object System.Collections.Generic.List[string]
$autRoots = @(
    (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'Siemens\Automation'),
    (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Siemens\Automation')
)
foreach ($v in @('19', '20', '21')) {
    foreach ($r in $autRoots) {
        if ($r -and (Test-Path -LiteralPath (Join-Path $r "Portal V$v"))) {
            if (-not $versions.Contains($v)) { $versions.Add($v) }
        }
    }
}
$result.TIA_VERSIONS = ($versions -join ',')

# Node.js 18+.
$node = Find-Node
if ($node) {
    $result.NODE_PATH = $node
    try {
        $versionText = (& $node --version 2>$null | Select-Object -First 1)
        if ($versionText) {
            $result.NODE_VERSION = ([string]$versionText).Trim()
            $majorText = $result.NODE_VERSION.TrimStart('v').Split('.')[0]
            $major = 0
            [void][int]::TryParse($majorText, [ref]$major)
            if ($major -ge 18) { $result.NODE_OK = '1' }
        }
    } catch { }
}

# Carpeta raiz del repositorio TIA_Portal_Openness_MCP.
$mcpRoot = Get-McpRootFromConfig
if (-not (Test-McpRoot $mcpRoot) -and $env:TIAGENT_AI_TIA_MCP_ROOT) {
    $mcpRoot = $env:TIAGENT_AI_TIA_MCP_ROOT
}
if (-not (Test-McpRoot $mcpRoot)) {
    $candidates = @(
        (Join-Path $env:USERPROFILE 'Documents\ANTIGRAVITY\Tia Portal Openess MCP'),
        (Join-Path $env:USERPROFILE 'Documents\TIA_Portal_Openness_MCP'),
        (Join-Path $env:USERPROFILE 'Documents\GitHub\TIA_Portal_Openness_MCP'),
        (Join-Path $env:USERPROFILE 'Documents\TIA Portal Openness MCP'),
        (Join-Path $env:USERPROFILE 'source\repos\TIA_Portal_Openness_MCP'),
        (Join-Path $env:USERPROFILE 'TIA_Portal_Openness_MCP')
    )
    foreach ($c in $candidates) {
        if (Test-McpRoot $c) { $mcpRoot = $c; break }
    }
}
if (Test-McpRoot $mcpRoot) {
    $result.MCP_ROOT = (Get-Item -LiteralPath $mcpRoot).FullName
    $result.MCP_FOUND = '1'
} else {
    $result.MCP_ROOT = ''
    $result.MCP_FOUND = '0'
}

# Publicar el resultado para Inno Setup.
try {
    $key = 'HKCU:\Software\TIAgentAI\InstallerDetect'
    Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -Path $key -Force | Out-Null
    foreach ($name in $result.Keys) {
        Set-ItemProperty -Path $key -Name $name -Value ([string]$result[$name]) -Type String -Force
    }
} catch { }

# Log de apoyo del instalador (sin claves API).
try {
    $logDir = Join-Path $env:LOCALAPPDATA 'TIAgentAI\logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $line = ('{0} TIA={1} RUNNING={2} NODE={3} ({4}) MCP={5}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $result.TIA_VERSIONS, $result.TIA_RUNNING, $result.NODE_OK, $result.NODE_VERSION, $result.MCP_FOUND)
    Add-Content -LiteralPath (Join-Path $logDir 'installer-preflight.log') -Value $line -Encoding UTF8
} catch { }
