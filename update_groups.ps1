$curves = @(0, 1, 1, 2, 2, 3, 3, 3, 1, 2, 4, 5)
$base_dir = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

for ($i = 1; $i -le 12; $i++) {
    $path = Join-Path $base_dir "$i.json"
    if (Test-Path $path) {
        $json = Get-Content $path -Raw | ConvertFrom-Json
        $diff = $curves[$i-1]
        
        $holes = $json.blackHoles
        foreach ($hole in $holes) {
            $groups = $hole.group
            if ($null -ne $groups -and $groups.Count -gt 1) {
                # First, sort groups by minOrder ascending (Easiest base state)
                $sortedGroups = $groups | Sort-Object minOrder

                # Number of groups
                $n = $sortedGroups.Count
                
                # Determine how many elements to pick from the END first
                $numToReverse = [int][Math]::Round(($diff / 5.0) * $n)
                
                $result = New-Object System.Collections.ArrayList
                
                for ($k = 1; $k -le $numToReverse; $k++) {
                    [void]$result.Add($sortedGroups[$n - $k])
                }
                for ($k = 0; $k -lt ($n - $numToReverse); $k++) {
                    [void]$result.Add($sortedGroups[$k])
                }
                
                # Update the groups
                $hole.group = $result.ToArray()
            }
        }
        
        # Also update the 'difficulty' field if it exists
        if ($null -ne $json.difficulty) {
            $json.difficulty = $diff
        }
        
        # Save back to JSON
        $jsonString = $json | ConvertTo-Json -Depth 100
        Set-Content -Path $path -Value $jsonString
        Write-Host "Processed level $i with difficulty $diff"
    }
}
