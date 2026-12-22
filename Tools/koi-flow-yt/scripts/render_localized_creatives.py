import os
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import edit_ep01_aso_v2 as mod_aso
import edit_ep01_dragon_v2 as mod_dragon
import edit_home_feed_creative as mod_home

ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt"
LOCALIZED_DIR = os.path.join(ROOT, "outputs", "Localized")

FONTS = {
    "JP": r"C:\Windows\Fonts\YuGothB.ttc",
    "KR": r"C:\Windows\Fonts\malgunbd.ttf",
    "TW": r"C:\Windows\Fonts\msjhbd.ttc",
}

def make_aso_headlines(pairs):
    base = [
        (0.0, 9.0, (255, 224, 102, 255), (255, 255, 255, 255)),
        (9.0, 16.2, (255, 255, 255, 255), (255, 166, 43, 255)),
        (16.2, 22.6, (255, 230, 109, 255), (255, 255, 255, 255)),
        (22.6, 28.7, (132, 240, 255, 255), (255, 255, 255, 255)),
        (28.7, 31.2, (255, 118, 118, 255), (255, 230, 109, 255)),
        (31.2, 34.8, (255, 224, 102, 255), (255, 255, 255, 255)),
    ]
    return [
        {"start": s, "end": e, "line1": l1, "color1": c1, "line2": l2, "color2": c2}
        for (s, e, c1, c2), (l1, l2) in zip(base, pairs)
    ]

def make_dragon_headlines(pairs):
    base = [
        (0.0, 9.0, (255, 255, 255, 255), (255, 224, 96, 255)),
        (9.0, 21.7, (255, 255, 255, 255), (255, 224, 96, 255)),
        (21.7, 25.4, (255, 230, 102, 255), (255, 255, 255, 255)),
        (25.4, 32.0, (255, 224, 92, 255), (255, 255, 255, 255)),
    ]
    return [
        {"start": s, "end": e, "line1": l1, "color1": c1, "line2": l2, "color2": c2}
        for (s, e, c1, c2), (l1, l2) in zip(base, pairs)
    ]

def make_home_headlines(pairs):
    base = [
        (0.0, 3.8, (255, 255, 255, 255), (255, 230, 102, 255)),
        (3.8, 12.25, (255, 255, 255, 255), (255, 230, 102, 255)),
        (12.25, 16.2, (255, 230, 102, 255), (255, 255, 255, 255)),
        (16.2, 21.2, (255, 224, 92, 255), (255, 255, 255, 255)),
    ]
    return [
        {"start": s, "end": e, "line1": l1, "color1": c1, "line2": l2, "color2": c2}
        for (s, e, c1, c2), (l1, l2) in zip(base, pairs)
    ]

JOBS = [
    ("JP", "JP01_Lv10_FailBait.mp4", mod_aso, make_aso_headlines([
        ("超激ムズ", "レベル10！"),
        ("反転ゲート！", "気をつけて！"),
        ("18コンボ！", "気持ちいい！"),
        ("池が凍結！", "氷を砕け！"),
        ("12/12 満タン！", "やばい！！"),
        ("99%が失敗！", "キミは勝てる？"),
    ])),
    ("JP", "JP02_DontFillPond_Dragon.mp4", mod_dragon, make_dragon_headlines([
        ("池をあふれ", "させるな！"),
        ("30コンボ超え", "快感パズル！"),
        ("13/13 限界！", "大ピンチ！！"),
        ("59コンボ！", "大逆転クリア！"),
    ])),
    ("JP", "JP03_HomeFeed_CyanKoi.mp4", mod_home, make_home_headlines([
        ("癒やしの", "錦鯉の池！"),
        ("タップでエサ", "ぐんぐん成長！"),
        ("レア錦鯉を", "解放＆強化！"),
        ("LV.5 MAX！", "ダイヤ+12%！"),
    ])),
    ("KR", "KR01_Lv10_FailBait.mp4", mod_aso, make_aso_headlines([
        ("극악 난이도", "레벨 10!"),
        ("역회전 게이트!", "조심해요!"),
        ("18 콤보!", "완벽해요!"),
        ("연못이 꽁꽁!", "얼음을 깨요!"),
        ("12/12 가득 참!", "큰일났다!!"),
        ("99% 실패!", "도전할래요?"),
    ])),
    ("KR", "KR02_DontFillPond_Dragon.mp4", mod_dragon, make_dragon_headlines([
        ("연못을 채우지", "마세요!"),
        ("30콤보 돌파", "힐링 퍼즐!"),
        ("13/13 위기!", "아슬아슬!!"),
        ("59 콤보!", "완벽 클리어!"),
    ])),
    ("KR", "KR03_HomeFeed_CyanKoi.mp4", mod_home, make_home_headlines([
        ("힐링 비단잉어", "나만의 연못!"),
        ("터치로 먹이주기", "쑥쑥 성장!"),
        ("신화 잉어", "해금 & 강화!"),
        ("LV.5 MAX!", "보석 +12%!"),
    ])),
    ("TW", "TW01_Lv10_FailBait.mp4", mod_aso, make_aso_headlines([
        ("地獄級難度", "第 10 關！"),
        ("反轉傳送門！", "小心陷阱！"),
        ("18 連擊！", "超順暢！"),
        ("魚池結冰了！", "快滑開破冰！"),
        ("12/12 滿池！", "糟了！！"),
        ("99%都失敗！", "換你挑戰！"),
    ])),
    ("TW", "TW02_DontFillPond_Dragon.mp4", mod_dragon, make_dragon_headlines([
        ("千萬別讓", "魚池爆滿！"),
        ("衝破30連擊", "超紓壓益智！"),
        ("13/13 危機！", "千鈞一髮！！"),
        ("59 連擊！", "極限翻盤！"),
    ])),
    ("TW", "TW03_HomeFeed_CyanKoi.mp4", mod_home, make_home_headlines([
        ("療癒系", "錦鯉魚池！"),
        ("點擊餵魚", "快速升級！"),
        ("解鎖神話魚", "收集強化！"),
        ("LV.5 MAX！", "寶石 +12%！"),
    ])),
]

def main():
    for market in ("JP", "KR", "TW"):
        os.makedirs(os.path.join(LOCALIZED_DIR, market), exist_ok=True)
        if not os.path.exists(FONTS[market]):
            raise FileNotFoundError(f"Missing font for {market}: {FONTS[market]}")

    for idx, (market, out_name, mod, headlines) in enumerate(JOBS, start=1):
        out_path = os.path.join(LOCALIZED_DIR, market, out_name)
        print(f"[{idx}/{len(JOBS)}] Rendering {market}/{out_name} ...", flush=True)
        mod.FONT_PATH = FONTS[market]
        mod.HEADLINES = headlines
        mod.OUTPUT_VIDEO = out_path
        mod.main()
        print(f"[{idx}/{len(JOBS)}] DONE {market}/{out_name} ({os.path.getsize(out_path):,} bytes)", flush=True)

    print("ALL_LOCALIZED_DONE", flush=True)

if __name__ == "__main__":
    main()
