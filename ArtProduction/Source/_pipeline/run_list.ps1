# Runs asset modules (all variants) through run_asset.py, skipping COMPLETED variants unless -Force.
# Usage: powershell -File run_list.ps1 dh_kit_deck dh_kit_leaf [-Force]
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Modules)
$force = $Modules -contains '-Force'
$Modules = $Modules | Where-Object { $_ -ne '-Force' }
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$ap = Split-Path -Parent (Split-Path -Parent $here)
$log = Join-Path $ap 'Reports\_work\run.log'
foreach ($m in $Modules) {
    $py = Get-Content (Join-Path $here "assets\$m.py") -Raw
    $aid = [regex]::Match($py, "ASSET_ID = '([^']+)'").Groups[1].Value
    $st = Get-Content (Join-Path $ap 'Reports\ProductionStatus.json') -Raw | ConvertFrom-Json
    $vars = $st.assets.$aid.variants.PSObject.Properties.Name
    foreach ($v in $vars) {
        $args2 = @('-b', '--factory-startup', '--python', (Join-Path $here 'run_asset.py'), '--', $m, '--variant', $v)
        if ($force) { $args2 += '--force' }
        $out = & $blender @args2 2>&1
        $err = $out | Select-String -Pattern 'Traceback|Error:|error' | Where-Object { $_ -notmatch 'HIPEW|Not freed|unfreed' }
        $done = $out | Select-String -Pattern '^DONE|^SKIP|LOD0 bounds'
        $line = "$(Get-Date -Format s) $m $v :: " + (($done | ForEach-Object { $_.Line }) -join ' | ')
        if ($err) { $line += ' :: ERR ' + (($out | Select-String -Pattern 'Traceback' -Context 0, 12 | ForEach-Object { $_.Context.PostContext }) -join ' / ') }
        Add-Content $log $line
        Write-Output $line
    }
}
