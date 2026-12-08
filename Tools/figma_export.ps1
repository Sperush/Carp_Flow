param([string]$Token)
# Exports curated Figma nodes to Assets/CarpFlow/Art. Usage: .\figma_export.ps1 -Token <figd_...>
$ErrorActionPreference = "Stop"
$file = "gurDEGZ2T2s9AYHex7kYKM"
$root = "d:\ProjectLearn3D\bento\Assets\CarpFlow\Art"
$h = @{ "X-Figma-Token" = $Token }

# folder => scale ; entries name=nodeId
$sets = @{
  "Backgrounds|1" = [ordered]@{
    "bg_game"="143:4395"; "bg_home"="117:2752"; "pond_donut"="143:4401"; "stream"="143:4397";
    "gate"="143:4416"; "dragon_green"="143:4418"; "loading_art"="267:1530"; "bar_top_home"="1:6"; "bar_bottom_game"="298:1837"
  }
  "UI|1.5" = [ordered]@{
    "panel_big"="113:2291"; "panel_header"="113:2274"; "panel_header_green"="113:2339"; "panel_inner"="126:4984";
    "btn_close"="121:4177"; "btn_green"="121:4246"; "btn_blue"="113:2482"; "btn_play"="113:2467";
    "btn_booster_frame"="96:1186"; "badge_round"="6:498"; "icon_ads"="139:1401"; "icon_speed"="113:2387"; "icon_setting"="113:2388";
    "icon_booster_locked"="6:537"; "slider_bg"="113:2697"; "slider_fill"="113:2476"; "task_slot"="57:454";
    "star_fill"="126:4476"; "star_empty"="126:4475"; "header_reward"="126:5040";
    "booster_1"="96:966"; "booster_2"="96:970"; "booster_3"="96:972";
    "icon_music"="113:2710"; "icon_sound"="113:2698"; "icon_haptic_off"="113:2702";
    "home_wheel"="218:1673"; "home_dailytask"="227:2018"; "home_noads"="129:5071"; "home_setting"="211:1636";
    "tab_bar"="126:4909"; "tab_selected"="126:4944"; "tab_separator"="3:96"; "tab_icon_home"="189:1631"; "tab_icon_shop"="269:1677"; "tab_icon_lock"="223:1970";
    "level_node_current"="117:3431"; "level_node_done"="117:3423";
    "task_item_bg"="4:1148"; "task_item_icon"="4:1152"; "icon_clock"="4:1088"; "icon_gift"="4:1064"; "icon_check"="4:1094";
    "spin_back"="225:1996"; "spin_ring"="225:1997"; "spin_wheel"="225:1998"; "spin_pointer"="225:1999";
    "noads_big"="5:2264";
    "shop_card_gems"="190:1732"; "shop_card_booster"="191:1817"; "shop_card_chest"="192:2014"; "shop_card_pass"="197:1547"; "shop_card_gift"="197:1507";
    "shop_section_gems"="190:1728"; "shop_section_booster"="191:1811"; "shop_section_chest"="192:1969"; "shop_section_special"="197:1500";
    "shop_btn_buy"="190:1774"; "currency_pill"="200:1498"; "toast_bg"="211:1596"
  }
  "Popups|1" = [ordered]@{
    "victory_dragon"="122:4306"; "victory_title"="112:792"; "victory_star"="112:2016";
    "failed_fish"="113:2217"; "failed_title"="112:2116";
    "noti_banner"="101:666"; "noti_bolt"="99:1759"; "noti_fish"="103:629"; "noti_stripes"="187:1400"; "noti_superhard"="101:665";
    "use_booster_1"="82:691"; "use_booster_2"="83:872"; "use_booster_3"="85:874"; "booster_unlock_icon"="121:4166"
  }
}

foreach ($k in $sets.Keys) {
  $folder, $scale = $k.Split("|")
  $dir = Join-Path $root $folder
  New-Item -ItemType Directory -Force $dir | Out-Null
  $map = $sets[$k]
  $ids = ($map.Values | Select-Object -Unique) -join ","
  $r = Invoke-RestMethod -Uri "https://api.figma.com/v1/images/$($file)?ids=$ids&format=png&scale=$scale" -Headers $h
  foreach ($name in $map.Keys) {
    $url = $r.images.($map[$name])
    if ($url) { Invoke-WebRequest $url -OutFile (Join-Path $dir "$name.png"); Write-Output "ok $folder/$name" }
    else { Write-Output "MISSING $folder/$name ($($map[$name]))" }
  }
}
