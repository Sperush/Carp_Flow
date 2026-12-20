"""Localize KoiFlow_Tier1_VO_Female_US.mp4 into JP, KR, and TW:
- Replaces the bottom slanted UIgameCK ribbon body (opaque repaint, no double-shadow)
  with 2x supersampled 3D-extruded native CJK cartoon headlines matching the exact 8 beats.
- Synthesizes matching Female Neural voiceovers (ja-JP-NanamiNeural, ko-KR-SunHiNeural,
  zh-TW-HsiaoChenNeural) over the exact same Cozy Sunny BGM + airy transition whooshes
  with sidechain ducking and loudnorm=-14 LUFS.
- Saves primary files to C:\\Users\\Admin\\Videos\\Creative\\KoiFlow_Tier1_VO_Female_{JP,KR,TW}.mp4
  and copies US/JP/KR/TW to outputs\\Voiced\\{US,JP,KR,TW}\\{M}04_Tier1_4Worlds_Female.mp4.
"""

from __future__ import annotations

import asyncio
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import wave

import edge_tts
import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()

ORIG_SCRATCH = r"C:\Users\Admin\.gemini\antigravity\brain\fdd8d84b-197b-4107-8906-f382da68a418\scratch"
QA_DIR = r"C:\Users\Admin\.gemini\antigravity\brain\f2ac5985-ec49-49f6-84b4-8010851b4de8\scratch"
CREATIVE_DIR = r"C:\Users\Admin\Videos\Creative"
US_SRC = os.path.join(CREATIVE_DIR, "KoiFlow_Tier1_VO_Female_US.mp4")
BGM_PATH = os.path.join(ORIG_SCRATCH, "bgm_candidates", "gone_fishin.mp3")
OUT_VOICED_ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt\outputs\Voiced"

OUT_W, OUT_H = 1080, 1920
FPS = 30
DURATION = 27.0
TOTAL_FRAMES = int(round(DURATION * FPS))  # 810
SR = 48000
TOTAL_N = int(round(DURATION * SR))

# Exact slanted ribbon geometry from build_creative.py
RIBBON_Y_LEFT = 1606.0
RIBBON_Y_RIGHT = 1543.0
RIBBON_SLOPE = (RIBBON_Y_RIGHT - RIBBON_Y_LEFT) / float(OUT_W)
RIBBON_WHITE_PX = 20.0
_RB_Y0 = 1520
_RB_H = OUT_H - _RB_Y0  # 400 px

_Y_GRID, _X_GRID = np.mgrid[0:OUT_H, 0:OUT_W].astype(np.float32)
_RIBBON_TOP_Y = (RIBBON_Y_LEFT + RIBBON_SLOPE * _X_GRID).astype(np.float32)
_RB_DIST = (_Y_GRID - _RIBBON_TOP_Y)[_RB_Y0:, :]
_RB_WHITE_MASK = (
    np.clip((_RB_DIST + 0.7) / 1.4, 0.0, 1.0)
    * np.clip((RIBBON_WHITE_PX + 0.7 - _RB_DIST) / 1.4, 0.0, 1.0)
).astype(np.float32)
_RB_COLOR_MASK = np.clip((_RB_DIST - RIBBON_WHITE_PX + 0.7) / 1.4, 0.0, 1.0).astype(np.float32)
_RB_GRAD_T = np.clip((_RB_DIST - RIBBON_WHITE_PX) / float(OUT_H - 1570.0), 0.0, 1.0).astype(np.float32)[..., None]

# Exact 8 ribbon palettes & timings
RIBBON_BEATS = [
    # (t_start, t_end, top_rgb, bot_rgb, stroke_rgb, base_font_1x, line_gap_1x, is_cta)
    (0.00, 3.40, (252, 150, 0), (248, 114, 0), (84, 28, 0), 86, 10, False),
    (3.40, 5.40, (142, 38, 250), (110, 20, 222), (38, 0, 88), 84, 10, False),
    (5.40, 7.40, (0, 174, 255), (0, 122, 232), (0, 36, 94), 84, 10, False),
    (7.40, 9.60, (252, 58, 52), (214, 18, 42), (84, 0, 16), 86, 10, False),
    (9.60, 13.80, (34, 209, 70), (16, 163, 48), (4, 66, 20), 80, 10, False),
    (13.80, 18.80, (247, 49, 146), (221, 26, 122), (89, 0, 43), 78, 10, False),
    (18.80, 22.80, (138, 41, 247), (107, 20, 219), (38, 0, 88), 86, 10, False),
    (22.80, 27.05, (252, 143, 0), (249, 118, 0), (84, 28, 0), 108, 0, True),
]

TRANSITION_TIMES = [
    (0.10, False, 0.55),
    (3.22, False, 0.85),
    (5.22, True, 0.95),
    (7.22, False, 0.85),
    (9.40, True, 1.00),
    (13.62, False, 0.80),
    (18.62, False, 0.78),
    (22.62, True, 0.95),
]

MARKETS = {
    "JP": {
        "font": r"C:\Windows\Fonts\YuGothB.ttc",
        "voice": "ja-JP-NanamiNeural",
        "rate": "+6%",
        "headlines": [
            ["1つの池、", "4つの世界！"],
            ["ハロウィン", "ハーベスト！"],
            ["クリスマス", "フロスト！"],
            ["旧正月", "フェス！"],
            ["8章以上！", "無限の楽しさ！"],
            ["29種の神話錦鯉", "コンプリート！"],
            ["最高に", "癒やされる！"],
            ["今すぐプレイ！"],
        ],
        "cues": [
            ("01_hook", 0.25, 2.85, "穏やかな1つの池に、4つの魔法の世界！"),
            ("02a_hal", 3.55, 1.65, "ハロウィンを旅して、"),
            ("02b_xmas", 5.55, 1.65, "雪降るクリスマスを泳ぎ、"),
            ("02c_tet", 7.55, 1.85, "華やかな旧正月をお祝いしよう！"),
            ("03_gate", 9.85, 3.55, "8つ以上の章で、龍門の頂を目指そう！"),
            ("04_koi", 14.05, 4.35, "29種の美しい錦鯉を集めて、伝説のレインボー錦鯉を解放しよう！"),
            ("05_sfx", 19.05, 3.30, "18種の癒やしサウンドで、心ほどけるリラックスタイム！"),
            ("06_cta", 23.15, 3.25, "あなただけの癒やしの池へ！今すぐ無料で遊ぼう！"),
        ],
    },
    "KR": {
        "font": r"C:\Windows\Fonts\malgunbd.ttf",
        "voice": "ko-KR-SunHiNeural",
        "rate": "+6%",
        "headlines": [
            ["하나의 연못,", "4개의 세상!"],
            ["할로윈", "하베스트!"],
            ["크리스마스", "프로스트!"],
            ["설날 축제", "테마!"],
            ["8개+ 챕터", "끝없는 재미!"],
            ["29종 신화 잉어", "모두 수집!"],
            ["완벽한", "힐링 사운드!"],
            ["지금 플레이!"],
        ],
        "cues": [
            ("01_hook", 0.25, 2.85, "평화로운 하나의 연못, 네 가지 마법의 세상!"),
            ("02a_hal", 3.55, 1.65, "할로윈 축제를 지나,"),
            ("02b_xmas", 5.55, 1.65, "겨울 크리스마스를 헤엄치고,"),
            ("02c_tet", 7.55, 1.85, "화려한 설날까지 함께 즐겨요!"),
            ("03_gate", 9.85, 3.55, "여덟 개 이상의 챕터를 따라 용문에 도전하세요!"),
            ("04_koi", 14.05, 4.35, "스물아홉 종의 비단잉어를 모으고 전설의 무지개 잉어를 해금하세요!"),
            ("05_sfx", 19.05, 3.30, "열여덟 가지 힐링 사운드 팩으로 완벽한 휴식을!"),
            ("06_cta", 23.15, 3.25, "나만의 힐링 연못이 기다려요! 지금 무료로 플레이하세요!"),
        ],
    },
    "TW": {
        "font": r"C:\Windows\Fonts\msjhbd.ttc",
        "voice": "zh-TW-HsiaoChenNeural",
        "rate": "+6%",
        "headlines": [
            ["一座魚池，", "四大奇幻世界！"],
            ["萬聖節", "豐收之夜！"],
            ["聖誕節", "冰雪奇境！"],
            ["農曆新年", "喜慶登場！"],
            ["8大以上章節", "無限樂趣！"],
            ["收集 29 種", "神話錦鯉！"],
            ["超級無敵", "療癒紓壓！"],
            ["立即遊玩！"],
        ],
        "cues": [
            ("01_hook", 0.25, 2.85, "一座寧靜的魚池，四個奇幻世界！"),
            ("02a_hal", 3.55, 1.65, "闖進萬聖節豐收夜，"),
            ("02b_xmas", 5.55, 1.65, "悠游聖誕冰雪奇境，"),
            ("02c_tet", 7.55, 1.85, "一起歡慶農曆新年！"),
            ("03_gate", 9.85, 3.55, "跨越八大精緻章節，一路躍上龍門！"),
            ("04_koi", 14.05, 4.35, "收集二十九種絕美錦鯉，解鎖傳說中的彩虹神話魚！"),
            ("05_sfx", 19.05, 3.30, "十八組療癒音效包，讓你徹底放鬆紓壓！"),
            ("06_cta", 23.15, 3.25, "專屬的禪意魚池等你來，現在就免費開玩！"),
        ],
    },
}


def clamp01(x: float) -> float:
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def lerp_rgb(c1, c2, t: float):
    return (lerp(c1[0], c2[0], t), lerp(c1[1], c2[1], t), lerp(c1[2], c2[2], t))


def ease_out_cubic(t: float) -> float:
    t = clamp01(t)
    return 1.0 - (1.0 - t) ** 3


def ease_in_out_cubic(t: float) -> float:
    t = clamp01(t)
    return 4.0 * t * t * t if t < 0.5 else 1.0 - ((-2.0 * t + 2.0) ** 3) / 2.0


def ease_out_back(t: float) -> float:
    t = clamp01(t)
    c1 = 1.70158
    c3 = c1 + 1.0
    return 1.0 + c3 * ((t - 1.0) ** 3) + c1 * ((t - 1.0) ** 2)


def get_ribbon_colors(t: float):
    xf_half = 0.22
    for idx in range(len(RIBBON_BEATS) - 1):
        bnd = RIBBON_BEATS[idx][1]
        if bnd - xf_half <= t <= bnd + xf_half:
            p = ease_in_out_cubic((t - (bnd - xf_half)) / (2.0 * xf_half))
            return (
                lerp_rgb(RIBBON_BEATS[idx][2], RIBBON_BEATS[idx + 1][2], p),
                lerp_rgb(RIBBON_BEATS[idx][3], RIBBON_BEATS[idx + 1][3], p),
            )
    for b in RIBBON_BEATS:
        if b[0] <= t < b[1]:
            return b[2], b[3]
    return RIBBON_BEATS[-1][2], RIBBON_BEATS[-1][3]


def build_watermark_tile() -> np.ndarray:
    tile_w, tile_h = 1440, _RB_H
    ss = 2
    img = Image.new("L", (tile_w * ss, tile_h * ss), 0)
    d = ImageDraw.Draw(img)
    col = 255
    lw = 6

    def draw_fish_outline(cx, cy, sc=1.0, flip=False):
        sx = -sc if flip else sc
        body = [(cx + math.cos(2.0 * math.pi * k / 20.0) * 58 * sx, cy + math.sin(2.0 * math.pi * k / 20.0) * 30 * sc) for k in range(20)]
        d.line(body + [body[0]], fill=col, width=lw, joint="curve")
        tx = cx - 54 * sx
        d.line([(tx, cy), (tx - 38 * sx, cy - 28 * sc), (tx - 38 * sx, cy + 28 * sc), (tx, cy)], fill=col, width=lw, joint="curve")
        ex = cx + 28 * sx
        d.ellipse([ex - 6 * sc, cy - 10 * sc, ex + 6 * sc, cy + 2 * sc], outline=col, width=4)
        gx = cx + 8 * sx
        d.arc([gx - 12 * sc, cy - 18 * sc, gx + 12 * sc, cy + 18 * sc], start=110 if not flip else -70, end=250 if not flip else 70, fill=col, width=4)

    def draw_sparkle(cx, cy, r):
        pts = [
            (cx, cy - r), (cx + r * 0.28, cy - r * 0.28), (cx + r, cy), (cx + r * 0.28, cy + r * 0.28),
            (cx, cy + r), (cx - r * 0.28, cy + r * 0.28), (cx - r, cy), (cx - r * 0.28, cy - r * 0.28),
        ]
        d.line(pts + [pts[0]], fill=col, width=lw - 1, joint="curve")

    def draw_wave(x0, y0, length, amp):
        d.line([(x0 + (k / 35.0) * length, y0 + math.sin((k / 35.0) * 2.0 * math.pi) * amp) for k in range(36)], fill=col, width=lw, joint="curve")

    for base_x in (0, tile_w * ss, -tile_w * ss):
        draw_fish_outline(base_x + 210, 290, 1.15, False)
        draw_fish_outline(base_x + 1020, 560, 1.05, True)
        draw_fish_outline(base_x + 1980, 260, 1.25, False)
        draw_fish_outline(base_x + 2660, 580, 0.95, True)
        for bx, by, br in [
            (460, 175, 42), (550, 275, 22), (820, 240, 54), (1320, 190, 36),
            (1440, 620, 48), (1680, 430, 30), (2220, 490, 56), (2400, 180, 32),
            (60, 560, 38), (640, 640, 40),
        ]:
            d.ellipse([base_x + bx - br, by - br, base_x + bx + br, by + br], outline=col, width=lw)
        for sx, sy, sr in [(340, 580, 44), (1180, 310, 34), (1760, 210, 42), (2420, 610, 38)]:
            draw_sparkle(base_x + sx, sy, sr)
        draw_wave(base_x + 680, 450, 280, 22)
        draw_wave(base_x + 1480, 240, 260, 18)
        draw_wave(base_x + 2100, 680, 300, 20)

    small = img.resize((tile_w, tile_h), resample=Image.Resampling.LANCZOS)
    return (np.asarray(small, dtype=np.float32) / 255.0) * 0.145


def make_cjk_text_sprite(font_path: str, lines: list[str], stroke_rgb, base_font_1x: int, line_gap_1x: int, tilt_deg: float = 3.0) -> np.ndarray:
    ss = 2
    cw, ch = OUT_W * ss, 360 * ss
    max_w_ss = 960 * ss
    max_h_ss = 248 * ss

    probe = ImageDraw.Draw(Image.new("RGBA", (10, 10)))
    sz = base_font_1x
    while sz >= 42:
        font = ImageFont.truetype(font_path, size=sz * ss)
        sw = max(4, int(round(sz * 0.11 * ss)))
        metrics = []
        for ln in lines:
            bb = probe.textbbox((0, 0), ln, font=font, stroke_width=sw)
            metrics.append((ln, bb[2] - bb[0], bb[3] - bb[1], bb[0], bb[1]))
        gap = line_gap_1x * ss
        total_w = max(m[1] for m in metrics)
        total_h = sum(m[2] for m in metrics) + gap * max(0, len(lines) - 1)
        if total_w <= max_w_ss and total_h <= max_h_ss:
            break
        sz -= 4

    font = ImageFont.truetype(font_path, size=sz * ss)
    sw = max(4, int(round(sz * 0.11 * ss)))
    ext_sw = sw + 2
    gap = line_gap_1x * ss
    line_metrics = []
    for ln in lines:
        bb = probe.textbbox((0, 0), ln, font=font)
        line_metrics.append((ln, bb[2] - bb[0], bb[3] - bb[1], bb[0], bb[1]))
    total_h = sum(m[2] for m in line_metrics) + gap * max(0, len(lines) - 1)
    y_start = (ch - total_h) // 2 - 6 * ss
    stroke_rgba = (*stroke_rgb, 255)

    # Drop shadow
    sh_layer = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    sh_d = ImageDraw.Draw(sh_layer)
    cur_y = y_start
    for ln, tw, th, bx0, by0 in line_metrics:
        x = (cw - tw) // 2 - bx0
        y = cur_y - by0 + 20 * ss
        sh_d.text((x, y), ln, font=font, fill=(0, 0, 0, 130), stroke_width=ext_sw, stroke_fill=(0, 0, 0, 130))
        cur_y += th + gap
    sh_layer = sh_layer.filter(ImageFilter.GaussianBlur(radius=14))

    # 3D vertical extrusion + crisp outline + pure white face
    fg_layer = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    fg_d = ImageDraw.Draw(fg_layer)
    cur_y = y_start
    for ln, tw, th, bx0, by0 in line_metrics:
        x = (cw - tw) // 2 - bx0
        y = cur_y - by0
        for dy in (18, 14, 10, 6, 3):
            fg_d.text((x, y + dy), ln, font=font, fill=stroke_rgba, stroke_width=ext_sw, stroke_fill=stroke_rgba)
        fg_d.text((x, y), ln, font=font, fill=(255, 255, 255, 255), stroke_width=sw, stroke_fill=stroke_rgba)
        cur_y += th + gap

    combined = Image.alpha_composite(sh_layer, fg_layer)
    rotated = combined.rotate(tilt_deg, resample=Image.Resampling.BICUBIC, expand=False)
    down = rotated.resize((OUT_W, 360), resample=Image.Resampling.LANCZOS)
    return np.asarray(down, dtype=np.uint8)


def repaint_ribbon_body(frame_rgb: np.ndarray, top_rgb, bot_rgb, watermark_tile: np.ndarray, t: float) -> np.ndarray:
    """Opaque repaint of slanted ribbon body + white stripe WITHOUT re-applying shadow above it."""
    roi = frame_rgb[_RB_Y0:, :].astype(np.float32)
    c_top = np.array(top_rgb, dtype=np.float32)[None, None, :]
    c_bot = np.array(bot_rgb, dtype=np.float32)[None, None, :]
    body = c_top * (1.0 - _RB_GRAD_T) + c_bot * _RB_GRAD_T

    tile_w = watermark_tile.shape[1]
    shift = int(t * 22.0) % tile_w
    xs = (np.arange(OUT_W) + shift) % tile_w
    wm = watermark_tile[:, xs][..., None]
    body = body * (1.0 - wm) + 255.0 * wm

    cm = _RB_COLOR_MASK[..., None]
    wm_stripe = _RB_WHITE_MASK[..., None]
    roi = roi * (1.0 - cm) + body * cm
    roi = roi * (1.0 - wm_stripe) + 255.0 * wm_stripe
    frame_rgb[_RB_Y0:, :] = np.clip(roi, 0, 255).astype(np.uint8)
    return frame_rgb


def composite_sprite_scaled(frame_rgb: np.ndarray, sprite_rgba: np.ndarray, cx: int, cy: int, scale: float, alpha: float) -> np.ndarray:
    if alpha <= 0.004 or scale <= 0.01:
        return frame_rgb
    sh, sw = sprite_rgba.shape[:2]
    if abs(scale - 1.0) > 0.004:
        nw = max(1, int(round(sw * scale)))
        nh = max(1, int(round(sh * scale)))
        sp = np.asarray(Image.fromarray(sprite_rgba, mode="RGBA").resize((nw, nh), resample=Image.Resampling.BILINEAR), dtype=np.uint8)
    else:
        sp = sprite_rgba
        nw, nh = sw, sh
    x0, y0 = cx - nw // 2, cy - nh // 2
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(OUT_W, x0 + nw), min(OUT_H, y0 + nh)
    if dx1 <= dx0 or dy1 <= dy0:
        return frame_rgb
    sx0, sy0 = dx0 - x0, dy0 - y0
    roi = frame_rgb[dy0:dy1, dx0:dx1].astype(np.float32)
    ov = sp[sy0:sy0 + (dy1 - dy0), sx0:sx0 + (dx1 - dx0)]
    a = (ov[:, :, 3:4].astype(np.float32) / 255.0) * alpha
    frame_rgb[dy0:dy1, dx0:dx1] = np.clip(roi * (1.0 - a) + ov[:, :, :3].astype(np.float32) * a, 0, 255).astype(np.uint8)
    return frame_rgb


def decode_pcm(path: str, af: str | None = None) -> np.ndarray:
    cmd = [FFMPEG, "-hide_banner", "-loglevel", "error", "-i", path]
    if af:
        cmd += ["-af", af]
    cmd += ["-ac", "2", "-ar", str(SR), "-f", "s16le", "-"]
    raw = subprocess.check_output(cmd)
    return (np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0).reshape(-1, 2)


def trim_silence(pcm: np.ndarray, thresh: float = 0.008, pad_s: float = 0.025) -> np.ndarray:
    mono = np.max(np.abs(pcm), axis=1)
    idx = np.where(mono > thresh)[0]
    if len(idx) == 0:
        return pcm
    pad = int(pad_s * SR)
    return pcm[max(0, int(idx[0]) - pad):min(len(pcm), int(idx[-1]) + pad)]


def write_wav(path: str, pcm: np.ndarray) -> None:
    pcm16 = np.clip(pcm * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm16.tobytes())


def loop_to_length(src: np.ndarray, target_n: int, xf_s: float) -> np.ndarray:
    if len(src) >= target_n:
        return src[:target_n].copy()
    xf = min(int(xf_s * SR), len(src) // 4)
    out = np.zeros((target_n, 2), dtype=np.float32)
    pos = 0
    first = True
    t_xf = np.linspace(0.0, math.pi * 0.5, xf, dtype=np.float32)[:, None] if xf > 0 else None
    while pos < target_n:
        if first:
            ln = min(len(src), target_n)
            out[:ln] = src[:ln]
            pos = ln
            first = False
        else:
            if xf > 0 and pos >= xf:
                ov_start = pos - xf
                ov_end = min(pos, target_n)
                ov_len = ov_end - ov_start
                out[ov_start:ov_end] = out[ov_start:ov_end] * np.cos(t_xf[:ov_len]) + src[:ov_len] * np.sin(t_xf[:ov_len])
                rem_src = src[ov_len:]
            else:
                rem_src = src
            rem_dst = target_n - pos
            if rem_dst > 0 and len(rem_src) > 0:
                ln = min(rem_dst, len(rem_src))
                out[pos:pos + ln] = rem_src[:ln]
                pos += ln
            else:
                break
    return out


def synth_airy_whoosh(dur: float = 0.36, seed: int = 1, rising: bool = False) -> np.ndarray:
    rng = np.random.default_rng(seed)
    n = int(dur * SR)
    noise = rng.standard_normal(n).astype(np.float32)
    spec = np.fft.rfft(noise)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    center = 1650.0 if rising else 1250.0
    band = np.exp(-(((freqs - center) / 850.0) ** 2)) * np.clip(freqs / 420.0, 0.0, 1.0)
    filtered = np.fft.irfft(spec * band, n=n).astype(np.float32)
    filtered /= float(np.max(np.abs(filtered)) + 1e-6)
    t = np.linspace(0.0, 1.0, n, dtype=np.float32)
    env = np.maximum(np.sin(t * math.pi), 0.0) ** (1.6 if not rising else 1.35)
    pan = np.linspace(0.32, 0.68, n, dtype=np.float32) if rising else np.linspace(0.68, 0.32, n, dtype=np.float32)
    return np.stack([filtered * env * np.sqrt(1.0 - pan) * 0.22, filtered * env * np.sqrt(pan) * 0.22], axis=1)


def compute_sidechain_duck(vo_pcm: np.ndarray, floor: float = 0.28) -> np.ndarray:
    block = int(0.020 * SR)
    n_blocks = int(math.ceil(len(vo_pcm) / block))
    mono = np.mean(np.abs(vo_pcm), axis=1)
    env_b = np.zeros(n_blocks, dtype=np.float32)
    for b in range(n_blocks):
        seg = mono[b * block:(b + 1) * block]
        rms = float(np.sqrt(np.mean(seg ** 2))) if len(seg) else 0.0
        env_b[b] = min(1.0, max(0.0, (rms - 0.012) / 0.065))
    att = 1.0 - math.exp(-0.020 / 0.050)
    rel = 1.0 - math.exp(-0.020 / 0.300)
    smooth_b = np.zeros(n_blocks, dtype=np.float32)
    cur = 0.0
    for b in range(n_blocks):
        tgt = env_b[b]
        cur += (tgt - cur) * (att if tgt > cur else rel)
        smooth_b[b] = cur
    xs_b = np.arange(n_blocks, dtype=np.float32) * block + block * 0.5
    xs_s = np.arange(len(vo_pcm), dtype=np.float32)
    act = np.interp(xs_s, xs_b, smooth_b).astype(np.float32)
    return 1.0 - (1.0 - floor) * act


def mix_at(buf: np.ndarray, clip: np.ndarray, start_s: float, gain: float = 1.0) -> None:
    i0 = int(round(start_s * SR))
    if i0 >= len(buf) or i0 + len(clip) <= 0:
        return
    c0, b0 = max(0, -i0), max(0, i0)
    ln = min(len(buf) - b0, len(clip) - c0)
    if ln > 0:
        buf[b0:b0 + ln] += clip[c0:c0 + ln] * gain


def make_fade_env(n: int, fi_s: float, fo_s: float) -> np.ndarray:
    env = np.ones(n, dtype=np.float32)
    fi = min(n, int(fi_s * SR))
    fo = min(n, int(fo_s * SR))
    if fi > 0:
        env[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32) ** 0.75
    if fo > 0:
        env[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32) ** 1.15
    return env[:, None]


def measure_vol(path: str):
    r = subprocess.run(
        [FFMPEG, "-hide_banner", "-i", path, "-af", "volumedetect", "-f", "null", "NUL"],
        capture_output=True, text=True, encoding="utf-8", errors="replace"
    )
    mean_db = max_db = None
    for line in r.stderr.splitlines():
        if "mean_volume:" in line:
            m = re.search(r"mean_volume:\s*([-\d.]+)\s*dB", line)
            if m:
                mean_db = float(m.group(1))
        if "max_volume:" in line:
            m = re.search(r"max_volume:\s*([-\d.]+)\s*dB", line)
            if m:
                max_db = float(m.group(1))
    return mean_db, max_db


async def synth_market_audio(market: str, cfg: dict, bgm_carved: np.ndarray, tmp_dir: str) -> str:
    print(f"[{market}] Synthesizing 8 cues via {cfg['voice']} (rate={cfg['rate']}) ...", flush=True)
    raw_vo = np.zeros((TOTAL_N, 2), dtype=np.float32)
    for cid, start_s, max_win, text in cfg["cues"]:
        mp3 = os.path.join(tmp_dir, f"{market}_{cid}.mp3")
        last_err = None
        for attempt in range(5):
            try:
                comm = edge_tts.Communicate(text, cfg["voice"], rate=cfg["rate"])
                await comm.save(mp3)
                if os.path.exists(mp3) and os.path.getsize(mp3) > 1000:
                    last_err = None
                    break
            except Exception as e:
                last_err = e
                await asyncio.sleep(1.5 * (attempt + 1))
        if last_err is not None:
            raise last_err
        await asyncio.sleep(0.30)

        pcm = trim_silence(decode_pcm(mp3))
        dur = len(pcm) / float(SR)
        tempo = 1.0
        if dur > max_win:
            tempo = min(1.25, dur / max_win)
            pcm = trim_silence(decode_pcm(mp3, af=f"atempo={tempo:.4f}"))
            dur = len(pcm) / float(SR)
            if dur > max_win + 0.05:
                pcm = pcm[:int(max_win * SR)].copy()
                dur = len(pcm) / float(SR)
        pcm = pcm * make_fade_env(len(pcm), 0.010, 0.025)
        mix_at(raw_vo, pcm, start_s, gain=1.0)
        print(f"  {cid:10s}  {start_s:5.2f}s -> {start_s+dur:5.2f}s  ({dur:4.2f}s / {max_win:4.2f}s) x{tempo:.2f}", flush=True)

    raw_wav = os.path.join(tmp_dir, f"{market}_raw_vo.wav")
    write_wav(raw_wav, raw_vo)
    vo_af = (
        "highpass=f=85,"
        "equalizer=f=3000:t=q:w=1.2:g=2.2,"
        "acompressor=threshold=-18dB:ratio=2.4:attack=10:release=120:makeup=2,"
        "alimiter=limit=0.92"
    )
    vo_pol = decode_pcm(raw_wav, af=vo_af)
    if len(vo_pol) < TOTAL_N:
        vo_pol = np.pad(vo_pol, ((0, TOTAL_N - len(vo_pol)), (0, 0)))
    else:
        vo_pol = vo_pol[:TOTAL_N]

    mono_vo = np.mean(np.abs(vo_pol), axis=1)
    active = mono_vo[mono_vo > 0.015]
    if len(active) > 100:
        vo_rms = float(np.sqrt(np.mean(active ** 2)))
        vo_pol *= min(2.4, 0.19 / vo_rms)

    duck = compute_sidechain_duck(vo_pol, floor=0.28)
    master = bgm_carved * duck[:, None] * 0.78 + vo_pol * 1.05
    for idx, (ts, rising, g_mul) in enumerate(TRANSITION_TIMES):
        wh = synth_airy_whoosh(0.36 if not rising else 0.42, seed=200 + idx, rising=rising)
        mix_at(master, wh, ts, gain=0.35 * g_mul)

    master *= make_fade_env(TOTAL_N, 0.15, 0.85)
    pk = float(np.max(np.abs(master)) + 1e-6)
    if pk > 0.90:
        master *= 0.90 / pk

    master_wav = os.path.join(tmp_dir, f"{market}_master.wav")
    write_wav(master_wav, master)
    return master_wav


def render_market_video(market: str, cfg: dict, master_wav: str, watermark_tile: np.ndarray, out_mp4: str) -> None:
    print(f"[{market}] Rendering 810 frames -> {out_mp4} ...", flush=True)
    t0 = time.time()
    text_sprites = [
        make_cjk_text_sprite(cfg["font"], cfg["headlines"][i], b[4], base_font_1x=b[5], line_gap_1x=b[6], tilt_deg=3.0)
        for i, b in enumerate(RIBBON_BEATS)
    ]

    dec_cmd = [
        FFMPEG, "-hide_banner", "-loglevel", "error",
        "-i", US_SRC, "-vf", f"fps={FPS}",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
    ]
    enc_cmd = [
        FFMPEG, "-y", "-hide_banner", "-loglevel", "warning",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{OUT_W}x{OUT_H}", "-r", str(FPS), "-i", "-",
        "-i", master_wav,
        "-map", "0:v:0", "-map", "1:a:0",
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-profile:v", "high", "-level", "4.2",
        "-crf", "18", "-preset", "medium", "-movflags", "+faststart",
        "-af", "loudnorm=I=-14:TP=-1.5:LRA=9",
        "-c:a", "aac", "-b:a", "192k", "-ar", str(SR), "-ac", "2", "-shortest",
        out_mp4,
    ]

    dec = subprocess.Popen(dec_cmd, stdout=subprocess.PIPE)
    enc = subprocess.Popen(enc_cmd, stdin=subprocess.PIPE)
    assert dec.stdout is not None and enc.stdin is not None
    frame_bytes = OUT_W * OUT_H * 3

    for fi in range(TOTAL_FRAMES):
        raw = dec.stdout.read(frame_bytes)
        if len(raw) < frame_bytes:
            break
        frame = np.frombuffer(raw, dtype=np.uint8).reshape((OUT_H, OUT_W, 3)).copy()
        t = fi / float(FPS)

        c_top, c_bot = get_ribbon_colors(t)
        frame = repaint_ribbon_body(frame, c_top, c_bot, watermark_tile, t)

        for idx, (bs, be, *_, is_cta) in enumerate(RIBBON_BEATS):
            if bs - 0.02 <= t <= be:
                lt = t - bs
                rem = be - t
                if lt < 0.32:
                    p = clamp01(lt / 0.32)
                    sc = lerp(0.72, 1.00, ease_out_back(p))
                    dy = int(round((1.0 - ease_out_cubic(p)) * 28))
                    al = ease_out_cubic(clamp01(lt / 0.16))
                elif not is_cta and rem < 0.18:
                    p = clamp01(rem / 0.18)
                    sc = lerp(0.86, 1.00, ease_out_cubic(p))
                    dy = int(round((1.0 - p) * -12))
                    al = p
                else:
                    sc = 1.0 + 0.042 * math.sin((lt - 0.32) * 4.8) if is_cta else 1.0
                    dy = 0
                    al = 1.0
                frame = composite_sprite_scaled(frame, text_sprites[idx], OUT_W // 2, 1756 + dy, sc, al)
                break

        enc.stdin.write(frame.tobytes())

    dec.stdout.close()
    enc.stdin.close()
    dec.wait()
    ret = enc.wait()
    if ret != 0:
        raise RuntimeError(f"FFmpeg encode failed for {market}: code {ret}")
    mean_db, max_db = measure_vol(out_mp4)
    print(f"[{market}] DONE {os.path.getsize(out_mp4)/(1024*1024):.2f} MB in {time.time()-t0:.1f}s | mean={mean_db} dB max={max_db} dB", flush=True)


def make_qa_sheet(video_path: str, out_jpg: str) -> None:
    times = [1.5, 4.4, 6.4, 8.4, 11.5, 16.0, 20.5, 25.0]
    tw, th = 270, 480
    cols, rows = 4, 2
    sheet = Image.new("RGB", (cols * tw, rows * th), (12, 16, 20))
    draw = ImageDraw.Draw(sheet)
    tag_font = ImageFont.truetype(r"C:\Windows\Fonts\segoeuib.ttf", 20)
    for idx, ts in enumerate(times):
        raw = subprocess.check_output([
            FFMPEG, "-hide_banner", "-loglevel", "error",
            "-ss", f"{ts:.2f}", "-i", video_path, "-frames:v", "1",
            "-vf", f"scale={tw}:{th}", "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
        ])
        im = Image.frombytes("RGB", (tw, th), raw)
        gx, gy = (idx % cols) * tw, (idx // cols) * th
        sheet.paste(im, (gx, gy))
        draw.rectangle([gx + 6, gy + 6, gx + 104, gy + 34], fill=(0, 0, 0))
        draw.text((gx + 12, gy + 8), f"t={ts:.1f}s", font=tag_font, fill=(255, 225, 120))
    sheet.save(out_jpg, quality=90)
    print(f"[qa] Saved {out_jpg} ({os.path.getsize(out_jpg):,} bytes)", flush=True)


async def main() -> None:
    os.makedirs(QA_DIR, exist_ok=True)
    for p in (US_SRC, BGM_PATH):
        if not os.path.exists(p):
            raise FileNotFoundError(p)

    # Ensure US copy in outputs/Voiced/US/
    us_copy_dir = os.path.join(OUT_VOICED_ROOT, "US")
    os.makedirs(us_copy_dir, exist_ok=True)
    us_copy = os.path.join(us_copy_dir, "US04_Tier1_4Worlds_Female.mp4")
    if not os.path.exists(us_copy):
        shutil.copy2(US_SRC, us_copy)
        print(f"[copy] {us_copy} ({os.path.getsize(us_copy):,} bytes)", flush=True)

    bgm_raw = decode_pcm(BGM_PATH, af="equalizer=f=2400:t=q:w=1.1:g=-2.8")
    bgm_carved = loop_to_length(bgm_raw, TOTAL_N, 0.80)
    b_rms = float(np.sqrt(np.mean(bgm_carved ** 2)) + 1e-6)
    bgm_carved *= min(3.5, 0.15 / b_rms)

    watermark_tile = build_watermark_tile()

    with tempfile.TemporaryDirectory(prefix="koiflow_tier1_loc_") as tmp_dir:
        for market, cfg in MARKETS.items():
            if not os.path.exists(cfg["font"]):
                raise FileNotFoundError(f"Missing font: {cfg['font']}")
            master_wav = await synth_market_audio(market, cfg, bgm_carved, tmp_dir)
            out_primary = os.path.join(CREATIVE_DIR, f"KoiFlow_Tier1_VO_Female_{market}.mp4")
            render_market_video(market, cfg, master_wav, watermark_tile, out_primary)

            out_copy_dir = os.path.join(OUT_VOICED_ROOT, market)
            os.makedirs(out_copy_dir, exist_ok=True)
            out_copy = os.path.join(out_copy_dir, f"{market}04_Tier1_4Worlds_Female.mp4")
            shutil.copy2(out_primary, out_copy)
            print(f"[copy] {out_copy} ({os.path.getsize(out_copy):,} bytes)", flush=True)

            qa_jpg = os.path.join(QA_DIR, f"qa_tier1_{market}.jpg")
            make_qa_sheet(out_primary, qa_jpg)

    print("ALL_TIER1_LOCALIZED_DONE", flush=True)


if __name__ == "__main__":
    asyncio.run(main())
