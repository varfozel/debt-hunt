# Run explicitly from PowerShell. Scene builds never start Node or Sculta.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
$out = Join-Path $root 'Assets/Art/ProceduralProps'
New-Item -ItemType Directory -Path $out -Force | Out-Null
foreach ($source in Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.sculta' -File | Sort-Object Name) {
    $glb = Join-Path $out ($source.BaseName + '.glb')
    & npx.cmd -y -p sculta-3d@0.4.7 sculta eval --strict --scene --out $glb $source.FullName
    if ($LASTEXITCODE -ne 0) { throw "Sculta failed for $($source.Name)" }
    if (!(Test-Path -LiteralPath $glb -PathType Leaf)) { throw "Missing $glb" }
}
