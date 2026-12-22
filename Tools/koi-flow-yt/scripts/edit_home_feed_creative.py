import math
import os
import random
import shutil
import struct
import subprocess
import tempfile
import wave
import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from audio_utils import build_clean_audio_filters, measure_audio_db

ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt"
CLIP1 = r"c:\Users\Admin\Videos\Creative_HomeFeed_MascotCyanKoi\2026-12-21 15-25-15.mp4"
CLIP2 = r"c:\Users\Admin\Videos\Creative_HomeFeed_MascotCyanKoi\2026-12-21 15-26-20.mp4"
OUTPUT_VIDEO = os.path.join(ROOT, "outputs", "Creative_HomeFeed_MascotCyanKoi.mp4")

ASSETS_DIR = os.path.join(ROOT, "assets", "figma_v2")
FONT_PATH = os.path.join(ROOT, "assets", "fonts", "TitanOne-Regular.ttf")

OV_W, OV_H = 840, 560  # Placed at (0, 1232) on native 840x1792 canvas
OV_Y = 1232
OV_FPS = 30

# Seamless pacing across Clip 1 (Winter Home -> Feed) & Clip 2 (Collection -> UPGRADE -> LV.5 MAX)
SEG1 = {"start": 6.50, "end": 20.80, "speed": 1.12}   # dur1 = 12.77s (Winter Home -> Feed -> +24 EXP / EXP MAX)
SEG2 = {"start": 7.50, "end": 14.90, "speed": 1.02}   # dur2 = 7.25s + 1.00s hold (Collection -> UPGRADE -> LV.5 MAX)
HOLD_TAIL_SEC = 1.00
XFADE_DUR = 0.50
CLIMAX_START_SEC = 16.2

HEADLINES = [
    {
        "start": 0.0, "end": 3.8,
        "line1": "COZY KOI", "color1": (255, 255, 255, 255),
        "line2": "SANCTUARY!", "color2": (255, 230, 102, 255),
    },
    {
        "start": 3.8, "end": 12.25,
        "line1": "TAP TO FEED", "color1": (255, 255, 255, 255),
        "line2": "& GROW!", "color2": (255, 230, 102, 255),
    },
    {
        "start": 12.25, "end": 16.2,
        "line1": "UNLOCK &", "color1": (255, 230, 102, 255),
        "line2": "LEVEL UP!", "color2": (255, 255, 255, 255),
    },
    {
        "start": 16.2, "end": 21.2,
        "line1": "LV.5 MAX!", "color1": (255, 224, 92, 255),
        "line2": "+12% GEMS!", "color2": (255, 255, 255, 255),
    },
]

# Right-eye blink schedule across Happy & Climax phases (each blink 0.20s)
BLINK_TIMES = [2.0, 4.6, 7.3, 10.1, 13.2, 15.6, 17.0, 17.45, 19.1]


def lerp(a, b, t):
    return a + (b - a) * max(0.0, min(1.0, t))


def ease_out_back(t):
    t = max(0.0, min(1.0, t))
    c1 = 1.70158
    c3 = c1 + 1.0
    return 1.0 + c3 * ((t - 1.0) ** 3) + c1 * ((t - 1.0) ** 2)


def pick_blink_state(t):
    """Return 'open', 'half', or 'closed' for natural 5-stage right-eye blink."""
    for bt in BLINK_TIMES:
        dt = t - bt
        if 0.0 <= dt < 0.20:
            if dt < 0.04 or dt >= 0.16:
                return "half"
            return "closed"
    return "open"


def make_tilted_candy_banner(doodle_img, c_top, c_bot):
    """SS04 tilted (+3.5 deg CCW) candy banner leaving PLAY, FEED BAG, UPGRADE & LV.5 MAX visible."""
    banner = Image.new("RGBA", (OV_W, OV_H), (0, 0, 0, 0))
    # Global y_left = 1232 + 382 = 1614, y_right = 1232 + 330.6 = 1562.6 (covers bottom nav bar cleanly!)
    y_left = 382.0
    y_right = y_left - float(OV_W) * math.tan(math.radians(3.5))  # ~330.6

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
        for dy in (280, 445):
            doodle_layer.alpha_composite(doodle_scaled, (dx, dy))
    doodle_rot = doodle_layer.rotate(3.5, resample=Image.Resampling.BICUBIC, center=(420, 450))
    r_ch, g_ch, b_ch, a_ch = doodle_rot.split()
    a_ch = a_ch.point(lambda p: int(p * 0.24))
    doodle_soft = Image.merge("RGBA", (r_ch, g_ch, b_ch, a_ch))
    grad.alpha_composite(doodle_soft.crop((0, 0, OV_W, OV_H)), (0, 0))

    mask = Image.new("L", (OV_W, OV_H), 0)
    mdraw = ImageDraw.Draw(mask)
    mdraw.polygon([(0, y_left), (OV_W, y_right), (OV_W, OV_H), (0, OV_H)], fill=255)
    banner.paste(grad, (0, 0), mask)

    bdraw = ImageDraw.Draw(banner)
    bdraw.line([(0, y_left + 8), (OV_W, y_right + 8)], fill=(8, 48, 24, 145), width=20)
    bdraw.line([(0, y_left), (OV_W, y_right)], fill=(255, 255, 255, 255), width=16)
    return banner


def draw_3d_titan_text(draw, xy, text, font, fill_color, outline_color=(10, 44, 24, 255), extrude_color=(6, 26, 14, 255)):
    x, y = xy
    for step in range(1, 8):
        draw.text((x + step, y + step), text, font=font, fill=extrude_color, stroke_width=6, stroke_fill=extrude_color)
    draw.text((x, y), text, font=font, fill=fill_color, stroke_width=6, stroke_fill=outline_color)


def make_headline_card(spec):
    cw, ch = 520, 180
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


def prepare_mascot_sprite(img_path, target_w=274, target_h=344, pad=36):
    raw = Image.open(img_path).convert("RGBA")
    scale = min(target_w / raw.width, target_h / raw.height)
    nw, nh = int(raw.width * scale), int(raw.height * scale)
    scaled = raw.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (target_w + pad * 2, target_h + pad * 2), (0, 0, 0, 0))
    canvas.paste(scaled, (pad + (target_w - nw) // 2, pad + (target_h - nh) // 2))
    return canvas


def warp_mascot_swim(base_rgba, phase, amp_px):
    """Smooth tail-wag & body wave via Pillow MESH (crown/head steady, tail swishes)."""
    w, h = base_rgba.size
    cols, rows = 4, 6
    meshes = []
    row_dx, row_dy = [], []
    for r in range(rows + 1):
        frac = r / rows
        flex = max(0.0, (frac - 0.34) / 0.66) ** 1.45
        dx = math.sin(phase - frac * 2.2) * amp_px * flex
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


def make_transition_sweep_frames(out_dir, star_raw, n_frames=30):
    """Generate 840x1792 RGBA glowing cyan-white diagonal light-slash + sparkle burst across slideleft seam."""
    os.makedirs(out_dir, exist_ok=True)
    rng = random.Random(2026)
    particles = [
        (rng.uniform(12.0, 115.0), rng.uniform(140.0, 1560.0), rng.uniform(22.0, 46.0), rng.uniform(0.0, 6.28))
        for _ in range(14)
    ]
    w, h = 840, 1792
    for k in range(n_frames):
        p = k / max(1, n_frames - 1)
        x_seam = w * (1.0 - p)
        if p < 0.14:
            env = p / 0.14
        elif p > 0.84:
            env = max(0.0, (1.0 - p) / 0.16)
        else:
            env = 1.0

        # Subtle luminous outer cyan glow ribbon hugging the slideleft seam
        glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        gd = ImageDraw.Draw(glow)
        tilt = 48.0
        gd.polygon(
            [
                (x_seam + tilt - 85, 0),
                (x_seam + tilt + 85, 0),
                (x_seam - tilt + 85, h),
                (x_seam - tilt - 85, h),
            ],
            fill=(40, 235, 255, int(175 * env)),
        )
        glow = glow.filter(ImageFilter.GaussianBlur(22))

        # Crisp bright white core light-slash
        core = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        cd = ImageDraw.Draw(core)
        cd.polygon(
            [
                (x_seam + tilt - 22, 0),
                (x_seam + tilt + 22, 0),
                (x_seam - tilt + 22, h),
                (x_seam - tilt - 22, h),
            ],
            fill=(255, 255, 255, int(242 * env)),
        )
        core = core.filter(ImageFilter.GaussianBlur(4))
        glow.alpha_composite(core)

        # Twinkling sparkle burst along & trailing behind the slash
        for dx, y_pos, sz_base, ph in particles:
            y_frac = y_pos / h
            slash_x = x_seam + tilt * (1.0 - 2.0 * y_frac)
            px = int(slash_x + dx - sz_base * 0.5)
            py = int(y_pos - sz_base * 0.5)
            tw = (0.55 + 0.45 * math.sin(p * 10.0 + ph)) * env
            sz = max(8, int(sz_base * (0.7 + 0.5 * tw)))
            st = star_raw.resize((sz, sz), Image.Resampling.BILINEAR).rotate(p * 180.0 + ph * 40.0, resample=Image.Resampling.BILINEAR)
            r_c, g_c, b_c, a_c = st.split()
            a_c = a_c.point(lambda a: int(a * min(1.0, tw * 1.15)))
            st = Image.merge("RGBA", (r_c, g_c, b_c, a_c))
            if 0 <= px < w - st.width and 0 <= py < h - st.height:
                glow.alpha_composite(st, (px, py))

        glow.save(os.path.join(out_dir, f"trans_{k:02d}.png"), "PNG")


def make_whoosh_wav(out_path, dur=0.55, sr=48000):
    """Synthesize smooth airy water-whoosh + crystalline shimmer triad WAV (~ -9 dB peak)."""
    n_samples = int(sr * dur)
    rng = random.Random(77)
    raw = []
    lp1, lp2, lp3 = 0.0, 0.0, 0.0
    for i in range(n_samples):
        u = i / max(1, n_samples - 1)
        t = i / sr
        env = (math.sin(math.pi * u) ** 1.35)
        n = rng.uniform(-1.0, 1.0)
        # Sweep filter cutoff upwards then down for glossy whoosh
        alpha = 0.04 + 0.16 * (math.sin(math.pi * u) ** 1.2)
        lp1 += alpha * (n - lp1)
        lp2 += alpha * (lp1 - lp2)
        lp3 += alpha * (lp2 - lp3)
        whoosh = (lp2 - lp3) * 3.8 * env

        # Gentle sparkling triad shimmer (C5, G5, C6)
        chime_env = math.sin(min(1.0, u / 0.18) * math.pi * 0.5) * math.exp(-3.6 * max(0.0, u - 0.10))
        chime = (
            0.45 * math.sin(2.0 * math.pi * 523.25 * t)
            + 0.35 * math.sin(2.0 * math.pi * 783.99 * t)
            + 0.25 * math.sin(2.0 * math.pi * 1046.50 * t)
        ) * 0.26 * chime_env

        raw.append(whoosh + chime)

    peak = max(1e-6, max(abs(x) for x in raw))
    gain = 0.35 / peak  # ~ -9.1 dBFS max
    with wave.open(out_path, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        frames = bytearray()
        for idx, s in enumerate(raw):
            pan = 0.5 + 0.25 * math.cos(math.pi * (idx / max(1, n_samples - 1)))
            l_val = max(-32767, min(32767, int(s * gain * (1.2 - pan * 0.4) * 32767)))
            r_val = max(-32767, min(32767, int(s * gain * (0.8 + pan * 0.4) * 32767)))
            frames += struct.pack("<hh", l_val, r_val)
        wf.writeframes(bytes(frames))


def main():
    os.makedirs(os.path.dirname(OUTPUT_VIDEO), exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()

    sprites = {
        "open":   prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_cyan_koi_cutout.png")),
        "half":   prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_cyan_koi_blink_half.png")),
        "closed": prepare_mascot_sprite(os.path.join(ASSETS_DIR, "mascot_cyan_koi_blink_closed.png")),
    }

    doodle_img = Image.open(os.path.join(ASSETS_DIR, "doodle_pattern_3x.png")).convert("RGBA")
    star_raw = Image.open(os.path.join(ASSETS_DIR, "sparkle_star.png")).convert("RGBA")
    star_base = star_raw.resize((30, 30), Image.Resampling.LANCZOS)

    banner_emerald = make_tilted_candy_banner(doodle_img, (46, 232, 108), (14, 158, 68))
    banner_climax = make_tilted_candy_banner(doodle_img, (12, 212, 232), (18, 102, 224))
    headline_cards = [make_headline_card(h) for h in HEADLINES]

    dur1 = (SEG1["end"] - SEG1["start"]) / SEG1["speed"]
    dur2 = (SEG2["end"] - SEG2["start"]) / SEG2["speed"] + HOLD_TAIL_SEC
    xfade_offset = max(0.5, dur1 - XFADE_DUR)
    total_dur = dur1 + dur2 - XFADE_DUR
    n_ov_frames = int(math.ceil((total_dur + 0.3) * OV_FPS))
    print(f"Estimated total duration: {total_dur:.2f}s (xfade @{xfade_offset:.2f}s) | Generating {n_ov_frames} overlay frames @{OV_FPS}fps...")

    trans_dir = tempfile.mkdtemp(prefix="hf_trans_")
    make_transition_sweep_frames(trans_dir, star_raw, n_frames=30)
    whoosh_path = os.path.join(trans_dir, "whoosh_sfx.wav")
    make_whoosh_wav(whoosh_path, dur=0.55, sr=48000)

    with tempfile.NamedTemporaryFile(mode="w", suffix=".log", delete=False, encoding="utf-8") as logf:
        log_path = logf.name

    _, max1 = measure_audio_db(ffmpeg, CLIP1, f"[0:a]atrim=start={SEG1['start']:.2f}:end={SEG1['end']:.2f},asetpts=PTS-STARTPTS")
    _, max2 = measure_audio_db(ffmpeg, CLIP2, f"[0:a]atrim=start={SEG2['start']:.2f}:end={SEG2['end']:.2f},asetpts=PTS-STARTPTS")
    raw_max_db = max(max1, max2)
    clean_af = build_clean_audio_filters(raw_max_db, hold_sec=0.0, total_dur=total_dur)

    trans_pattern = os.path.join(trans_dir, "trans_%02d.png")
    trans_end = xfade_offset + XFADE_DUR + 0.02
    delay_ms = int(round(xfade_offset * 1000))

    filters = [
        f"[0:v]trim=start={SEG1['start']:.2f}:end={SEG1['end']:.2f},setpts=(PTS-STARTPTS)/{SEG1['speed']:.4f},fps=60,settb=1/60000,format=yuv420p[vs1]",
        f"[1:v]trim=start={SEG2['start']:.2f}:end={SEG2['end']:.2f},setpts=(PTS-STARTPTS)/{SEG2['speed']:.4f},fps=60,tpad=stop_mode=clone:stop_duration={HOLD_TAIL_SEC:.2f},settb=1/60000,format=yuv420p[vs2]",
        f"[vs1][vs2]xfade=transition=slideleft:duration={XFADE_DUR:.3f}:offset={xfade_offset:.3f},eq=contrast=1.03:saturation=1.08:brightness=0.01,unsharp=3:3:0.30[vslide]",
        f"[3:v]format=rgba,fps=60,settb=1/60000,setpts=PTS+{xfade_offset:.3f}/TB[vtrans]",
        f"[vslide][vtrans]overlay=0:0:enable='between(t,{xfade_offset:.3f},{trans_end:.3f})':eof_action=pass[vbase]",
        "[2:v]fps=60,settb=1/60000[vov]",
        f"[vbase][vov]overlay=0:{OV_Y}:shortest=1,format=yuv420p[vout]",
        f"[0:a]atrim=start={SEG1['start']:.2f}:end={SEG1['end']:.2f},asetpts=PTS-STARTPTS,atempo={SEG1['speed']:.4f},aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo[as1]",
        f"[1:a]atrim=start={SEG2['start']:.2f}:end={SEG2['end']:.2f},asetpts=PTS-STARTPTS,atempo={SEG2['speed']:.4f},apad=pad_dur={HOLD_TAIL_SEC:.2f},aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo[as2]",
        f"[as1][as2]acrossfade=d={XFADE_DUR:.3f}:c1=tri:c2=tri[amain_raw]",
        f"[amain_raw]{clean_af}[amain]",
        f"[4:a]adelay={delay_ms}|{delay_ms},aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo[awhoosh]",
        "[amain][awhoosh]amix=inputs=2:duration=first:dropout_transition=0:normalize=0,alimiter=limit=0.88[aout]",
    ]
    filter_complex = ";".join(filters)

    cmd = [
        ffmpeg, "-y",
        "-i", CLIP1,
        "-i", CLIP2,
        "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{OV_W}x{OV_H}", "-r", str(OV_FPS), "-i", "pipe:0",
        "-framerate", "60", "-i", trans_pattern,
        "-i", whoosh_path,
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
        (24, 215, 0.80, 0.0),
        (245, 232, 0.72, 1.4),
        (252, 375, 0.78, 2.7),
        (26, 390, 0.68, 4.1),
        (788, 405, 0.76, 0.8),
        (315, 515, 0.72, 3.3),
    ]

    try:
        for f_idx in range(n_ov_frames):
            t = f_idx / OV_FPS
            frame = banner_emerald.copy()

            if t >= CLIMAX_START_SEC:
                blend_a = min(1.0, (t - CLIMAX_START_SEC) / 0.55)
                frame = banner_climax.copy() if blend_a >= 0.99 else Image.blend(banner_emerald, banner_climax, blend_a)

            # Active Titan One 3D headline
            for h_idx, h_spec in enumerate(HEADLINES):
                if h_spec["start"] <= t < h_spec["end"]:
                    dt = t - h_spec["start"]
                    sc = ease_out_back(dt / 0.30) if dt < 0.30 else 1.0
                    hc = headline_cards[h_idx]
                    if abs(sc - 1.0) > 0.005:
                        hc = hc.resize((max(4, int(hc.width * sc)), max(4, int(hc.height * sc))), Image.Resampling.BILINEAR)
                    hx = 556 - hc.width // 2
                    hy = 474 - hc.height // 2
                    frame.alpha_composite(hc, (hx, hy))
                    break

            # Entrance spring
            if t < 0.70:
                enter = ease_out_back(t / 0.70)
                y_enter_off = int((1.0 - enter) * 190)
                x_enter_off = int((1.0 - enter) * -80)
            else:
                y_enter_off, x_enter_off = 0, 0

            # MascotCyanKoi blink & celebratory swim motion
            b_state = pick_blink_state(t)
            base_sprite = sprites[b_state]
            if t >= CLIMAX_START_SEC:
                dt_c = t - CLIMAX_START_SEC
                pop_sc = ease_out_back(dt_c / 0.28) if dt_c < 0.28 else 1.0
                wag_freq = 2.3
                amp_px = 22.0
                bob_y = abs(math.sin(dt_c * math.pi * 1.9)) * -18.0
                tilt_deg = math.sin(dt_c * 2.0 * math.pi * 1.3) * 6.0
                breath = (1.0 + 0.038 * math.sin(t * 2.0 * math.pi * 1.8)) * pop_sc
                sparkle_boost = 1.28
            else:
                wag_freq = 1.35
                amp_px = 16.0
                bob_y = math.sin(t * 2.0 * math.pi * 1.05) * 10.0
                tilt_deg = math.sin(t * 2.0 * math.pi * 0.85) * 4.5
                breath = 1.0 + 0.028 * math.sin(t * 2.0 * math.pi * 1.1)
                sparkle_boost = 1.0

            phase = t * 2.0 * math.pi * wag_freq
            warped = warp_mascot_swim(base_sprite, phase, amp_px)

            sw = max(10, int(warped.width * breath))
            sh = max(10, int(warped.height * (2.0 - min(1.15, breath))))
            warped = warped.resize((sw, sh), Image.Resampling.BILINEAR)
            rotated = warped.rotate(tilt_deg, resample=Image.Resampling.BICUBIC, expand=True)

            mx = int(-22 + x_enter_off + (base_sprite.width - rotated.width) / 2)
            my = int(174 + y_enter_off + bob_y + (base_sprite.height - rotated.height) / 2)

            dst_x, dst_y = max(0, mx), max(0, my)
            src_x, src_y = max(0, -mx), max(0, -my)
            if dst_x < OV_W and dst_y < OV_H and src_x < rotated.width and src_y < rotated.height:
                cw = min(rotated.width - src_x, OV_W - dst_x)
                ch = min(rotated.height - src_y, OV_H - dst_y)
                if cw > 0 and ch > 0:
                    frame.alpha_composite(rotated.crop((src_x, src_y, src_x + cw, src_y + ch)), (dst_x, dst_y))

            for sx, sy, s_base, s_ph in sparkles:
                pulse = 0.55 + 0.45 * math.sin(t * 4.8 + s_ph)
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
        shutil.rmtree(trans_dir, ignore_errors=True)
        if os.path.exists(log_path):
            try:
                os.remove(log_path)
            except OSError:
                pass

    chk = subprocess.run([ffmpeg, "-hide_banner", "-i", OUTPUT_VIDEO], capture_output=True, text=True, encoding="utf-8", errors="replace")
    for line in chk.stderr.splitlines():
        if any(k in line for k in ("Duration:", "Stream #")):
            print("OUT:", line.strip())
    print("SIZE_MB:", round(os.path.getsize(OUTPUT_VIDEO) / (1024 * 1024), 2))


if __name__ == "__main__":
    main()
