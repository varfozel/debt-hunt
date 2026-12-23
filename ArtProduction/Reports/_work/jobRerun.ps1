# Waits for the main queue, then retries NEEDS_REVIEW variants (rerun_queue.txt) and force-rebuilds "module variant" lines (rerun_force.txt).
while (Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object { $_.CommandLine -like '*-File*jobResume.ps1*' }) { Start-Sleep -Seconds 15 }
$log = 'ArtProduction\Reports\_work\run.log'
$mods = (Get-Content 'ArtProduction\Reports\_work\rerun_queue.txt' -Raw).Trim() -split '\s+'
& 'ArtProduction\Source\_pipeline\run_list.ps1' @mods
foreach ($l in Get-Content 'ArtProduction\Reports\_work\rerun_force.txt' | Where-Object { $_.Trim() }) {
    $m, $v = $l.Trim() -split '\s+'
    $out = & 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b --factory-startup --python 'ArtProduction\Source\_pipeline\run_asset.py' -- $m --variant $v --force 2>&1
    $keep = $out | Select-String -Pattern '^DONE|^LOD0 bounds|Traceback|^\w*Error' | ForEach-Object { $_.Line }
    Add-Content $log "$(Get-Date -Format s) $m $v :: $($keep -join ' | ')"
}
Add-Content $log "$(Get-Date -Format s) RERUN_FINISHED"
