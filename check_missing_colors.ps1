$base_dir = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

for ($i = 1; $i -le 12; $i++) {
    $path = Join-Path $base_dir "$i.json"
    if (Test-Path $path) {
        $json = Get-Content $path -Raw | ConvertFrom-Json
        
        # Collect all arrow colors on the board
        $boardColors = New-Object System.Collections.Generic.HashSet[int]
        if ($null -ne $json.arrows) {
            foreach ($a in $json.arrows) {
                [void]$boardColors.Add($a.color)
            }
        }
        
        # Check every hole
        foreach ($hole in $json.blackHoles) {
            if ($null -ne $hole.group) {
                foreach ($g in $hole.group) {
                    if ($null -ne $g.items) {
                        foreach ($item in $g.items) {
                            if (-not $boardColors.Contains($item.color)) {
                                Write-Host "Level $i Hole requires color $($item.color), but NO arrow of this color is on board!"
                            }
                        }
                    }
                }
            }
        }
    }
}
