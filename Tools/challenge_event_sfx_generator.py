#!/usr/bin/env python3
"""
CarpFlow — Procedural Challenge Event SFX Synthesizer (Pure Python Stdlib)
Generates 12 44.1kHz 16-bit PCM .wav clips tuned to D Major Pentatonic
into Assets/CarpFlow/Resources/Audio/ChallengeEvents/.
"""

import math
import random
import struct
import wave
from pathlib import Path

SR = 44100
PEAK = 0.92
ROOT = Path(__file__).resolve().parent.parent
OUT_DIR = ROOT / "Assets" / "CarpFlow" / "Resources" / "Audio" / "ChallengeEvents"


def make_buf(ms: float):
    n = max(1, int(round(ms * 0.001 * SR)))
    return [0.0] * n


def soft_clip(x: float) -> float:
    return math.tanh(x * 1.15) / math.tanh(1.15)


def write_wav(name: str, samples):
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    peak = max((abs(s) for s in samples), default=1e-6)
    scale = (PEAK / peak) if peak > 1e-6 else 1.0
    fade_n = min(len(samples), int(0.006 * SR))
    out = []
    for i, s in enumerate(samples):
        v = soft_clip(s * scale)
        if i >= len(samples) - fade_n:
            v *= max(0.0, (len(samples) - 1 - i) / max(1, fade_n))
        pcm = max(-32767, min(32767, int(round(v * 32767.0))))
        out.append(pcm)
    path = OUT_DIR / f"{name}.wav"
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(struct.pack(f"<{len(out)}h", *out))
    return path, len(out)


def biquad_bp(buf, f0: float, q: float):
    w0 = 2.0 * math.pi * min(f0, SR * 0.45) / SR
    alpha = math.sin(w0) / (2.0 * max(0.2, q))
    cos_w = math.cos(w0)
    b0 = alpha
    b1 = 0.0
    b2 = -alpha
    a0 = 1.0 + alpha
    a1 = -2.0 * cos_w
    a2 = 1.0 - alpha
    x1 = x2 = y1 = y2 = 0.0
    res = [0.0] * len(buf)
    for i, x0 in enumerate(buf):
        y0 = (b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        res[i] = y0
        x2, x1 = x1, x0
        y2, y1 = y1, y0
    return res


def biquad_hp(buf, f0: float, q: float = 0.707):
    w0 = 2.0 * math.pi * min(f0, SR * 0.45) / SR
    alpha = math.sin(w0) / (2.0 * max(0.2, q))
    cos_w = math.cos(w0)
    b0 = (1.0 + cos_w) * 0.5
    b1 = -(1.0 + cos_w)
    b2 = (1.0 + cos_w) * 0.5
    a0 = 1.0 + alpha
    a1 = -2.0 * cos_w
    a2 = 1.0 - alpha
    x1 = x2 = y1 = y2 = 0.0
    res = [0.0] * len(buf)
    for i, x0 in enumerate(buf):
        y0 = (b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        res[i] = y0
        x2, x1 = x1, x0
        y2, y1 = y1, y0
    return res


def add_bell(buf, start_ms: float, freq: float, dur_ms: float, amp: float, partials=(1.0, 2.0, 3.01)):
    i0 = int(round(start_ms * 0.001 * SR))
    n = int(round(dur_ms * 0.001 * SR))
    for k in range(n):
        idx = i0 + k
        if idx >= len(buf):
            break
        t = k / SR
        att = min(1.0, t / 0.004)
        dec = math.exp(-t * 1000.0 / max(15.0, dur_ms * 0.36))
        v = 0.0
        for pi, ratio in enumerate(partials):
            p_dec = math.exp(-t * (pi + 1) * 5.0)
            v += (0.65 ** pi) * p_dec * math.sin(2.0 * math.pi * freq * ratio * t)
        buf[idx] += amp * att * dec * v


def add_sweep(buf, start_ms: float, dur_ms: float, f_start: float, f_end: float, amp: float, exp_decay: float = 8.0):
    i0 = int(round(start_ms * 0.001 * SR))
    n = max(1, int(round(dur_ms * 0.001 * SR)))
    phase = 0.0
    for k in range(n):
        idx = i0 + k
        if idx >= len(buf):
            break
        u = k / n
        f = f_start * ((f_end / max(1.0, f_start)) ** u)
        phase += 2.0 * math.pi * f / SR
        att = min(1.0, k / (0.004 * SR))
        env = att * math.exp(-u * exp_decay)
        buf[idx] += amp * env * math.sin(phase)


def add_filtered_noise(buf, start_ms: float, dur_ms: float, center_hz: float, q: float, amp: float, attack_ms: float = 8.0, release_ms: float = 80.0, seed: int = 42):
    rng = random.Random(seed)
    n = max(1, int(round(dur_ms * 0.001 * SR)))
    noise = [rng.uniform(-1.0, 1.0) for _ in range(n)]
    filtered = biquad_bp(noise, center_hz, q)
    i0 = int(round(start_ms * 0.001 * SR))
    att_n = max(1, int(round(attack_ms * 0.001 * SR)))
    rel_n = max(1, int(round(release_ms * 0.001 * SR)))
    for k in range(n):
        idx = i0 + k
        if idx >= len(buf):
            break
        env = 1.0
        if k < att_n:
            env *= k / att_n
        if k > n - rel_n:
            env *= max(0.0, (n - k) / rel_n)
        buf[idx] += amp * env * filtered[k]


def gen_reverse_on():
    b = make_buf(320)
    add_sweep(b, 0, 260, 130.0, 58.0, 0.55, 6.0)      # Taiko sub thump
    add_bell(b, 15, 440.0, 290, 0.35, (1.0, 2.0))      # Bronze A4
    add_bell(b, 45, 659.25, 260, 0.28, (1.0, 2.41))    # E5 harmonic seal lock
    add_filtered_noise(b, 0, 120, 900.0, 2.2, 0.35, 4, 80, 101)
    return b


def gen_reverse_bounce():
    b = make_buf(180)
    add_sweep(b, 0, 130, 340.0, 145.0, 0.65, 9.0)      # Soft elastic hollow deflection
    add_sweep(b, 18, 120, 230.0, 165.0, 0.35, 11.0)    # Secondary bounce
    add_filtered_noise(b, 0, 90, 620.0, 2.6, 0.45, 2, 65, 102)
    return b


def gen_reverse_break():
    b = make_buf(420)
    add_filtered_noise(b, 0, 160, 1100.0, 1.4, 0.55, 12, 110, 103)  # Hydro swipe whoosh
    add_sweep(b, 40, 180, 260.0, 90.0, 0.38, 7.0)
    add_bell(b, 55, 587.33, 330, 0.42, (1.0, 2.0, 3.0))  # D5 Jade shatter
    add_bell(b, 115, 880.00, 300, 0.36, (1.0, 2.0))      # A5 shimmer
    return b


def gen_frost_freeze():
    b = make_buf(480)
    add_filtered_noise(b, 0, 400, 3800.0, 1.8, 0.45, 35, 260, 201)
    add_bell(b, 10, 1174.66, 360, 0.25, (1.0, 2.75))     # D6 crystal
    add_bell(b, 85, 1479.98, 340, 0.22, (1.0, 2.75))     # F#6
    add_bell(b, 175, 1760.00, 290, 0.20, (1.0, 2.0))     # A6
    return b


def gen_frost_crack():
    # Crisp dual-transient glass/ice snap tuned to D5 (587.33Hz) so FeedbackService escalates D5 -> F#5 -> A5
    b = make_buf(170)
    rng = random.Random(202)
    snap = [rng.uniform(-1.0, 1.0) for _ in range(int(0.028 * SR))]
    snap_hp = biquad_hp(snap, 2600.0, 0.8)
    for k, v in enumerate(snap_hp):
        b[k] += 0.65 * math.exp(-k / (0.005 * SR)) * v
    add_bell(b, 0, 587.33, 155, 0.42, (1.0, 2.76, 4.12))
    add_bell(b, 22, 1174.66, 120, 0.22, (1.0, 2.15))
    return b


def gen_frost_shatter():
    b = make_buf(520)
    # Initial sharp crack
    crack = gen_frost_crack()
    for i, v in enumerate(crack):
        b[i] += v * 0.72
    # Sparkling crystal debris burst + hydro rush
    add_filtered_noise(b, 18, 220, 4200.0, 1.3, 0.55, 4, 160, 203)
    add_filtered_noise(b, 35, 300, 950.0, 1.6, 0.42, 20, 200, 204)
    add_bell(b, 30, 587.33, 420, 0.32, (1.0, 2.0))       # D5
    add_bell(b, 75, 739.99, 400, 0.30, (1.0, 2.0))       # F#5
    add_bell(b, 120, 880.00, 380, 0.30, (1.0, 2.0))      # A5
    add_bell(b, 175, 1174.66, 340, 0.32, (1.0, 2.0))     # D6
    return b


def gen_vortex_spawn():
    b = make_buf(300)
    add_sweep(b, 0, 240, 420.0, 170.0, 0.45, 5.5)
    add_filtered_noise(b, 0, 260, 720.0, 2.4, 0.50, 25, 140, 301)
    add_bell(b, 25, 587.33, 220, 0.18, (1.0, 1.5))
    return b


def gen_vortex_hit():
    # Buoyant water-drum bloop tuned cleanly to D5 (587.33Hz) for pentatonic step scaling
    b = make_buf(150)
    add_sweep(b, 0, 55, 290.0, 587.33, 0.58, 4.5)
    add_bell(b, 18, 587.33, 120, 0.38, (1.0, 2.0))
    add_filtered_noise(b, 0, 65, 1400.0, 3.0, 0.32, 2, 45, 302)
    return b


def gen_vortex_break():
    b = make_buf(360)
    add_sweep(b, 0, 65, 310.0, 680.0, 0.32, 1.5)         # 65ms suction anticipation
    add_sweep(b, 65, 95, 240.0, 880.0, 0.62, 7.0)        # Crisp hydro-pop!
    add_filtered_noise(b, 65, 170, 1650.0, 1.8, 0.48, 3, 120, 303)
    add_bell(b, 75, 880.00, 260, 0.35, (1.0, 2.0))       # A5
    add_bell(b, 125, 1174.66, 230, 0.35, (1.0, 2.0))     # D6
    return b


def gen_storm_on():
    b = make_buf(420)
    add_filtered_noise(b, 0, 360, 340.0, 1.6, 0.65, 40, 200, 401)   # Warm deep wind swell
    add_sweep(b, 110, 90, 420.0, 140.0, 0.48, 9.0)                  # Lock clack
    add_bell(b, 115, 293.66, 250, 0.30, (1.0, 2.0))                 # D4 resonant rim
    return b


def gen_storm_crack():
    b = make_buf(220)
    add_filtered_noise(b, 0, 70, 2900.0, 1.8, 0.42, 2, 50, 402)
    add_bell(b, 8, 587.33, 200, 0.48, (1.0, 2.0, 3.0))   # D5 golden strike
    return b


def gen_storm_break():
    b = make_buf(560)
    add_sweep(b, 0, 300, 145.0, 55.0, 0.62, 6.0)         # Taiko sub boom
    add_filtered_noise(b, 0, 260, 2200.0, 1.2, 0.42, 8, 180, 403)
    notes = [587.33, 659.25, 739.99, 880.00, 987.77, 1174.66]  # D5..D6 pentatonic glissando
    for idx, freq in enumerate(notes):
        add_bell(b, 35 + idx * 45, freq, 340 - idx * 20, 0.32, (1.0, 2.0))
    return b


SPECS = [
    ("SFX_EVT_REVERSE_ON", gen_reverse_on),
    ("SFX_EVT_REVERSE_BOUNCE", gen_reverse_bounce),
    ("SFX_EVT_REVERSE_BREAK", gen_reverse_break),
    ("SFX_EVT_FROST_FREEZE", gen_frost_freeze),
    ("SFX_EVT_FROST_CRACK", gen_frost_crack),
    ("SFX_EVT_FROST_SHATTER", gen_frost_shatter),
    ("SFX_EVT_VORTEX_SPAWN", gen_vortex_spawn),
    ("SFX_EVT_VORTEX_HIT", gen_vortex_hit),
    ("SFX_EVT_VORTEX_BREAK", gen_vortex_break),
    ("SFX_EVT_STORM_ON", gen_storm_on),
    ("SFX_EVT_STORM_CRACK", gen_storm_crack),
    ("SFX_EVT_STORM_BREAK", gen_storm_break),
]


def main():
    for name, fn in SPECS:
        path, n = write_wav(name, fn())
        print(f"OK {path.name} ({n} samples / {n * 1000 // SR} ms)")


if __name__ == "__main__":
    main()
