import math
import os
import subprocess
import tempfile
import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont
from audio_utils import build_clean_audio_filters, measure_audio_db

ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt"
INPUT_VIDEO = r"c:\Users\Admin\Videos\EP01_DontFillPond_MascotDragon_V2\EP01_DontFillPond_MascotDragon_V2.mp4"
OUTPUT_VIDEO = os.path.join(ROOT, "outputs", "EP01_DontFillPond_MascotDragon_V2.mp4")

ASSETS_DIR = os.path.join(ROOT, "assets", "figma_v2")
FONT_PATH = os.path.join(ROOT, "assets", "fonts", "TitanOne-Regular.ttf")

OV_W, OV_H = 840, 560  # Placed at (0, 1232) on native 840x1792 canvas
OV_Y = 1232
OV_FPS = 30
SKY_SHIFT_PX = 55   # Shift gameplay UP 55px so LEVEL 41, FEVER OVERDRIVE! COMBO x59 & all 4 lanes stay unobstructed
HUD_H = 142         # Pin top HUD (0..142px) cleanly with 10px bottom alpha feather

# Level 41 Winter World -> 13/13 FULL tension -> COMBO x59 clear -> 3-star Victory
SEGMENTS = [
    {"start": 1.20, "end": 21.20, "speed": 1.32},  # 15.15s -> icy pond opening + lock break + COMBO x3..x26
    {"start": 21.20, "end": 29.20, "speed": 1.22}, # 6.56s  -> COMBO x26..x32, pond filling fast
    {"start": 29.20, "end": 32.50, "speed": 0.92}, # 3.59s  -> dramatic tension: 11/13 -> 12/13 red -> 13/13 FULL
    {"start": 32.50, "end": 37.40, "speed": 1.00}, # 4.90s + 1.00s hold -> COMBO x42..x59 clean sweep -> VICTORY
]
HOLD_TAIL_SEC = 1.00
TENSION_START_SEC = 21.7
VICTORY_START_SEC = 25.4

HEADLINES = [
    {
        "start": 0.0, "end": 9.0,
        "line1": "DON'T FILL", "color1": (255, 255, 255, 255),
        "line2": "THE POND!", "color2": (255, 224, 96, 255),
    },
    {
        "start": 9.0, "end": 21.7,
        "line1": "COMBO x30+", "color1": (255, 255, 255, 255),
        "line2": "KEEP FLOWING!", "color2": (255, 224, 96, 255),
    },
    {
        "start": 21.7, "end": 25.4,
        "line1": "13/13 FULL!", "color1": (255, 230, 102, 255),
        "line2": "OH NO!!", "color2": (255, 255, 255, 255),
    },
    {
        "start": 25.4, "end": 32.0,
        "line1": "COMBO x59!", "color1": (255, 224, 92, 255),
        "line2": "CLEAN CLEAR!", "color2": (255, 255, 255, 255),
    },
]

# Natural 2-eye blink schedule across the ~31.2s video
BLINK_TIMES = [2.4, 5.1, 7.8, 10.6, 13.5, 16.4, 19.2, 26.8, 29.3]


def lerp(a, b, t):
    return a + (b - a) * max(0.0, min(1.0, t))


def ease_out_back(t):
    t = max(0.0, min(1.0, t))
    c1 = 1.70158
    c3 = c1 + 1.0
    return 1.0 + c3 * ((t - 1.0) ** 3) + c1 * ((t - 1.0) ** 2)


def pick_blink_state(t):
    """Return 'open', 'half', or 'closed' for natural 5-stage 2-eye blink."""
    for bt in BLINK_TIMES:
        dt = t - bt
        if 0.0 <= dt < 0.20:
            if dt < 0.04 or dt >= 0.16:
                return "half"
            return "closed"
    return "open"


def make_hud_mask_png(out_path):
    """Static 840x152 grayscale alpha mask (255 top -> 0 bottom feather over last 10px)."""
    mask = Image.new("L", (840, HUD_H), 255)
    md = ImageDraw.Draw(mask)
    fade_start = HUD_H - 10
    for y in range(fade_start, HUD_H):
        val = int(255 * (HUD_H - 1 - y) / 9.0)
        md.line([(0, y), (839, y)], fill=max(0, min(255, val)))
    mask.save(out_path, "PNG")


def make_tilted_candy_banner(doodle_img, c_top, c_bot):
    """SS03 tilted (+3.5 deg CCW) candy banner leaving 100% of 4 lanes visible."""
    banner = Image.new("RGBA", (OV_W, OV_H), (0, 0, 0, 0))
    y_left = 362.0
    y_right = y_left - float(OV_W) * math.tan(math.radians(3.5))  # ~310.6

    grad = Image.new("RGBA", (OV_W, OV_H), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(grad)
    for y in range(int(y_right), OV_H):
        f = (y - y_right) / max(1.0, (OV_H - y_right))
        r = int(lerp(c_top[0], c_bot[0], f))
        g = int(lerp(c_top[1], c_bot[1], f))
        b = int(lerp(c_top[2], c_bot[2], f))
        gdraw.line([(0, y), (OV_W, y)], fill=(r, g, b, 255))

    doodle_scaled = doodle_img.resize((560, 256), Image.Resampling.LANCZOS)
    doodle_layer = Image.new("RGBA", (OV_W + 160, OV_H), (0, 0, 0, 0))
    for dx in (0, 560):
        for dy in (260, 430):
            doodle_layer.alpha_composite(doodle_scaled, (dx, dy))
    doodle_rot = doodle_layer.rotate(3.5, resample=Image.Resampling.BICUBIC, center=(420, 440))
    r_ch, g_ch, b_ch, a_ch = doodle_rot.split()
    a_ch = a_ch.point(lambda p: int(p * 0.24))
    doodle_soft = Image.merge("RGBA", (r_ch, g_ch, b_ch, a_ch))
    grad.alpha_composite(doodle_soft.crop((0, 0, OV_W, OV_H)), (0, 0))

    mask = Image.new("L", (OV_W, OV_H), 0)
    mdraw = ImageDraw.Draw(mask)
    mdraw.polygon([(0, y_left), (OV_W, y_right), (OV_W, OV_H), (0, OV_H)], fill=255)
    banner.paste(grad, (0, 0), mask)

    bdraw = ImageDraw.Draw(banner)
    bdraw.line([(0, y_left + 8), (OV_W, y_right + 8)], fill=(8, 28, 78, 150), width=20)
    bdraw.line([(0, y_left), (OV_W, y_right)], fill=(255, 255, 255, 255), width=16)
    return banner


def draw_3d_titan_text(draw, xy, text, font, fill_color, outline_color=(8, 28, 78, 255), extrude_color=(4, 16, 48, 255)):
    x, y = xy
    for step in range(1, 8):
        draw.text((x + step, y + step), text, font=font, fill=extrude_color, stroke_width=6, stroke_fill=extrude_color)
    draw.text((x, y), text, font=font, fill=fill_color, stroke_width=6, stroke_fill=outline_color)


def make_headline_card(spec):
    cw, ch = 520, 184
    card = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    draw = ImageDraw.Draw(card)

    def fit_font(txt, start_sz):
        sz = start_sz
        while sz > 22:
            f = ImageFont.truetype(FONT_PATH, sz)
            bb = draw.textbbox((0, 0), txt, font=f, stroke_width=6)
            if (bb[2] - bb[0]) <= 460:
                return f, bb
            sz -= 4
        f = ImageFont.truetype(FONT_PATH, sz)
        return f, draw.textbbox((0, 0), txt, font=f, stroke_width=6)

    f1, b1 = fit_font(spec["line1"], 50)
    f2, b2 = fit_font(spec["line2"], 46)
    w1, h1 = b1[2] - b1[0], b1[3] - b1[1]
    w2, h2 = b2[2] - b2[0], b2[3] - b2[1]

    y1 = 14 - b1[1]
    y2 = y1 + h1 + 6 - (b2[1] - b1[1]) * 0.15
    x1 = (cw - w1) // 2 - b1[0]
    x2 = (cw - w2) // 2 - b2[0]

    draw_3d_titan_text(draw, (x1, y1), spec["line1"], f1, spec["color1"])
    draw_3d_titan_text(draw, (x2, y2), spec["line2"], f2, spec["color2"])

    return card.rotate(3.5, resample=Image.Resampling.BICUBIC, expand=True)


def prepare_mascot_sprite(img_path, target_w=270, target_h=340, pad=36):
    raw = Image.open(img_path).convert("RGBA")
    scale = min(target_w / raw.width, target_h / raw.height)
    nw, nh = int(raw.width * scale), int(raw.height * scale)
    scaled = raw.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (target_w + pad * 2, target_h + pad * 2), (0, 0, 0, 0))
    canvas.paste(scaled, (pad + (target_w - nw) // 2, pad + (target_h - nh) // 2))
    return canvas


def warp_mascot_swim(base_rgba, phase, amp_px):
    """Smooth tail-wag & body wave via Pillow MESH (head & orb steady, lower tail swishes)."""
    w, h = base_rgba.size
    cols, rows = 4, 6
    meshes = []
    row_dx, row_dy = [], []
    for r in range(rows + 1):
        frac = r / rows
        flex = max(0.0, (frac - 0.42) / 0.58) ** 1.45
        dx = math.sin(phase - frac * 2.1) * amp_px * flex
        dy = math.cos(phase * 2.0 - frac * 1.5) * (amp_px * 0.22) * flex
        row_dx.append(dx)
        row_dy.append(dy)

    for r in range(rows):
        y0 = int(r * h / rows)
        y1 = int((r + 1) * h / rows)
        for c in range(cols):
            x0 = int(c * w / cols)
            x1 = int((c + 1) * w / cols)
            bbox = (x0, y0, x1, y1)
            quad = (
                x0 - row_dx[r],     y0 - row_dy[r],
                x0 - row_dx[r + 1], y1 - row_dy[r + 1],
                x1 - row_dx[r + 1], y1 - row_dy[r + 1],
                x1 - row_dx[r],     y0 - row_dy[r],
            )
            meshes.append((bbox, quad))

    return base_rgba.transform((w, h), Image.Transform.MESH, meshes, resample=Image.Resampling.BICUBIC)


def main():
    os.makedirs(os.path.dirname(OUTPUT_VIDEO), exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()

    dragon_sprites = {
        "open":   prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_dragon_cutout.png")),
        "half":   prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_dragon_blink_half.png")),
        "closed": prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_dragon_blink_closed.png")),
    }
    panic_sprite = prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_dragon_panic_cutout.png"), target_w=284, target_h=356, pad=36)

    doodle_img = Image.open(os.path.join(ASSETS_DIR, "doodle_pattern_3x.png")).convert("RGBA")
    star_raw = Image.open(os.path.join(ASSETS_DIR, "sparkle_star.png")).convert("RGBA")
    star_base = star_raw.resize((30, 30), Image.Resampling.LANCZOS)

    banner_blue = make_tilted_candy_banner(doodle_img, (10, 195, 255), (0, 96, 232))
    banner_tension = make_tilted_candy_banner(doodle_img, (245, 92, 42), (185, 28, 72))
    banner_victory = make_tilted_candy_banner(doodle_img, (0, 214, 245), (38, 92, 235))
    headline_cards = [make_headline_card(h) for h in HEADLINES]

    total_dur = sum((s["end"] - s["start"]) / s["speed"] for s in SEGMENTS) + HOLD_TAIL_SEC
    n_ov_frames = int(math.ceil((total_dur + 0.3) * OV_FPS))
    print(f"Estimated total duration: {total_dur:.2f}s | Generating {n_ov_frames} overlay frames @{OV_FPS}fps...")

    with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as mf:
        hud_mask_path = mf.name
    make_hud_mask_png(hud_mask_path)

    with tempfile.NamedTemporaryFile(mode="w", suffix=".log", delete=False, encoding="utf-8") as logf:
        log_path = logf.name

    filters = []
    v_labels, a_labels = [], []
    for i, seg in enumerate(SEGMENTS):
        st, en, sp = seg["start"], seg["end"], seg["speed"]
        hold_str = f",tpad=stop_mode=clone:stop_duration={HOLD_TAIL_SEC:.2f}" if i == len(SEGMENTS) - 1 else ""
        apad_str = f",apad=pad_dur={HOLD_TAIL_SEC:.2f}" if i == len(SEGMENTS) - 1 else ""
        filters.append(f"[0:v]trim=start={st:.2f}:end={en:.2f},setpts=(PTS-STARTPTS)/{sp:.4f},fps=60{hold_str}[vs{i}]")
        filters.append(f"[0:a]atrim=start={st:.2f}:end={en:.2f},asetpts=PTS-STARTPTS,atempo={sp:.4f}{apad_str}[as{i}]")
        v_labels.append(f"[vs{i}]")
        a_labels.append(f"[as{i}]")

    n_seg = len(SEGMENTS)
    concat_in = "".join(f"{v_labels[i]}{a_labels[i]}" for i in range(n_seg))
    filters.append(f"{concat_in}concat=n={n_seg}:v=1:a=1[vcat][acat]")

    # Native 840x1792: shift gameplay UP 55px + pin top HUD (0..142px) so all 4 lanes & combo text stay unobstructed
    filters.append("[vcat]eq=contrast=1.03:saturation=1.08:brightness=0.01,unsharp=3:3:0.30[vpolish]")
    filters.append("[vpolish]split=2[vtop_src][vmain_src]")
    filters.append(f"[vmain_src]crop=840:{1792 - SKY_SHIFT_PX}:0:{SKY_SHIFT_PX},pad=840:1792:0:0:color=0x0060E8[vmain]")
    filters.append(f"[vtop_src]crop=840:{HUD_H}:0:0,format=rgba[vhud_rgb]")
    filters.append("[2:v]format=gray,fps=60[hmask]")
    filters.append("[vhud_rgb][hmask]alphamerge[vhud]")
    filters.append("[vmain][vhud]overlay=0:0:shortest=1[vbase]")

    filters.append("[1:v]fps=60[vov]")
    filters.append(f"[vbase][vov]overlay=0:{OV_Y}:shortest=1,format=yuv420p[vout]")

    _, raw_max_db = measure_audio_db(ffmpeg, INPUT_VIDEO)
    clean_af = build_clean_audio_filters(raw_max_db, hold_sec=0.0, total_dur=total_dur)
    filters.append(f"[acat]{clean_af}[aout]")

    filter_complex = ";".join(filters)

    cmd = [
        ffmpeg, "-y",
        "-i", INPUT_VIDEO,
        "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{OV_W}x{OV_H}", "-r", str(OV_FPS), "-i", "pipe:0",
        "-loop", "1", "-i", hud_mask_path,
        "-filter_complex", filter_complex,
        "-map", "[vout]",
        "-map", "[aout]",
        "-c:v", "libx264", "-preset", "fast", "-crf", "18",
        "-pix_fmt", "yuv420p", "-r", "60",
        "-c:a", "aac", "-b:a", "192k", "-ar", "48000",
        "-movflags", "+faststart",
        OUTPUT_VIDEO,
    ]

    log_file = open(log_path, "w", encoding="utf-8")
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=log_file)

    sparkles = [
        (24, 210, 0.80, 0.0),
        (245, 228, 0.72, 1.4),
        (248, 365, 0.78, 2.7),
        (26, 378, 0.68, 4.1),
        (788, 395, 0.76, 0.8),
        (308, 515, 0.72, 3.3),
    ]

    try:
        for f_idx in range(n_ov_frames):
            t = f_idx / OV_FPS
            if t < TENSION_START_SEC:
                frame = banner_blue.copy()
            elif t < VICTORY_START_SEC:
                ba = min(1.0, (t - TENSION_START_SEC) / 0.50)
                frame = banner_tension.copy() if ba >= 0.99 else Image.blend(banner_blue, banner_tension, ba)
            else:
                ba = min(1.0, (t - VICTORY_START_SEC) / 0.50)
                frame = banner_victory.copy() if ba >= 0.99 else Image.blend(banner_tension, banner_victory, ba)

            # Active Titan One 3D headline
            for h_idx, h_spec in enumerate(HEADLINES):
                if h_spec["start"] <= t < h_spec["end"]:
                    dt = t - h_spec["start"]
                    sc = ease_out_back(dt / 0.30) if dt < 0.30 else 1.0
                    hc = headline_cards[h_idx]
                    if abs(sc - 1.0) > 0.005:
                        hc = hc.resize((max(4, int(hc.width * sc)), max(4, int(hc.height * sc))), Image.Resampling.BILINEAR)
                    hx = 556 - hc.width // 2
                    hy = 462 - hc.height // 2
                    frame.alpha_composite(hc, (hx, hy))
                    break

            # Entrance spring
            if t < 0.70:
                enter = ease_out_back(t / 0.70)
                y_enter_off = int((1.0 - enter) * 190)
                x_enter_off = int((1.0 - enter) * -80)
            else:
                y_enter_off, x_enter_off = 0, 0

            # MascotDragon blink, 12/12 panic shiver & victory jump motion
            b_state = pick_blink_state(t)
            if t >= VICTORY_START_SEC:
                base_sprite = dragon_sprites[b_state]
                dt_v = t - VICTORY_START_SEC
                pop_sc = ease_out_back(dt_v / 0.28) if dt_v < 0.28 else 1.0
                wag_freq = 2.0
                amp_px = 18.0
                bob_y = abs(math.sin(dt_v * math.pi * 1.8)) * -18.0
                tilt_deg = math.sin(dt_v * 2.0 * math.pi * 1.2) * 5.5
                jitter_x = 0.0
                breath = (1.0 + 0.036 * math.sin(t * 2.0 * math.pi * 1.7)) * pop_sc
                sparkle_boost = 1.28
            elif t >= TENSION_START_SEC:
                base_sprite = panic_sprite
                dt_p = t - TENSION_START_SEC
                pop_sc = ease_out_back(dt_p / 0.25) if dt_p < 0.25 else 1.0
                wag_freq = 2.8
                amp_px = 22.0
                bob_y = math.sin(t * 2.0 * math.pi * 2.6) * 11.0
                tilt_deg = math.sin(t * 2.0 * math.pi * 2.1) * 7.0
                jitter_x = math.sin(t * 48.0) * 4.5
                breath = (1.0 + 0.042 * math.sin(t * 2.0 * math.pi * 2.4)) * pop_sc
                sparkle_boost = 1.10
            else:
                base_sprite = dragon_sprites[b_state]
                wag_freq = 1.30
                amp_px = 14.0
                bob_y = math.sin(t * 2.0 * math.pi * 1.05) * 9.5
                tilt_deg = math.sin(t * 2.0 * math.pi * 0.85) * 4.0
                jitter_x = 0.0
                breath = 1.0 + 0.026 * math.sin(t * 2.0 * math.pi * 1.1)
                sparkle_boost = 1.0

            phase = t * 2.0 * math.pi * wag_freq
            warped = warp_mascot_swim(base_sprite, phase, amp_px)

            sw = max(10, int(warped.width * breath))
            sh = max(10, int(warped.height * (2.0 - min(1.15, breath))))
            warped = warped.resize((sw, sh), Image.Resampling.BILINEAR)
            rotated = warped.rotate(tilt_deg, resample=Image.Resampling.BICUBIC, expand=True)

            mx = int(-22 + x_enter_off + jitter_x + (base_sprite.width - rotated.width) / 2)
            my = int(168 + y_enter_off + bob_y + (base_sprite.height - rotated.height) / 2)

            dst_x, dst_y = max(0, mx), max(0, my)
            src_x, src_y = max(0, -mx), max(0, -my)
            if dst_x < OV_W and dst_y < OV_H and src_x < rotated.width and src_y < rotated.height:
                cw = min(rotated.width - src_x, OV_W - dst_x)
                ch = min(rotated.height - src_y, OV_H - dst_y)
                if cw > 0 and ch > 0:
                    frame.alpha_composite(rotated.crop((src_x, src_y, src_x + cw, src_y + ch)), (dst_x, dst_y))

            for sx, sy, s_base, s_ph in sparkles:
                pulse = 0.55 + 0.45 * math.sin(t * 4.6 + s_ph)
                if pulse < 0.25:
                    continue
                sz = max(7, int(30 * s_base * pulse * sparkle_boost))
                st_img = star_base.resize((sz, sz), Image.Resampling.BILINEAR).rotate(t * 45.0 + s_ph * 25.0, resample=Image.Resampling.BILINEAR)
                px = int(sx - st_img.width // 2)
                py = int(sy - st_img.height // 2 + bob_y * 0.4)
                if 0 <= px < OV_W - st_img.width and 0 <= py < OV_H - st_img.height:
                    frame.alpha_composite(st_img, (px, py))

            try:
                proc.stdin.write(frame.tobytes())
            except (BrokenPipeError, OSError):
                break

        try:
            proc.stdin.close()
        except BrokenPipeError:
            pass
        ret = proc.wait()
        log_file.close()

        if ret != 0:
            with open(log_path, "r", encoding="utf-8", errors="replace") as lf:
                print(lf.read())
            raise RuntimeError(f"FFmpeg failed with code {ret}")
    finally:
        for p in (hud_mask_path, log_path):
            if os.path.exists(p):
                try:
                    os.remove(p)
                except OSError:
                    pass

    chk = subprocess.run([ffmpeg, "-hide_banner", "-i", OUTPUT_VIDEO], capture_output=True, text=True, encoding="utf-8", errors="replace")
    for line in chk.stderr.splitlines():
        if any(k in line for k in ("Duration:", "Stream #")):
            print("OUT:", line.strip())
    print("SIZE_MB:", round(os.path.getsize(OUTPUT_VIDEO) / (1024 * 1024), 2))


if __name__ == "__main__":
    main()
