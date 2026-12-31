param(
  [string]$TiaRoot = 'C:\Program Files\Siemens\Automation\Portal V21',
  [switch]$SkipPublish,
  [switch]$Install
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$api = Join-Path $TiaRoot 'PublicAPI\V21\net48'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$local = [Environment]::GetFolderPath('LocalApplicationData')
$staging = Join-Path $local 'TIAgentAI\addin-build'
$bin = Join-Path $staging 'bin'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$refs = @(
  (Join-Path $api 'Siemens.Engineering.AddIn.Base.dll'),
  (Join-Path $api 'Siemens.Engineering.Base.dll'),
  (Join-Path $api 'Siemens.Engineering.AddIn.Utilities.dll'),
  'System.dll',
  'System.Core.dll',
  'System.Drawing.dll',
  'System.Windows.Forms.dll',
  'System.Net.Http.dll',
  'System.Web.dll',
  'System.Web.Extensions.dll',
  'System.Runtime.Serialization.dll'
)
$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
if (-not $sources.Count) { throw 'No hay fuentes .cs en src' }
$dll = Join-Path $bin 'TIAgentAI.AddIn.dll'
$icon = Join-Path $root 'assets\TIAgentAI.ico'
$png = Join-Path $root 'assets\TIAgentAI.png'
if (-not (Test-Path $icon)) { throw "No se encuentra el icono $icon" }
if (-not (Test-Path $png)) { throw "No se encuentra el PNG $png" }
$argsList = @('/nologo', '/target:library', '/platform:x64', '/optimize+', '/langversion:5', '/codepage:65001', "/win32icon:$icon", "/resource:$icon,TIAgentAI.icon.ico", "/resource:$png,TIAgentAI.icon.png", "/out:$dll")
foreach ($r in $refs) { $argsList += "/r:$r" }
$argsList += $sources
Write-Host "Compilando $($sources.Count) fuente(s) con csc..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "csc fallo con codigo $LASTEXITCODE" }
if (-not (Test-Path $dll)) { throw "No se genero $dll" }
Write-Host "DLL: $dll ($((Get-Item $dll).Length) bytes)"
if ($SkipPublish) { exit 0 }

Copy-Item (Join-Path $root 'PackageConfiguration.xml') (Join-Path $staging 'PackageConfiguration.xml') -Force
$publisher = Join-Path $TiaRoot 'PublicAPI\V21\Siemens.Engineering.AddIn.Publisher.exe'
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
  throw "El Publisher fallo con codigo $pubExit"
}

$finalAddin = Join-Path $root 'TIAgentAI.AddIn.addin'
Copy-Item $stagedAddin $finalAddin -Force
if (Test-Path $stagedLog) { Copy-Item $stagedLog (Join-Path $root 'publish.log') -Force }
Write-Host "Add-In publicado: $finalAddin ($((Get-Item $finalAddin).Length) bytes)"

if ($Install) {
  $userAddins = Join-Path $env:APPDATA 'Siemens\Automation\Portal V21\UserAddIns'
  if (-not (Test-Path $userAddins)) { throw "No existe $userAddins. Abre TIA Portal V21 al menos una vez." }
  $old = Join-Path $userAddins 'TiaAgente.AddIn.addin'
  if (Test-Path $old) { Remove-Item $old -Force; Write-Host "Eliminado el Add-In antiguo: $old" }
  $target = Join-Path $userAddins 'TIAgentAI.AddIn.addin'
  Copy-Item $finalAddin $target -Force
  Write-Host "Add-In instalado en UserAddIns: $target"
  Write-Host 'Reinicia TIA Portal y activalo en la tarjeta Add-Ins si aparece desactivado.'
}
