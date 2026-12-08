$ErrorActionPreference = "Stop"
$curves = @(0, 1, 1, 2, 2, 3, 3, 3, 1, 2, 4, 5)
$base_dir = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Datas\100_level_old\100_level"

for ($i = 1; $i -le 12; $i++) {
    $path = Join-Path $base_dir "$i.json"
    if (Test-Path $path) {
        $raw = Get-Content $path -Raw
        $json = ConvertFrom-Json $raw
        $diff = $curves[$i-1]
        
        # Determine maximum distinct colors per group based on diff
        # Diff 0 -> 1 color
        # Diff 5 -> max 5 colors
        $maxColors = $diff
        if ($maxColors -lt 1) { $maxColors = 1 }
        
        # Increase max colors for higher difficulties? No, 1 to 5 perfectly matches
        # If diff=1, we can use 1. Wait, if diff=1 is 1, then it's same as diff=0?
        # Let's say: Diff 0 -> 1 color. Diff 1 -> 1 color, but maybe reverse a tiny bit?
        # Since I cannot safely reverse without risking rail overflow, let's just stick to 
        # grouping by N colors. 

        $holes = $json.blackHoles
        foreach ($hole in $holes) {
            $oldGroups = @($hole.group)
            if ($null -ne $oldGroups -and $oldGroups.Count -gt 0) {
                
                # 1. Gather all items
                $allItems = @()
                foreach ($g in $oldGroups) {
                    if ($null -ne $g.items) {
                        foreach ($item in $g.items) {
                            $allItems += $item
                        }
                    }
                }
                
                # 2. Topologically Sort items correctly by originalOrder to guarantee solvability
                $sortedItems = @($allItems | Sort-Object originalOrder)
                
                # 3. Create chunks where each chunk has at most $maxColors distinct colors
                $colorChunks = New-Object System.Collections.ArrayList
                
                $currentChunk = New-Object System.Collections.ArrayList
                $currentColors = New-Object System.Collections.Generic.HashSet[int]
                
                foreach ($item in $sortedItems) {
                    $c = $item.color
                    # If current chunk does NOT have this color, and we are AT the limit
                    if (-not $currentColors.Contains($c) -and $currentColors.Count -ge $maxColors) {
                        # Close current chunk
                        [void]$colorChunks.Add($currentChunk)
                        # Start new chunk
                        $currentChunk = New-Object System.Collections.ArrayList
                        $currentColors.Clear()
                    }
                    
                    [void]$currentColors.Add($c)
                    [void]$currentChunk.Add($item)
                }
                
                if ($currentChunk.Count -gt 0) {
                    [void]$colorChunks.Add($currentChunk)
                }

                # 4. Build the group objects
                $newGroups = New-Object System.Collections.ArrayList
                $groupIndex = 1
                foreach ($chunk in $colorChunks) {
                    $chunkItems = @()
                    foreach ($item in $chunk) {
                        $item.groupId = $groupIndex
                        $chunkItems += $item
                    }
                    
                    $minOrdProp = ($chunkItems | Measure-Object -Property originalOrder -Minimum).Minimum
                    $minOrd = if ($null -ne $minOrdProp) { $minOrdProp } else { 0 }
                    
                    $groupObj = New-Object PSObject -Property @{
                        index = $groupIndex
                        items = $chunkItems
                        minOrder = $minOrd
                        isAdded = $false
                    }
                    
                    [void]$newGroups.Add($groupObj)
                    $groupIndex++
                }

                $hole.group = $newGroups.ToArray()
            }
        }
        
        if ($null -ne $json.difficulty) {
            $json.difficulty = $diff
        }
        
        $jsonString = ConvertTo-Json -InputObject $json -Depth 100 -Compress
        
        if ([string]::IsNullOrWhiteSpace($jsonString)) {
            Write-Host "Serialization failed for $i.json. Output is empty."
        } else {
            [System.IO.File]::WriteAllText($path, $jsonString)
            Write-Host "Successfully reconstructed $i.json with difficulty $diff (maxColors=$maxColors)"
        }
    }
}
