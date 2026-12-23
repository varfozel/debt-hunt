# Lists variants that are not COMPLETED with the failing validation keys.
param([string]$Batch = '')
$ap = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path))
$st = Get-Content (Join-Path $ap 'Reports\ProductionStatus.json') -Raw | ConvertFrom-Json
foreach ($p in $st.assets.PSObject.Properties) {
    if ($Batch -and $p.Value.batch -ne $Batch) { continue }
    foreach ($v in $p.Value.variants.PSObject.Properties) {
        $s = $v.Value.status
        if ($s -eq 'COMPLETED' -or $s -eq 'PENDING') { continue }
        $msg = "$($p.Name) $($v.Name) $s"
        $rp = Join-Path $ap "Reports\$($p.Name)\$($v.Name).json"
        if (Test-Path $rp) {
            $r = Get-Content $rp -Raw | ConvertFrom-Json
            $val = $r.validation
            foreach ($k in $val.triangle_caps.PSObject.Properties) { if (-not $k.Value.pass) { $msg += " | tris $($k.Name) $($k.Value.actual)>$($k.Value.cap)" } }
            if (-not $val.dimensions.pass) { $msg += " | dims spec=$($val.dimensions.spec_xyz -join ',') act=$($val.dimensions.actual_xyz -join ',')" }
            if (-not $val.pivot.pass) { $msg += " | pivot $($val.pivot | ConvertTo-Json -Compress)" }
            foreach ($c in $val.fbx_reimport) { if (-not ($c.tris_match -and $c.dims_match)) { $msg += " | fbx $($c.file)" } }
            foreach ($k in $val.PSObject.Properties) { if ($k.Value.pass -eq $false -and $k.Name -notin 'dimensions', 'pivot') { $msg += " | $($k.Name)" } }
        }
        Write-Output $msg
    }
}
