$base_dir = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

for ($i = 1; $i -le 12; $i++) {
    $path = Join-Path $base_dir "$i.json"
    if (Test-Path $path) {
        $json = Get-Content $path -Raw | ConvertFrom-Json
        foreach ($hole in $json.blackHoles) {
            if ($null -eq $hole.group -or $hole.group.Count -eq 0) {
                Write-Host "Level $i has EMPTY group!"
            } else {
                $emptyItems = $false
                foreach ($g in $hole.group) {
                    if ($null -eq $g.items -or $g.items.Count -eq 0) {
                        $emptyItems = $true
                    }
                }
                if ($emptyItems) {
                    Write-Host "Level $i has EMPTY items in group!"
                }
            }
        }
    }
}
