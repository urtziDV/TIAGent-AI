param(
  [switch]$BuildAddIns,
  [string]$CertificateThumbprint = '',
  [string]$TimestampServer = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$repo = Split-Path -Parent $root

# Version unica para gateway, manifiestos e instalador.
$version = (Get-Content (Join-Path $repo 'gateway\package.json') -Raw -Encoding UTF8 | ConvertFrom-Json).version
if (-not $version) { throw 'No se pudo leer la version de gateway/package.json' }
foreach ($v in '19','20','21') {
  $manifest = Join-Path $repo "addin\PackageConfiguration.v$v.xml"
  if (-not (Test-Path $manifest)) { throw "Falta $manifest" }
  [xml]$xml = Get-Content $manifest -Raw -Encoding UTF8
  $node = $xml.SelectSingleNode("/*[local-name()='PackageConfiguration']/*[local-name()='Product']/*[local-name()='Version']")
  if (-not $node -or -not ([string]$node.InnerText).StartsWith($version + '.')) {
    throw "La version de $manifest no coincide con $version"
  }
}

if ($BuildAddIns) {
  foreach ($v in '19','21') {
    Write-Host "Compilando Add-In V$v..."
    & (Join-Path $repo 'addin\build.ps1') -TiaVersion $v
    if ($LASTEXITCODE -ne 0) { throw "Fallo el build del Add-In V$v" }
  }
}

$packages = @(
  (Join-Path $repo 'addin\dist\v19\TIAgentAI.AddIn.addin'),
  (Join-Path $repo 'addin\dist\v21\TIAgentAI.AddIn.addin')
)
foreach ($p in $packages) {
  if (-not (Test-Path $p)) { throw "Falta el paquete precompilado $p. Ejecuta .\addin\build.ps1 -TiaVersion 19/21 o usa -BuildAddIns." }
}

$isccCandidates = @(
  'C:\Program Files\Inno Setup 6\ISCC.exe',
  'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
  (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
  $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
  if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
  throw 'No se encuentra Inno Setup 6.7+ (ISCC.exe). Instalalo con: winget install --id JRSoftware.InnoSetup -e'
}

Write-Host "Version: $version"
Write-Host "ISCC: $iscc"
& $iscc "/DAppVersion=$version" (Join-Path $root 'TIAgentAI.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC fallo con codigo $LASTEXITCODE" }

$exe = Join-Path $root ("dist\TIAgentAI-Setup-$version.exe")
if (-not (Test-Path $exe)) { throw "No se genero $exe" }
Write-Host "Instalador: $exe ($((Get-Item $exe).Length) bytes)"

if ($CertificateThumbprint) {
  $signtool = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin' -Recurse -Filter 'signtool.exe' -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1
  if (-not $signtool) { throw 'No se encuentra signtool.exe.' }
  & $signtool.FullName sign /sha1 $CertificateThumbprint /fd SHA256 /tr $TimestampServer /td SHA256 $exe
  if ($LASTEXITCODE -ne 0) { throw "signtool fallo con codigo $LASTEXITCODE" }
  Write-Host 'Instalador firmado.'
} else {
  Write-Host 'Instalador sin firmar. Windows SmartScreen puede pedir confirmacion ("Mas informacion" > "Ejecutar de todas formas").'
}
