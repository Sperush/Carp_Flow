$base_dir = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

$path = Join-Path $base_dir "8.json"
if (Test-Path $path) {
    $raw = Get-Content $path -Raw
    $json = ConvertFrom-Json $raw
    
    $boardColors = New-Object System.Collections.Generic.HashSet[int]
    if ($null -ne $json.arrows) {
        foreach ($a in $json.arrows) {
            [void]$boardColors.Add($a.color)
        }
    }
    
    foreach ($hole in $json.blackHoles) {
        if ($null -ne $hole.group) {
            foreach ($g in $hole.group) {
                if ($null -ne $g.items) {
                    $validItems = New-Object System.Collections.ArrayList
                    foreach ($item in $g.items) {
                        if ($boardColors.Contains($item.color)) {
                            [void]$validItems.Add($item)
                        } else {
                            Write-Host "Pruned ghost item with color $($item.color) from Level 8!"
                        }
                    }
                    $g.items = $validItems.ToArray()
                }
            }
        }
    }
    
    $jsonString = ConvertTo-Json -InputObject $json -Depth 100 -Compress
    [System.IO.File]::WriteAllText($path, $jsonString)
    Write-Host "Successfully fixed Level 8 original JSON."
}
