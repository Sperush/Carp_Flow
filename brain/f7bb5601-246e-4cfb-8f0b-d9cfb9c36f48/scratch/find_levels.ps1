$levels = 1..100
$results = @()
foreach ($lv in $levels) {
    $path = "$lv.json"
    if (Test-Path $path) {
        $content = Get-Content $path -Raw
        if ($content -match '"color":\s*(3|6|23)\b') {
            $results += $lv
        }
    }
}
$results -join ", "
