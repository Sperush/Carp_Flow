$path = "d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Scripts\Runtime\GameplaySystem\GameplayElements\Arrow.cs"
$content = Get-Content $path -Raw
$target = "while (_pathDistances[0] < _headPathDistance - _pathDistances.Count)"
$replacement = "while (_pathDistances.Count > 0 && _pathDistances[0] < _headPathDistance - _positions.Count)"
if ($content -match [regex]::Escape($target)) {
    $content = $content.Replace($target, $replacement)
    Set-Content -Path $path -Value $content
    Write-Host "Success"
} else {
    Write-Host "Target not found"
}
