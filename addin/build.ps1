param(
  [ValidateSet('19','20','21')]
  [string]$TiaVersion = '21',
  [string]$TiaRoot = 'C:\Program Files\Siemens\Automation',
  [switch]$SkipPublish,
  [switch]$Install
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$portal = Join-Path $TiaRoot "Portal V$TiaVersion"
if (-not (Test-Path $portal)) { throw "No se encuentra TIA Portal V$TiaVersion en $portal" }

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$local = [Environment]::GetFolderPath('LocalApplicationData')
$staging = Join-Path $local "TIAgentAI\addin-build\v$TiaVersion"
$bin = Join-Path $staging 'bin'
$dist = Join-Path $root "dist\v$TiaVersion"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path $bin, $dist | Out-Null

$icon = Join-Path $root 'assets\TIAgentAI.ico'
$png = Join-Path $root 'assets\TIAgentAI.png'
if (-not (Test-Path $icon)) { throw "No se encuentra el icono $icon" }
if (-not (Test-Path $png)) { throw "No se encuentra el PNG $png" }

$systemRefs = @(
  'System.dll',
  'System.Core.dll',
  'System.Drawing.dll',
  'System.Windows.Forms.dll',
  'System.Net.Http.dll',
  'System.Web.dll',
  'System.Web.Extensions.dll',
  'System.Runtime.Serialization.dll'
)
$speechRef = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF\System.Speech.dll'
if (-not (Test-Path $speechRef)) { throw "No se encuentra System.Speech.dll de .NET Framework: $speechRef" }
$systemRefs += $speechRef
if ($TiaVersion -eq '21') {
  $sdk = Join-Path $portal 'PublicAPI\V21\net48'
  $tiaRefs = @(
    (Join-Path $sdk 'Siemens.Engineering.AddIn.Base.dll'),
    (Join-Path $sdk 'Siemens.Engineering.Base.dll'),
    (Join-Path $sdk 'Siemens.Engineering.AddIn.Utilities.dll')
  )
  $publisher = Join-Path $portal 'PublicAPI\V21\Siemens.Engineering.AddIn.Publisher.exe'
} else {
  $sdk = Join-Path $portal "PublicAPI\V$TiaVersion.AddIn"
  $tiaRefs = @(
    (Join-Path $sdk 'Siemens.Engineering.AddIn.dll'),
    (Join-Path $sdk 'Siemens.Engineering.AddIn.Permissions.dll'),
    (Join-Path $sdk 'Siemens.Engineering.AddIn.Utilities.dll')
  )
  $publisher = Join-Path $sdk 'Siemens.Engineering.AddIn.Publisher.exe'
}
foreach ($r in $tiaRefs) {
  if (-not (Test-Path $r)) { throw "No se encuentra el SDK de Add-In de TIA Portal V$TiaVersion ($r). Instala esa version de TIA Portal con el SDK/PublicAPI correspondiente." }
}
if (-not (Test-Path $publisher)) { throw "No se encuentra el Publisher de TIA Portal V${TiaVersion}: $publisher" }

$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
if (-not $sources.Count) { throw 'No hay fuentes .cs en src' }
$dll = Join-Path $bin 'TIAgentAI.AddIn.dll'
$cscArgs = @('/nologo', '/target:library', '/platform:x64', '/optimize+', '/langversion:5', '/codepage:65001', "/define:TIA_V$TiaVersion", "/win32icon:$icon", "/resource:$icon,TIAgentAI.icon.ico", "/resource:$png,TIAgentAI.icon.png", "/out:$dll")
foreach ($r in $systemRefs) { $cscArgs += "/r:$r" }
foreach ($r in $tiaRefs) { $cscArgs += "/r:$r" }
$cscArgs += $sources
Write-Host "Compilando $($sources.Count) fuente(s) para TIA Portal V$TiaVersion con csc..."
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc fallo con codigo $LASTEXITCODE" }
if (-not (Test-Path $dll)) { throw "No se genero $dll" }
Write-Host "DLL V$TiaVersion : $dll ($((Get-Item $dll).Length) bytes)"
if ($SkipPublish) { exit 0 }

$configSource = Join-Path $root "PackageConfiguration.v$TiaVersion.xml"
if (-not (Test-Path $configSource)) { throw "No se encuentra $configSource" }
Copy-Item $configSource (Join-Path $staging 'PackageConfiguration.xml') -Force
$config = Join-Path $staging 'PackageConfiguration.xml'
$stagedAddin = Join-Path $staging 'TIAgentAI.AddIn.addin'
$stagedLog = Join-Path $staging 'publish.log'
Push-Location $staging
try {
  & $publisher -f $config -o $stagedAddin -l $stagedLog -v -c
  $pubExit = $LASTEXITCODE
} finally { Pop-Location }
if ($pubExit -ne 0 -or -not (Test-Path $stagedAddin)) {
  Write-Host '--- publish.log ---'
  if (Test-Path $stagedLog) { Get-Content $stagedLog | Select-Object -Last 100 | ForEach-Object { Write-Host $_ } }
  throw "El Publisher V$TiaVersion fallo con codigo $pubExit"
}

$finalAddin = Join-Path $dist 'TIAgentAI.AddIn.addin'
Copy-Item $stagedAddin $finalAddin -Force
if (Test-Path $stagedLog) { Copy-Item $stagedLog (Join-Path $dist 'publish.log') -Force }
Write-Host "Add-In V$TiaVersion publicado: $finalAddin ($((Get-Item $finalAddin).Length) bytes)"

if ($Install) {
  $userAddins = Join-Path $env:APPDATA "Siemens\Automation\Portal V$TiaVersion\UserAddIns"
  if (-not (Test-Path $userAddins)) { New-Item -ItemType Directory -Force -Path $userAddins | Out-Null; Write-Host "Creada la carpeta UserAddIns: $userAddins" }
  $old = Join-Path $userAddins 'TiaAgente.AddIn.addin'
  if (Test-Path $old) { Remove-Item $old -Force; Write-Host "Eliminado el Add-In antiguo: $old" }
  $target = Join-Path $userAddins 'TIAgentAI.AddIn.addin'
  Copy-Item $finalAddin $target -Force
  Write-Host "Add-In V$TiaVersion instalado en UserAddIns: $target"
  Write-Host "Reinicia TIA Portal V$TiaVersion y activalo en la tarjeta Add-Ins si aparece desactivado."
}
