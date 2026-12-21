#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
CarpFlow — Multi-Pack Stereo Sound & Music Synthesizer (v2: Physical Modeling + Musical Scores)
=================================================================================================
Synthesizes 14 distinct Sound & Music packs under `Assets/CarpFlow/Audio/Packs/<pack_id>/`:
  - 7 seamless, tail-wrapped, phase-locked STEREO (2-ch) BGM & Stem WAVs (44.1 kHz / 16-bit PCM)
  - 63 expressive MONO SFX WAVs covering all 54 FeedbackIds + splash variants + combo tiers
  - `pack_manifest.json` with verified LUFS/RMS, peak dBFS, channels, durations, and descriptions.

Why v2 sounds human, warm, and distinct instead of cloned/robotic:
  1. Block-iterative Karplus-Strong waveguide strings (`ks_string`) for real plucked guitars, pipa,
     koto, pizzicato strings, upright bass, slap bass, harp, harpsichord & funk clavinet.
  2. Stretched-partial piano/Rhodes, rolled chord strums, continuous legato phrase synthesizer with
     portamento & delayed natural vibrato, micro-timing humanization & dynamic velocity phrasing.
  3. True stereo mixing with constant-power panning, stereo chorus, sidechain pump & Freeverb hall.
  4. 14 bespoke hand-composed scores across distinct meters (including 3/4 Waltz, Bossa-Nova,
     Swing Jazz, J Dilla Lo-Fi, Boom-Bap Hip-Hop, Cartoon Ragtime, Sneaky Caper & Funk Disco).
"""

from __future__ import annotations

import argparse
import json
import math
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Dict, List, Optional, Tuple

import numpy as np
from scipy import signal
from scipy.io import wavfile

SAMPLE_RATE = 44100
BGM_PEAK_CEILING = 0.86  # ~ -1.3 dBFS
SFX_PEAK_CEILING = 0.82  # ~ -1.7 dBFS (safe multi-voice burst headroom)


# =============================================================================
# PITCH & THEORY UTILITIES
# =============================================================================

_SEMITONE_MAP = {
    "C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3,
    "E": 4, "F": 5, "F#": 6, "Gb": 6, "G": 7, "G#": 8,
    "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11,
}


def note_hz(name: str) -> float:
    if len(name) >= 3 and name[1] in ("#", "b"):
        pc, octv = name[:2], int(name[2:])
    else:
        pc, octv = name[:1], int(name[1:])
    midi = (octv + 1) * 12 + _SEMITONE_MAP[pc]
    return 440.0 * (2.0 ** ((midi - 69) / 12.0))


# =============================================================================
# CORE DSP, FILTERS & STEREO ENGINE
# =============================================================================

def butter_filter(sig: np.ndarray, cutoff, btype: str = "low", order: int = 4) -> np.ndarray:
    nyq = 0.5 * SAMPLE_RATE
    if isinstance(cutoff, (tuple, list)):
        lo_hz = max(18.0, min(float(cutoff[0]), nyq * 0.90))
        hi_hz = max(lo_hz + 40.0, min(float(cutoff[1]), nyq * 0.98))
        sos = signal.butter(order, [lo_hz / nyq, hi_hz / nyq], btype=btype, output="sos")
    else:
        norm = max(18.0, min(float(cutoff), nyq * 0.97)) / nyq
        sos = signal.butter(order, norm, btype=btype, output="sos")
    axis = 0 if sig.ndim > 1 else -1
    return signal.sosfilt(sos, sig, axis=axis)


def peaking_eq(sig: np.ndarray, center_hz: float, q: float, gain_db: float) -> np.ndarray:
    center_hz = max(25.0, min(float(center_hz), SAMPLE_RATE * 0.45))
    a = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * math.pi * center_hz / SAMPLE_RATE
    alpha = math.sin(w0) / (2.0 * max(0.2, q))
    cos_w0 = math.cos(w0)
    b0 = 1.0 + alpha * a
    b1 = -2.0 * cos_w0
    b2 = 1.0 - alpha * a
    a0 = 1.0 + alpha / a
    a1 = -2.0 * cos_w0
    a2 = 1.0 - alpha / a
    axis = 0 if sig.ndim > 1 else -1
    return signal.lfilter([b0 / a0, b1 / a0, b2 / a0], [1.0, a1 / a0, a2 / a0], sig, axis=axis)


def pink_noise(num_samples: int, seed: int = 42) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.standard_normal(num_samples)
    fft = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(num_samples, d=1.0 / SAMPLE_RATE)
    scale = np.ones_like(freqs)
    nz = freqs > 0
    scale[nz] = 1.0 / np.sqrt(freqs[nz])
    pink = np.fft.irfft(fft * scale, n=num_samples)
    m = float(np.max(np.abs(pink)))
    return pink / m if m > 1e-9 else pink


def perc_env(n: int, attack_ms: float, decay_ms: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    att = max(0.0004, attack_ms * 0.001)
    tau = max(0.003, decay_ms * 0.001)
    env = np.empty(n, dtype=np.float64)
    m = t < att
    env[m] = np.sin(0.5 * math.pi * t[m] / att)
    env[~m] = np.exp(-(t[~m] - att) / tau)
    fade = min(n // 6, int(0.004 * SAMPLE_RATE))
    if fade > 1:
        env[-fade:] *= np.linspace(1.0, 0.0, fade)
    return env


def pad_env(n: int, att_sec: float, rel_sec: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    dur = n / SAMPLE_RATE
    env = np.ones(n, dtype=np.float64)
    a = min(att_sec, dur * 0.45)
    r = min(rel_sec, dur * 0.45)
    if a > 0:
        ma = t < a
        env[ma] = 0.5 * (1.0 - np.cos(math.pi * t[ma] / a))
    if r > 0:
        mr = t > (dur - r)
        env[mr] = np.minimum(env[mr], 0.5 * (1.0 + np.cos(math.pi * (t[mr] - (dur - r)) / r)))
    return env


def sweep_sine(t: np.ndarray, f0: float, f1: float) -> np.ndarray:
    dur = max(1e-6, t[-1] if len(t) > 1 else 1.0 / SAMPLE_RATE)
    if f0 > 0 and f1 > 0 and abs(f1 - f0) > 1e-3:
        k = math.log(f1 / f0) / dur
        phase = 2.0 * math.pi * f0 * (np.exp(k * t) - 1.0) / k
    else:
        phase = 2.0 * math.pi * f0 * t
    return np.sin(phase)


def to_stereo(sig: np.ndarray, pan: float = 0.0) -> np.ndarray:
    if sig.ndim == 2:
        return sig
    p = max(-1.0, min(1.0, pan))
    ang = (p + 1.0) * (math.pi * 0.25)
    lr = np.empty((len(sig), 2), dtype=np.float64)
    lr[:, 0] = sig * math.cos(ang)
    lr[:, 1] = sig * math.sin(ang)
    return lr


def mix_at(canvas: np.ndarray, clip: np.ndarray, offset_sec: float, gain: float = 1.0) -> None:
    """Mix a 1D clip onto a 1D mono canvas (used by SFX composers)."""
    start = int(round(offset_sec * SAMPLE_RATE))
    if start < 0:
        clip = clip[-start:]
        start = 0
    if start >= len(canvas) or len(clip) == 0:
        return
    end = min(len(canvas), start + len(clip))
    canvas[start:end] += gain * clip[: end - start]


def mix_at_stereo(
    canvas_lr: np.ndarray,
    clip: np.ndarray,
    offset_sec: float,
    gain: float = 1.0,
    pan: float = 0.0,
) -> None:
    """Mix a mono or stereo clip onto a 2-channel [N, 2] stereo canvas."""
    if len(clip) == 0 or gain == 0.0:
        return
    start = int(round(offset_sec * SAMPLE_RATE))
    if start < 0:
        clip = clip[-start:]
        start = 0
    if start >= len(canvas_lr) or len(clip) == 0:
        return
    end = min(len(canvas_lr), start + len(clip))
    seg = clip[: end - start]
    if seg.ndim == 1:
        p = max(-1.0, min(1.0, pan))
        ang = (p + 1.0) * (math.pi * 0.25)
        canvas_lr[start:end, 0] += (gain * math.cos(ang)) * seg
        canvas_lr[start:end, 1] += (gain * math.sin(ang)) * seg
    else:
        canvas_lr[start:end, :] += gain * seg


def mix_two(a: np.ndarray, b: np.ndarray, ga: float, gb: float) -> np.ndarray:
    n = max(len(a), len(b))
    out = np.zeros(n, dtype=np.float64)
    out[: len(a)] += ga * a
    out[: len(b)] += gb * b
    return out


# =============================================================================
# STEREO FREEVERB, CHORUS, SIDECHAIN & TAPE EFFECTS
# =============================================================================

def damped_comb_block(x: np.ndarray, delay_smp: int, fb: float, damp: float = 0.35) -> np.ndarray:
    y = x.copy()
    n = len(x)
    d = max(16, int(delay_smp))
    a1 = 1.0 - 0.5 * damp
    a2 = 0.5 * damp
    for start in range(d, n, d):
        end = min(start + d, n)
        prev = y[start - d : end - d]
        if damp > 0.0 and len(prev) > 1:
            prev_s = np.empty_like(prev)
            prev_s[0] = prev[0]
            prev_s[1:] = prev[:-1]
            y[start:end] += fb * (a1 * prev + a2 * prev_s)
        else:
            y[start:end] += fb * prev
    return y


def allpass_block(x: np.ndarray, delay_smp: int, g: float = 0.5) -> np.ndarray:
    d = max(16, int(delay_smp))
    n = len(x)
    w = x.copy()
    for start in range(d, n, d):
        end = min(start + d, n)
        w[start:end] += g * w[start - d : end - d]
    y = -g * w
    if n > d:
        y[d:] += w[:-d]
    return y


def apply_stereo_reverb(
    sig_lr: np.ndarray,
    wet: float = 0.24,
    room: float = 0.74,
    damp: float = 0.38,
) -> np.ndarray:
    if wet <= 0.005:
        return sig_lr
    fb = max(0.55, min(0.88, room * 0.84 + 0.14))
    in_l = sig_lr[:, 0] * 0.72 + sig_lr[:, 1] * 0.28
    in_r = sig_lr[:, 1] * 0.72 + sig_lr[:, 0] * 0.28

    combs_l = (1557, 1617, 1491, 1422)
    combs_r = (1580, 1640, 1514, 1445)
    acc_l = np.zeros_like(in_l)
    acc_r = np.zeros_like(in_r)
    for dl, dr in zip(combs_l, combs_r):
        acc_l += damped_comb_block(in_l, dl, fb, damp)
        acc_r += damped_comb_block(in_r, dr, fb, damp)
    acc_l *= 0.25
    acc_r *= 0.25

    for ap_l, ap_r in ((556, 579), (441, 464)):
        acc_l = allpass_block(acc_l, ap_l, 0.5)
        acc_r = allpass_block(acc_r, ap_r, 0.5)

    wet_lr = np.column_stack((acc_l, acc_r))
    wet_lr = butter_filter(wet_lr, 5600.0, btype="low", order=2)
    return (1.0 - wet) * sig_lr + wet * wet_lr


def apply_mono_reverb(sig: np.ndarray, wet: float = 0.18, room: float = 0.65) -> np.ndarray:
    if wet <= 0.005:
        return sig
    fb = max(0.50, min(0.82, room * 0.80 + 0.10))
    acc = 0.25 * (
        damped_comb_block(sig, 1117, fb, 0.36)
        + damped_comb_block(sig, 1289, fb, 0.36)
        + damped_comb_block(sig, 1453, fb, 0.36)
        + damped_comb_block(sig, 1619, fb, 0.36)
    )
    acc = allpass_block(acc, 441, 0.48)
    acc = butter_filter(acc, 5200.0, "low", 2)
    return (1.0 - wet) * sig + wet * acc


def apply_stereo_chorus(
    sig_lr: np.ndarray,
    depth_ms: float = 2.6,
    rate_hz: float = 0.38,
    mix: float = 0.22,
) -> np.ndarray:
    if mix <= 0.005:
        return sig_lr
    n = len(sig_lr)
    idx = np.arange(n, dtype=np.float64)
    t = idx / SAMPLE_RATE
    base_d = 0.011 * SAMPLE_RATE
    depth_s = (depth_ms * 0.001) * SAMPLE_RATE
    dl = np.clip(idx - (base_d + depth_s * np.sin(2.0 * math.pi * rate_hz * t)), 0.0, n - 1.0)
    dr = np.clip(idx - (base_d + depth_s * np.sin(2.0 * math.pi * rate_hz * t + math.pi * 0.65)), 0.0, n - 1.0)
    ch_l = np.interp(dl, idx, sig_lr[:, 0])
    ch_r = np.interp(dr, idx, sig_lr[:, 1])
    wet = np.column_stack((ch_l, ch_r))
    return (1.0 - mix) * sig_lr + mix * wet


def apply_sidechain_pump(
    sig_lr: np.ndarray,
    kick_times: List[float],
    depth: float = 0.32,
    release_sec: float = 0.17,
) -> np.ndarray:
    if not kick_times or depth <= 0.01:
        return sig_lr
    n = len(sig_lr)
    gain = np.ones(n, dtype=np.float64)
    rel_s = max(128, int(round(release_sec * SAMPLE_RATE)))
    att_s = int(0.006 * SAMPLE_RATE)
    env_seg = np.ones(rel_s, dtype=np.float64)
    env_seg[:att_s] = 1.0 - depth * np.linspace(0.0, 1.0, att_s)
    env_seg[att_s:] = 1.0 - depth * (1.0 - np.linspace(0.0, 1.0, rel_s - att_s) ** 0.7)
    for kt in kick_times:
        s = int(round(kt * SAMPLE_RATE))
        if 0 <= s < n:
            e = min(n, s + rel_s)
            gain[s:e] = np.minimum(gain[s:e], env_seg[: e - s])
    return sig_lr * gain[:, None]


def vinyl_crackle_bed(n: int, density_hz: float = 12.0, seed: int = 101) -> np.ndarray:
    rng = np.random.default_rng(seed)
    hiss = butter_filter(pink_noise(n, seed + 1), (320.0, 3200.0), "band", 2) * 0.25
    num_pops = max(8, int((n / SAMPLE_RATE) * density_hz))
    pops = np.zeros(n, dtype=np.float64)
    locs = rng.integers(0, max(1, n - 120), size=num_pops)
    amps = rng.uniform(0.18, 0.85, size=num_pops) * rng.choice([-1.0, 1.0], size=num_pops)
    for loc, amp in zip(locs, amps):
        pops[loc] += amp
        if loc + 6 < n:
            pops[loc + 6] -= 0.4 * amp
    pops = butter_filter(pops, (1400.0, 6200.0), "band", 2)
    return hiss + pops * 0.75


def wrap_seamless_loop_stereo(raw_lr: np.ndarray, loop_samples: int) -> np.ndarray:
    looped = raw_lr[:loop_samples].copy()
    if len(raw_lr) > loop_samples:
        tail = raw_lr[loop_samples:].copy()
        avail = min(len(tail), loop_samples)
        edge = min(avail, int(0.08 * SAMPLE_RATE))
        if edge > 1:
            tail[:avail][-edge:] *= np.linspace(1.0, 0.0, edge)[:, None]
        looped[:avail] += tail[:avail]
    return looped


def to_pcm16(sig: np.ndarray, ceiling: float) -> np.ndarray:
    sig = np.nan_to_num(sig, nan=0.0, posinf=0.0, neginf=0.0)
    peak = float(np.max(np.abs(sig)))
    if peak > 1e-8:
        if peak > ceiling:
            sig = np.tanh(sig / peak * 1.15)
            peak2 = float(np.max(np.abs(sig)))
            sig = sig * (ceiling / max(1e-8, peak2))
        else:
            sig = sig * min(1.0, ceiling / peak)
    fade = min(len(sig) // 8, int(0.002 * SAMPLE_RATE))
    if fade > 1:
        ramp_in = np.linspace(0.0, 1.0, fade)
        ramp_out = np.linspace(1.0, 0.0, fade)
        if sig.ndim == 2:
            sig[:fade] *= ramp_in[:, None]
            sig[-fade:] *= ramp_out[:, None]
        else:
            sig[:fade] *= ramp_in
            sig[-fade:] *= ramp_out
    return np.clip(np.round(sig * 32767.0), -32767, 32767).astype(np.int16)


def finalize_bgm_stereo(
    sig_lr: np.ndarray,
    target_rms_db: float = -18.2,
    slot_dip_db: float = 0.0,
    lp_hz: Optional[float] = None,
) -> np.ndarray:
    sig_lr = sig_lr - np.mean(sig_lr, axis=0, keepdims=True)
    sig_lr = butter_filter(sig_lr, 30.0, btype="high", order=2)
    if abs(slot_dip_db) > 0.05:
        sig_lr = peaking_eq(sig_lr, 2500.0, 1.05, slot_dip_db)
    if lp_hz is not None:
        sig_lr = butter_filter(sig_lr, lp_hz, btype="low", order=2)
    rms = float(np.sqrt(np.mean(sig_lr ** 2)))
    if rms > 1e-8:
        desired = 10.0 ** (target_rms_db / 20.0)
        sig_lr = sig_lr * (desired / rms)
        peak = float(np.max(np.abs(sig_lr)))
        if peak > BGM_PEAK_CEILING:
            knee = BGM_PEAK_CEILING * 0.82
            abs_s = np.abs(sig_lr)
            headroom = BGM_PEAK_CEILING - knee
            sig_lr = np.where(
                abs_s > knee,
                np.sign(sig_lr) * (knee + headroom * np.tanh((abs_s - knee) / max(1e-6, headroom))),
                sig_lr,
            )
    # Smooth 1.5ms loop seam on stereo boundary
    seam = min(64, len(sig_lr) // 20)
    if seam > 4:
        mid = 0.5 * (sig_lr[0] + sig_lr[-1])
        w = np.linspace(0.0, 1.0, seam)[:, None]
        sig_lr[:seam] = sig_lr[:seam] * w + mid * (1.0 - w)
        sig_lr[-seam:] = sig_lr[-seam:] * (1.0 - w) + mid * w
    return to_pcm16(sig_lr, BGM_PEAK_CEILING)


def finalize_sfx_mono(
    sig: np.ndarray,
    target_peak: float = SFX_PEAK_CEILING,
    hp_hz: float = 90.0,
    presence_dip_db: float = -2.2,
    lp_hz: Optional[float] = None,
    lp_order: int = 1,
    soft_drive: float = 1.08,
) -> np.ndarray:
    sig = sig - np.mean(sig)
    sig = butter_filter(sig, max(28.0, hp_hz), btype="high", order=2)
    eff_lp = min(11500.0 if lp_hz is None else lp_hz, SAMPLE_RATE * 0.42)
    sig = butter_filter(sig, eff_lp, btype="low", order=lp_order)
    if abs(presence_dip_db) > 0.05:
        sig = peaking_eq(sig, 3200.0, 1.15, presence_dip_db)
    peak = float(np.max(np.abs(sig)))
    if peak > 1e-8:
        sig = np.tanh((sig / peak) * soft_drive)
        sig = sig / max(1e-8, float(np.max(np.abs(sig)))) * target_peak
    return to_pcm16(sig, target_peak)


# =============================================================================
# PHYSICAL MODELING & EXPRESSIVE ACOUSTIC INSTRUMENTS
# =============================================================================

def ks_string(
    freq: float,
    dur: float,
    brightness: float = 0.75,
    damping: float = 0.994,
    pluck_pos: float = 0.28,
    body_hz: float = 260.0,
    body_db: float = 4.0,
    vel: float = 0.85,
    seed: int = 1,
) -> np.ndarray:
    """
    Fast period-block Karplus-Strong waveguide plucked string with pick-position comb,
    velocity-coupled loop lowpass damping, and wooden resonant body EQ.
    """
    n = max(128, int(round(dur * SAMPLE_RATE)))
    bright_eff = max(0.18, min(0.96, brightness * (0.65 + 0.35 * vel)))
    w = 0.50 + 0.34 * bright_eff  # higher w = brighter decay; loop lowpass delay = (1 - w) samples
    p_exact = SAMPLE_RATE / max(28.0, freq)
    d_rem = max(8.0, p_exact - (1.0 - w))
    p = max(8, min(n // 2, int(math.floor(d_rem))))
    frac = max(0.0, min(0.9999, d_rem - p))

    exc = pink_noise(p, seed=seed + int(freq * 3))
    pick_d = max(1, min(p - 1, int(round(p * max(0.06, min(0.48, pluck_pos))))))
    exc_comb = exc.copy()
    exc_comb[pick_d:] -= 0.72 * exc[:-pick_d]
    if bright_eff < 0.92:
        exc_comb = butter_filter(exc_comb, 900.0 + bright_eff * 6200.0, "low", 2)
    m = float(np.max(np.abs(exc_comb)))
    if m > 1e-8:
        exc_comb /= m

    out = np.zeros(n, dtype=np.float64)
    out[:p] = exc_comb * (0.55 + 0.45 * vel)

    # Combined fractional delay + loop lowpass 3-tap FIR (exact phase delay = frac + 1 - w)
    c0 = (1.0 - frac) * w
    c1 = (1.0 - frac) * (1.0 - w) + frac * w
    c2 = frac * (1.0 - w)
    damping_eff = min(0.9985, damping + 0.002 * 4.0 * frac * (1.0 - frac))

    for pos in range(p, n, p):
        blk = min(p, n - pos)
        prev0 = out[pos - p : pos - p + blk]
        prev1 = np.empty(blk, dtype=np.float64)
        prev1[0] = out[pos - p - 1] if pos > p else 0.0
        if blk > 1:
            prev1[1:] = prev0[:-1]
        prev2 = np.empty(blk, dtype=np.float64)
        prev2[0] = out[pos - p - 2] if pos > p + 1 else 0.0
        if blk > 1:
            prev2[1] = out[pos - p - 1] if pos > p else 0.0
        if blk > 2:
            prev2[2:] = prev0[:-2]
        out[pos : pos + blk] = damping_eff * (c0 * prev0 + c1 * prev1 + c2 * prev2)

    if abs(body_db) > 0.2:
        out = peaking_eq(out, body_hz, 1.8, body_db)
    fade = min(n // 5, int(0.015 * SAMPLE_RATE))
    if fade > 2:
        out[-fade:] *= np.linspace(1.0, 0.0, fade)
    return out


def inst_piano_rich(freq: float, dur: float, vel: float = 0.80, felt: bool = False, seed: int = 1) -> np.ndarray:
    """Stretched-partial Concert Grand or Muted Felt Piano with unison string shimmer & hammer thump."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    max_k = 4 if felt else 8
    bright = 0.38 + 0.62 * vel
    out = np.zeros(n, dtype=np.float64)
    for k in range(1, max_k + 1):
        fk = freq * k * math.sqrt(1.0 + 0.00018 * k * k)
        if fk >= SAMPLE_RATE * 0.42:
            break
        amp = (0.72 ** (k - 1)) * (1.0 if k <= 2 else bright)
        tau = max(45.0, dur * (520.0 if felt else 440.0) / (k ** 0.72))
        s1 = np.sin(2.0 * math.pi * fk * t)
        s2 = np.sin(2.0 * math.pi * fk * 1.0007 * t) if k <= 4 else s1
        out += amp * 0.5 * (s1 + s2) * perc_env(n, 8.0 if felt else 1.8, tau)
    # Soft wool/felt hammer knock
    hammer_band = (140.0, 620.0) if felt else (260.0, 2200.0)
    hammer = butter_filter(pink_noise(n, seed + int(freq)), hammer_band, "band", 2) * perc_env(n, 0.8, 12.0 if felt else 7.0)
    sig = out * 0.62 + hammer * (0.20 if felt else 0.13) * vel
    cutoff = (1150.0 + 550.0 * vel) if felt else (2400.0 + 3800.0 * vel)
    return butter_filter(peaking_eq(sig, 240.0, 1.4, 2.5), cutoff, "low", 2)


def inst_rhodes_lush(freq: float, dur: float, vel: float = 0.80, trem_hz: float = 2.6, seed: int = 1) -> np.ndarray:
    """Velocity-sensitive Mark I Fender Rhodes with warm reed bark & bell tine attack."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    fm_amt = (0.38 + 1.25 * (vel ** 1.4)) * np.exp(-t / 0.050)
    tine = np.sin(2.0 * math.pi * freq * t + fm_amt * np.sin(2.0 * math.pi * freq * 3.0 * t))
    bark = (0.18 + 0.25 * vel) * np.sin(4.0 * math.pi * freq * t) * np.exp(-t / 0.28)
    trem = 1.0 - (0.12 * np.sin(2.0 * math.pi * trem_hz * t) if trem_hz > 0.1 else 0.0)
    sig = (tine + bark) * trem * perc_env(n, 3.0, dur * 460.0) * (0.65 + 0.35 * vel)
    return butter_filter(peaking_eq(sig, 380.0, 1.3, 2.5), min(3000.0, 1550.0 + 1350.0 * vel), "low", 2)


def inst_kalimba_wood(freq: float, dur: float, vel: float = 0.80, seed: int = 3) -> np.ndarray:
    """Warm hollow coconut/mahogany Kalimba tine with organic thumb transient."""
    n = max(96, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 2.0, dur * 380.0)
        + 0.32 * np.sin(2.0 * math.pi * freq * 2.0 * t) * perc_env(n, 1.4, dur * 190.0)
        + (0.14 + 0.14 * vel) * np.sin(2.0 * math.pi * freq * 3.96 * t) * perc_env(n, 0.8, 24.0)
    )
    thumb = butter_filter(pink_noise(n, seed + int(freq)), (700.0, 2600.0), "band", 2) * perc_env(n, 0.5, 6.0)
    return butter_filter(peaking_eq(tone * 0.78 + thumb * 0.22, 420.0, 1.8, 3.5), 4200.0, "low", 2)


def inst_marimba_xylo(freq: float, dur: float, vel: float = 0.80, bright: float = 0.45, seed: int = 5) -> np.ndarray:
    """Wood bar percussion (warm Marimba when bright < 0.5, snappy Xylophone when bright > 0.7)."""
    n = max(96, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    m_hz = 3.98 if bright < 0.6 else 3.00
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 1.2, dur * (320.0 if bright < 0.6 else 240.0))
        + (0.28 + 0.32 * bright) * np.sin(2.0 * math.pi * freq * m_hz * t) * perc_env(n, 0.6, dur * 120.0)
    )
    mallet = butter_filter(pink_noise(n, seed + int(freq)), (800.0 + 700.0 * bright, 2600.0 + 2800.0 * bright), "band", 2) * perc_env(n, 0.4, 5.5)
    return np.tanh((tone * 0.78 + mallet * (0.16 + 0.14 * bright)) * (0.75 + 0.35 * vel))


def inst_vibraphone_lush(freq: float, dur: float, vel: float = 0.80) -> np.ndarray:
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    motor = 1.0 - 0.22 * (0.5 - 0.5 * np.cos(2.0 * math.pi * 4.8 * t))
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 3.5, dur * 490.0)
        + (0.22 + 0.18 * vel) * np.sin(2.0 * math.pi * freq * 4.0 * t) * perc_env(n, 1.2, 42.0)
    )
    return butter_filter(tone * motor * 0.72 * (0.65 + 0.35 * vel), 4400.0, "low", 2)


def inst_singing_bowl(freq: float, dur: float, vel: float = 0.78) -> np.ndarray:
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    wob = 1.0 + 0.14 * np.sin(2.0 * math.pi * 1.15 * t)
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 22.0, dur * 580.0)
        + 0.34 * wob * np.sin(2.0 * math.pi * freq * 2.0012 * t) * perc_env(n, 28.0, dur * 420.0)
        + 0.14 * np.sin(2.0 * math.pi * freq * 2.756 * t) * perc_env(n, 18.0, dur * 180.0)
    )
    return butter_filter(tone * 0.64 * (0.7 + 0.3 * vel), 1900.0, "low", 2)


def inst_celesta_bell(freq: float, dur: float, vel: float = 0.80, spooky: bool = True) -> np.ndarray:
    n = max(96, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    det = 1.0032 if spooky else 1.0012
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 1.2, dur * 410.0)
        + 0.36 * np.sin(2.0 * math.pi * freq * det * t) * perc_env(n, 1.5, dur * 360.0)
        + 0.32 * np.sin(2.0 * math.pi * freq * 2.002 * t) * perc_env(n, 0.8, dur * 190.0)
        + 0.14 * np.sin(2.0 * math.pi * freq * 3.98 * t) * perc_env(n, 0.6, 38.0)
    )
    return tone * 0.64 * (0.65 + 0.35 * vel)


def inst_glass_harp(freq: float, dur: float, vel: float = 0.80) -> np.ndarray:
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    vib = 1.0 + 0.0018 * np.sin(2.0 * math.pi * 4.8 * t) * np.minimum(1.0, t / 0.18)
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * vib * t) * pad_env(n, min(0.06, dur * 0.22), min(0.28, dur * 0.5))
        + 0.20 * np.sin(2.0 * math.pi * freq * 2.756 * t) * perc_env(n, 12.0, dur * 240.0)
    )
    return butter_filter(tone * 0.62 * (0.65 + 0.35 * vel), 4600.0, "low", 2)


def inst_wah_clav_guitar(freq: float, dur: float, vel: float = 0.85, muted: bool = False, seed: int = 1) -> np.ndarray:
    """Physical Karplus-Strong funk string passed through resonant auto-wah envelope sweep."""
    raw = ks_string(
        freq, dur,
        brightness=0.88 if not muted else 0.35,
        damping=0.985 if not muted else 0.935,
        pluck_pos=0.18,
        body_hz=320.0,
        body_db=2.0,
        vel=vel,
        seed=seed,
    )
    t = np.arange(len(raw), dtype=np.float64) / SAMPLE_RATE
    low_band = butter_filter(raw, 650.0, "low", 2)
    wah_band = butter_filter(raw, (700.0, 2300.0), "band", 2) * 1.20
    w = np.sin(math.pi * np.minimum(1.0, t / max(0.02, min(0.14, dur))))
    return butter_filter(np.tanh(((1.0 - 0.6 * w) * low_band + (0.2 + 1.05 * w) * wah_band) * 1.05), 3800.0, "low", 2)


def inst_upright_bass_ks(freq: float, dur: float, vel: float = 0.85, seed: int = 8) -> np.ndarray:
    string_sig = ks_string(freq, dur, brightness=0.38, damping=0.992, pluck_pos=0.36, body_hz=115.0, body_db=5.5, vel=vel, seed=seed)
    n = len(string_sig)
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    sub = np.sin(2.0 * math.pi * freq * t) * perc_env(n, 3.0, dur * 390.0) * 0.45
    return butter_filter(string_sig * 0.72 + sub, 950.0, "low", 2)


def inst_slap_bass_ks(freq: float, dur: float, vel: float = 0.88, pop: bool = False, seed: int = 25) -> np.ndarray:
    sig = ks_string(freq, dur, brightness=0.86 if pop else 0.72, damping=0.991, pluck_pos=0.14, body_hz=140.0, body_db=4.5, vel=vel, seed=seed)
    n = len(sig)
    slap = butter_filter(pink_noise(n, seed + int(freq)), (1400.0, 5000.0), "band", 2) * perc_env(n, 0.4, 8.0)
    return butter_filter(np.tanh((sig * 0.82 + slap * (0.38 if pop else 0.28)) * 1.25), 3600.0, "low", 2)


def inst_808_glide(f0: float, f1: float, dur: float, vel: float = 0.90) -> np.ndarray:
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    punch = 1.0 + 1.35 * np.exp(-t / 0.016)
    u = np.linspace(0.0, 1.0, n)
    glide = (f0 + (f1 - f0) * (u ** 1.4)) * punch
    ph = 2.0 * math.pi * np.cumsum(glide) / SAMPLE_RATE
    sig = (np.sin(ph) + 0.30 * np.sin(2.0 * ph)) * perc_env(n, 2.0, dur * 520.0) * vel
    return butter_filter(np.tanh(sig * 1.45), 420.0, "low", 2)


def inst_tuba_warm(freq: float, dur: float, vel: float = 0.85) -> np.ndarray:
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f_inst = freq * (1.0 + 0.015 * np.exp(-t / 0.025))
    ph = 2.0 * math.pi * np.cumsum(f_inst) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    for k, amp in ((1, 1.0), (2, 0.65), (3, 0.42), (4, 0.22), (5, 0.10)):
        out += amp * np.sin(k * ph)
    return butter_filter(out * pad_env(n, 0.016, min(0.06, dur * 0.35)) * 0.65 * vel, 720.0, "low", 2)


def inst_chiptune_pulse(freq: float, dur: float, duty: float = 0.25, vel: float = 0.80) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    for k in range(1, 10):
        fk = freq * k
        if fk >= 4600.0:
            break
        out += (math.sin(k * math.pi * duty) / (k * math.pi)) * np.sin(2.0 * math.pi * fk * t)
    return butter_filter(out * pad_env(n, 0.002, min(0.03, dur * 0.25)) * (1.15 * vel), 4200.0, "low", 2)


def inst_chiptune_arp(notes: List[str], dur: float, vel: float = 0.72) -> np.ndarray:
    """Classic NES/C64 rapid 50Hz-stepped 3-note chord arpeggio!"""
    n = max(96, int(round(dur * SAMPLE_RATE)))
    step_smp = max(1, int(round(SAMPLE_RATE / 48.0)))
    freqs = np.empty(n, dtype=np.float64)
    hz_list = [note_hz(nm) for nm in notes]
    for idx_b, pos in enumerate(range(0, n, step_smp)):
        freqs[pos : min(n, pos + step_smp)] = hz_list[idx_b % len(hz_list)]
    ph = 2.0 * math.pi * np.cumsum(freqs) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    for k in (1, 2, 3, 4, 5):
        coef = math.sin(k * math.pi * 0.25) / (k * math.pi)
        out += coef * np.sin(k * ph)
    return butter_filter(out * pad_env(n, 0.004, min(0.08, dur * 0.3)) * (0.9 * vel), 4200.0, "low", 2)


def inst_chiptune_tri(freq: float, dur: float, vel: float = 0.85) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    for k in (1, 3, 5, 7):
        if freq * k < 3500.0:
            sign = 1.0 if ((k - 1) // 2) % 2 == 0 else -1.0
            out += sign / (k * k) * np.sin(2.0 * math.pi * freq * k * t)
    return out * perc_env(n, 2.0, dur * 380.0) * (0.9 * vel)


# =============================================================================
# ROLLED CHORDS & CONTINUOUS LEGATO PHRASE ENGINE
# =============================================================================

def render_rolled_chord(
    canvas_lr: np.ndarray,
    chord_notes: List[str],
    t_start: float,
    dur: float,
    voice_fn: Callable[[float, float, float, int], np.ndarray],
    roll_ms: float = 24.0,
    gain: float = 0.34,
    vel: float = 0.78,
    pan_center: float = 0.0,
    pan_spread: float = 0.36,
    seed: int = 1,
) -> None:
    """Human-strummed / rolled chord where each finger lands staggered & gently panned."""
    m = max(1, len(chord_notes))
    rng = np.random.default_rng(seed)
    for i, nm in enumerate(chord_notes):
        t_jit = rng.uniform(-0.003, 0.004)
        v_note = vel * (0.86 + 0.14 * (i / max(1, m - 1))) * rng.uniform(0.92, 1.06)
        pan_i = pan_center + pan_spread * ((i / max(1, m - 1)) - 0.5) * 2.0 if m > 1 else pan_center
        clip = voice_fn(note_hz(nm), dur, min(1.0, v_note), seed + i * 7)
        mix_at_stereo(canvas_lr, clip, t_start + i * (roll_ms * 0.001) + t_jit, gain=gain / math.sqrt(m), pan=pan_i)


def render_legato_phrase(
    canvas_lr: np.ndarray,
    events: List[Tuple[float, float, Optional[str], float]],
    voice_type: str,
    gain: float = 0.32,
    pan: float = 0.0,
    seed: int = 1,
) -> None:
    """
    Continuous expressive melody renderer across an entire 8-bar loop:
    - Real portamento pitch slides between connected notes
    - Natural delayed vibrato blooming after 110ms inside held notes
    - Breathing rests cleanly separated (note=None skips synthesis)
    """
    n_tot = len(canvas_lr)
    freqs = np.zeros(n_tot, dtype=np.float64)
    amp = np.zeros(n_tot, dtype=np.float64)
    vib_depth_arr = np.zeros(n_tot, dtype=np.float64)

    prev_end_s = -999.0
    prev_hz = 0.0
    slide_sec = 0.070 if voice_type in ("slide_whistle", "hiphop_flute") else 0.045

    for start_s, dur_s, note, vel in events:
        if note is None or dur_s <= 0.01:
            continue
        s0 = max(0, int(round(start_s * SAMPLE_RATE)))
        s1 = min(n_tot, int(round((start_s + dur_s) * SAMPLE_RATE)))
        ln = s1 - s0
        if ln <= 16:
            continue
        target_hz = note_hz(note)
        f_seg = np.full(ln, target_hz, dtype=np.float64)

        # Portamento glide when connected closely to previous note
        if prev_hz > 0.0 and (start_s - prev_end_s) < 0.09:
            sl_n = min(ln // 2, int(round(slide_sec * SAMPLE_RATE)))
            if sl_n > 4:
                u = np.linspace(0.0, 1.0, sl_n)
                f_seg[:sl_n] = prev_hz + (target_hz - prev_hz) * 0.5 * (1.0 - np.cos(math.pi * u))

        freqs[s0:s1] = f_seg
        t_local = np.arange(ln, dtype=np.float64) / SAMPLE_RATE
        vib_max = {
            "dizi": 0.0055, "ocarina": 0.0038, "strings": 0.0050, "epic_brass": 0.0028,
            "funk_horn": 0.0030, "bassoon": 0.0020, "organ": 0.0032, "slide_whistle": 0.0040,
            "hiphop_flute": 0.0045, "aurora_choir": 0.0042, "chiptune_lead": 0.0048,
            "dan_bau": 0.0062, "theremin": 0.0145,
        }.get(voice_type, 0.0035)
        vib_depth_arr[s0:s1] = vib_max * np.clip((t_local - 0.11) / 0.16, 0.0, 1.0)

        att_s = 0.018 if voice_type in ("chiptune_lead", "funk_horn", "bassoon") else min(0.085, dur_s * 0.25)
        rel_s = min(0.14, dur_s * 0.30)
        amp[s0:s1] = np.maximum(amp[s0:s1], vel * pad_env(ln, att_s, rel_s))
        prev_end_s = start_s + dur_s
        prev_hz = target_hz

    nz = freqs > 1.0
    if not np.any(nz):
        return
    # Fill gaps cleanly with nearest freq so cumsum phase never jumps wildly
    t_all = np.arange(n_tot, dtype=np.float64) / SAMPLE_RATE
    vib_hz = 5.4 if voice_type == "theremin" else (4.3 if voice_type == "aurora_choir" else 5.2)
    f_mod = freqs * (1.0 + vib_depth_arr * np.sin(2.0 * math.pi * vib_hz * t_all))
    ph = 2.0 * math.pi * np.cumsum(f_mod) / SAMPLE_RATE

    if voice_type in ("dizi", "ocarina", "hiphop_flute"):
        raw = np.sin(ph) + 0.28 * np.sin(2.0 * ph) + 0.09 * np.sin(3.0 * ph)
        breath = butter_filter(pink_noise(n_tot, seed + 17), (500.0, 3600.0), "band", 2)
        b_amt = 0.14 if voice_type != "ocarina" else 0.05
        out = (raw * 0.78 + breath * b_amt) * amp
        out = butter_filter(out, 4200.0, "low", 2)
    elif voice_type == "dan_bau":
        raw = 0.90 * np.sin(ph) + 0.28 * np.sin(2.0 * ph) + 0.08 * np.sin(3.0 * ph)
        out = butter_filter(peaking_eq(raw, 540.0, 1.5, 2.8), 2700.0, "low", 2) * amp
    elif voice_type == "theremin":
        raw = 0.92 * np.sin(ph) + 0.16 * np.sin(2.0 * ph) + 0.04 * np.sin(3.0 * ph)
        out = butter_filter(raw, 2600.0, "low", 2) * amp
    elif voice_type in ("strings", "aurora_choir"):
        ph2 = 2.0 * math.pi * np.cumsum(f_mod * 1.0032) / SAMPLE_RATE
        ph3 = 2.0 * math.pi * np.cumsum(f_mod * 0.9968) / SAMPLE_RATE
        raw = (
            (np.sin(ph) + np.sin(ph2) + np.sin(ph3)) * 0.42
            + (0.35 if voice_type == "strings" else 0.18) * np.sin(2.0 * ph)
            + (0.18 if voice_type == "strings" else 0.08) * np.sin(3.0 * ph)
        )
        out = butter_filter(raw * amp, 3400.0 if voice_type == "strings" else 2800.0, "low", 2)
    elif voice_type in ("epic_brass", "funk_horn"):
        raw = np.zeros(n_tot, dtype=np.float64)
        for k, a in ((1, 0.75), (2, 0.55), (3, 0.42), (4, 0.28), (5, 0.16)):
            raw += a * np.sin(k * ph)
        cut = 3200.0 if voice_type == "epic_brass" else 3000.0
        out = butter_filter(np.tanh(raw * amp * 1.05), cut, "low", 2)
    elif voice_type == "bassoon":
        raw = 0.70 * np.sin(ph) + 0.85 * np.sin(2.0 * ph) + 0.62 * np.sin(3.0 * ph) + 0.35 * np.sin(4.0 * ph)
        out = butter_filter(peaking_eq(peaking_eq(raw * 0.45, 520.0, 2.2, 5.5), 1180.0, 2.4, 4.5), 2900.0, "low", 2) * amp
    elif voice_type == "organ":
        raw = 0.55 * np.sin(0.5 * ph) + 0.85 * np.sin(ph) + 0.45 * np.sin(2.0 * ph) + 0.25 * np.sin(3.0 * ph)
        out = butter_filter(raw * 0.55, 3000.0, "low", 2) * amp
    elif voice_type == "slide_whistle":
        raw = np.sin(ph) + 0.22 * np.sin(2.0 * ph)
        air = butter_filter(pink_noise(n_tot, seed + 23), (800.0, 3800.0), "band", 2) * 0.08
        out = (raw * 0.82 + air) * amp
    elif voice_type == "chiptune_lead":
        raw = (math.sin(0.25 * math.pi) / math.pi) * np.sin(ph) + (math.sin(0.5 * math.pi) / (2 * math.pi)) * np.sin(2 * ph) + (math.sin(0.75 * math.pi) / (3 * math.pi)) * np.sin(3 * ph)
        out = butter_filter(raw * 2.1 * amp, 4200.0, "low", 2)
    else:
        out = np.sin(ph) * amp

    mix_at_stereo(canvas_lr, out, 0.0, gain=gain, pan=pan)


# =============================================================================
# DRUMS, PERCUSSION & GENRE FOLEY
# =============================================================================

def drum_kick(style: str = "warm", dur: float = 0.26) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    if style == "hiphop":
        body = sweep_sine(t, 165.0, 42.0) * perc_env(n, 1.5, 195.0)
        click = butter_filter(pink_noise(n, 11), (600.0, 3200.0), "band", 2) * perc_env(n, 0.4, 6.0)
        return butter_filter(np.tanh((body * 0.92 + click * 0.26) * 1.35), 4200.0, "low", 2)
    if style == "disco":
        body = sweep_sine(t, 148.0, 48.0) * perc_env(n, 1.2, 130.0)
        click = butter_filter(pink_noise(n, 12), (800.0, 3800.0), "band", 2) * perc_env(n, 0.3, 5.0)
        return np.tanh((body * 0.88 + click * 0.22) * 1.25)
    if style == "taiko":
        body = sweep_sine(t, 132.0, 40.0) * perc_env(n, 3.0, 220.0)
        skin = butter_filter(pink_noise(n, 13), (120.0, 780.0), "band", 2) * perc_env(n, 1.5, 32.0)
        return np.tanh((body * 0.90 + skin * 0.38) * 1.3)
    if style == "lofi":
        body = sweep_sine(t, 108.0, 45.0) * perc_env(n, 2.5, 135.0)
        return butter_filter(body * 0.85, 240.0, "low", 2)
    body = sweep_sine(t, 125.0, 50.0) * perc_env(n, 2.0, 120.0)
    return butter_filter(body * 0.85, 650.0, "low", 2)


def drum_snare(style: str = "tight", seed: int = 21) -> np.ndarray:
    n = int(round((0.18 if style in ("hiphop", "disco") else 0.14) * SAMPLE_RATE))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    if style == "brush":
        sw = butter_filter(pink_noise(n, seed), (1800.0, 7200.0), "band", 2) * perc_env(n, 14.0, 42.0)
        return sw * 0.55
    if style == "rim":
        wood = np.sin(2.0 * math.pi * 880.0 * t) * perc_env(n, 0.5, 16.0) + 0.45 * np.sin(2.0 * math.pi * 1420.0 * t) * perc_env(n, 0.4, 9.0)
        return butter_filter(wood, 3400.0, "low", 2) * 0.85
    body = sweep_sine(t, 235.0, 178.0) * perc_env(n, 0.8, 36.0)
    clap = np.zeros(n, dtype=np.float64)
    offsets = (0.0, 0.009, 0.020) if style == "hiphop" else (0.0,)
    for i, off in enumerate(offsets):
        d = int(round(off * SAMPLE_RATE))
        ln = max(32, n - d)
        clap[d:] += butter_filter(pink_noise(ln, seed + i), (1100.0, 6200.0), "band", 2) * perc_env(ln, 0.5, 28.0 if style != "hiphop" or i < 2 else 55.0) * (0.45 if i < 2 and len(offsets) > 1 else 0.78)
    return np.tanh((body * 0.52 + clap * 0.68) * 1.2)


def drum_hat(open_hat: bool = False, lofi: bool = False, seed: int = 5) -> np.ndarray:
    dur = 0.22 if open_hat else 0.065
    n = int(round(dur * SAMPLE_RATE))
    band = (2400.0, 5800.0) if lofi else (4800.0, 10800.0)
    ns = butter_filter(pink_noise(n, seed), band, "band", 2)
    return ns * perc_env(n, 1.0, 68.0 if open_hat else 18.0)


def drum_conga(high: bool = True, seed: int = 33) -> np.ndarray:
    n = int(round(0.16 * SAMPLE_RATE))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f0, f1 = (360.0, 265.0) if high else (240.0, 175.0)
    body = sweep_sine(t, f0, f1) * perc_env(n, 1.5, 62.0)
    slap = butter_filter(pink_noise(n, seed), (700.0, 2600.0), "band", 2) * perc_env(n, 0.8, 12.0)
    return np.tanh((body * 0.82 + slap * 0.26) * 1.2)


def fx_vinyl_scratch(dur: float = 0.20, up: bool = True, seed: int = 17) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    u = np.linspace(0.0, 1.0, n)
    knots = [310.0, 1420.0, 490.0, 1720.0] if up else [1560.0, 250.0, 920.0, 175.0]
    f_curve = np.interp(u, [0.0, 0.34, 0.66, 1.0], knots)
    ph = 2.0 * math.pi * np.cumsum(f_curve) / SAMPLE_RATE
    tone = np.zeros(n, dtype=np.float64)
    for k in range(1, 7):
        tone += (0.68 ** (k - 1)) * np.sin(k * ph)
    crackle = butter_filter(pink_noise(n, seed), (950.0, 4900.0), "band", 2)
    return butter_filter(np.tanh((tone * 0.52 + crackle * 0.32) * pad_env(n, 0.006, 0.022) * 1.28), 5200.0, "low", 2)


def fx_rubber_boing(base_hz: float = 215.0, dur: float = 0.28) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    u = np.linspace(0.0, 1.0, n)
    glide = base_hz * (0.70 + 0.78 * (1.0 - np.exp(-3.4 * u)))
    wob = 1.0 + 0.24 * np.exp(-t / 0.11) * np.sin(2.0 * math.pi * 16.5 * t)
    ph = 2.0 * math.pi * np.cumsum(glide * wob) / SAMPLE_RATE
    return np.tanh((np.sin(ph) + 0.32 * np.sin(ph * 2.65)) * perc_env(n, 2.0, dur * 460.0) * 1.15)


def fx_slide_whistle(f0: float, f1: float, dur: float = 0.24, seed: int = 29) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    u = np.linspace(0.0, 1.0, n)
    glide = f0 + (f1 - f0) * 0.5 * (1.0 - np.cos(math.pi * u))
    ph = 2.0 * math.pi * np.cumsum(glide) / SAMPLE_RATE
    tone = np.sin(ph) + 0.20 * np.sin(2.0 * ph)
    air = butter_filter(pink_noise(n, seed), (750.0, 3800.0), "band", 2) * 0.08
    return (tone * 0.80 + air) * pad_env(n, min(0.015, dur * 0.2), min(0.03, dur * 0.25))


def fx_quack_honk(freq: float = 340.0, dur: float = 0.18) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    u = np.linspace(0.0, 1.0, n)
    f_curve = freq * (1.06 - 0.13 * u)
    ph = 2.0 * math.pi * np.cumsum(f_curve) / SAMPLE_RATE
    buzz = np.zeros(n, dtype=np.float64)
    for k in range(1, 9):
        buzz += (1.0 / (k ** 0.7)) * np.sin(k * ph)
    buzz = peaking_eq(peaking_eq(buzz * 0.34, 840.0, 3.0, 9.5), 1820.0, 3.5, 7.5)
    return butter_filter(np.tanh(buzz * pad_env(n, 0.012, 0.035) * 1.08), 4000.0, "low", 2)


def fx_finger_snap(seed: int = 19) -> np.ndarray:
    n = max(64, int(round(0.045 * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    body = np.sin(2.0 * math.pi * 2320.0 * t) * perc_env(n, 0.4, 8.0)
    snap = butter_filter(pink_noise(n, seed), (1600.0, 4400.0), "band", 2) * perc_env(n, 0.3, 12.0)
    d2 = int(round(0.007 * SAMPLE_RATE))
    if d2 < n:
        snap[d2:] += butter_filter(pink_noise(n - d2, seed + 1), (1800.0, 5200.0), "band", 2) * perc_env(n - d2, 0.3, 9.0) * 0.62
    return np.tanh((body * 0.36 + snap * 0.85) * 1.2)


def fx_water_bubble(f0: float, f1: float, dur: float = 0.13, seed: int = 7) -> np.ndarray:
    n = max(64, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    drop = sweep_sine(t, f0, f1) * perc_env(n, 1.5, dur * 330.0)
    splash = butter_filter(pink_noise(n, seed), (650.0, 3000.0), "band", 2) * perc_env(n, 3.0, dur * 260.0)
    return drop * 0.72 + splash * 0.30


def fx_tet_firecracker(dur: float = 0.52, pops: int = 7, seed: int = 41) -> np.ndarray:
    """Warm celebratory paper-cracker snaps + soft festive red-drum thump (no harsh static)."""
    n = max(256, int(round(dur * SAMPLE_RATE)))
    out = np.zeros(n, dtype=np.float64)
    rng = np.random.default_rng(seed)
    step = (dur * 0.72) / max(1, pops)
    for i in range(pops):
        t_pop = i * step + rng.uniform(-0.008, 0.008)
        ln = int(round(0.045 * SAMPLE_RATE))
        pop_n = butter_filter(pink_noise(ln, seed + i * 3), (1100.0, 4400.0), "band", 2) * perc_env(ln, 0.3, 8.0)
        snap = np.sin(2.0 * math.pi * rng.uniform(460.0, 720.0) * (np.arange(ln) / SAMPLE_RATE)) * perc_env(ln, 0.2, 6.5)
        mix_at(out, np.tanh((pop_n * 0.78 + snap * 0.42) * 1.05), max(0.0, t_pop), gain=0.56)
    # Warm red-drum celebration thump at end
    ln_b = int(round(0.22 * SAMPLE_RATE))
    t_b = np.arange(ln_b, dtype=np.float64) / SAMPLE_RATE
    boom = (
        sweep_sine(t_b, 128.0, 46.0) * perc_env(ln_b, 1.8, 95.0)
        + butter_filter(pink_noise(ln_b, seed + 99), (700.0, 3200.0), "band", 2) * perc_env(ln_b, 0.8, 36.0) * 0.36
    )
    mix_at(out, np.tanh(boom * 1.08), max(0.0, dur - 0.22), gain=0.78)
    return butter_filter(out, 5200.0, "low", 2)


def drum_lion_cymbal(vel: float = 0.80, seed: int = 43) -> np.ndarray:
    """Warm opera brass chime / soft gong shimmer (smooth attack, no clipping)."""
    n = int(round(0.24 * SAMPLE_RATE))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    noise = butter_filter(pink_noise(n, seed), (1900.0, 5200.0), "band", 2) * perc_env(n, 2.2, 72.0)
    rings = np.zeros(n, dtype=np.float64)
    for f_ring, g_r in ((1480.0, 0.28), (2240.0, 0.22), (3180.0, 0.14), (4120.0, 0.07)):
        rings += g_r * np.sin(2.0 * math.pi * f_ring * t) * perc_env(n, 1.5, 65.0)
    return butter_filter((noise * 0.56 + rings * 0.48) * vel, 5400.0, "low", 2)


def fx_sleigh_bells(dur: float = 0.12, vel: float = 0.72, seed: int = 51) -> np.ndarray:
    """Velvet silver sleigh bells with smooth onset and pleasant warm shimmer."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    rng = np.random.default_rng(seed)
    for bf in (2180.0, 2640.0, 3210.0, 3890.0, 4680.0):
        f_jit = bf * rng.uniform(0.985, 1.015)
        out += np.sin(2.0 * math.pi * f_jit * t) * perc_env(n, 3.0, dur * 310.0)
    shk = butter_filter(pink_noise(n, seed + 2), (2800.0, 5600.0), "band", 2) * perc_env(n, 3.5, dur * 240.0)
    sig = (out * 0.22 + shk * 0.22) * vel
    return butter_filter(peaking_eq(sig, 3600.0, 1.3, -2.5), 5800.0, "low", 2)


def inst_glockenspiel_noel(freq: float, dur: float, vel: float = 0.80) -> np.ndarray:
    """Warm holiday music-box celesta / felt glockenspiel (crystalline yet gentle on ears)."""
    n = max(96, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    tone = (
        1.00 * np.sin(2.0 * math.pi * freq * t) * perc_env(n, 2.0, dur * 440.0)
        + 0.24 * np.sin(2.0 * math.pi * freq * 2.001 * t) * perc_env(n, 1.8, dur * 240.0)
    )
    if freq * 2.756 < 5200.0:
        tone += 0.11 * np.sin(2.0 * math.pi * freq * 2.756 * t) * perc_env(n, 1.2, min(dur * 130.0, 75.0))
    mallet = butter_filter(pink_noise(n, 100 + int(freq)), (900.0, 2600.0), "band", 2) * perc_env(n, 0.8, 6.0)
    sig = (tone * 0.68 + mallet * 0.06) * (0.68 + 0.32 * vel)
    return butter_filter(peaking_eq(sig, 480.0, 1.4, 2.5), 5200.0, "low", 2)


def inst_tubular_bell(freq: float, dur: float, vel: float = 0.78) -> np.ndarray:
    """Warm resonant cathedral tubular holiday church chimes."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    out = np.zeros(n, dtype=np.float64)
    for m, a, ds in ((0.5, 0.44, 0.92), (1.0, 1.0, 1.0), (1.5, 0.34, 0.72), (2.0, 0.38, 0.58), (2.76, 0.10, 0.32)):
        if freq * m < SAMPLE_RATE * 0.42:
            out += a * np.sin(2.0 * math.pi * freq * m * t) * perc_env(n, 3.0, dur * 520.0 * ds)
    sig = out * 0.54 * (0.65 + 0.35 * vel)
    return butter_filter(peaking_eq(sig, 320.0, 1.4, 2.0), 3800.0, "low", 2)


def fx_spooky_theremin(f0: float, f1: float, dur: float = 0.34, vel: float = 0.76) -> np.ndarray:
    """Silky cartoon-ghost whistle glide for playful Halloween charm."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    u = np.linspace(0.0, 1.0, n)
    glide = f0 + (f1 - f0) * 0.5 * (1.0 - np.cos(math.pi * u))
    vib = 1.0 + 0.014 * np.sin(2.0 * math.pi * 5.2 * t) * np.minimum(1.0, t / 0.07)
    ph = 2.0 * math.pi * np.cumsum(glide * vib) / SAMPLE_RATE
    out = (0.92 * np.sin(ph) + 0.14 * np.sin(2.0 * ph) + 0.03 * np.sin(3.0 * ph)) * pad_env(n, min(0.04, dur * 0.22), min(0.09, dur * 0.32))
    return butter_filter(out * vel * 0.72, 2600.0, "low", 2)


def fx_skeleton_rattle(dur: float = 0.16, seed: int = 61) -> np.ndarray:
    """Clean 3-tap hollow wooden marimba-bone click."""
    n = max(128, int(round(dur * SAMPLE_RATE)))
    out = np.zeros(n, dtype=np.float64)
    rng = np.random.default_rng(seed)
    for i in range(3):
        f_clack = rng.uniform(580.0, 1280.0)
        ln = int(round(0.040 * SAMPLE_RATE))
        t_c = np.arange(ln, dtype=np.float64) / SAMPLE_RATE
        bone = (np.sin(2.0 * math.pi * f_clack * t_c) + 0.30 * np.sin(2.0 * math.pi * f_clack * 2.45 * t_c)) * perc_env(ln, 0.7, 11.0)
        tap = butter_filter(pink_noise(ln, seed + i), (900.0, 2600.0), "band", 2) * perc_env(ln, 0.5, 6.0)
        mix_at(out, (bone * 0.78 + tap * 0.18), i * 0.038 + rng.uniform(-0.003, 0.003), gain=0.72 * (0.90 ** i))
    return butter_filter(out, 3600.0, "low", 2)


def fx_cauldron_bubble(dur: float = 0.15, seed: int = 71) -> np.ndarray:
    """Smooth warm witch-cauldron potion bloop."""
    n = max(96, int(round(dur * SAMPLE_RATE)))
    out = np.zeros(n, dtype=np.float64)
    ln1 = int(round(0.072 * SAMPLE_RATE))
    t1 = np.arange(ln1, dtype=np.float64) / SAMPLE_RATE
    b1 = sweep_sine(t1, 220.0, 540.0) * perc_env(ln1, 2.0, 22.0)
    b2 = sweep_sine(t1, 310.0, 720.0) * perc_env(ln1, 2.0, 22.0)
    mix_at(out, b1, 0.0, gain=0.68)
    mix_at(out, b2, 0.052, gain=0.78)
    mist = butter_filter(pink_noise(n, seed), (500.0, 1700.0), "band", 2) * perc_env(n, 3.0, 40.0)
    return butter_filter(out + mist * 0.09, 2400.0, "low", 2)


def fx_owl_hoot(dur: float = 0.46) -> np.ndarray:
    """Velvety nocturnal forest owl double 'hoo... hoooo!'."""
    n = max(256, int(round(dur * SAMPLE_RATE)))
    out = np.zeros(n, dtype=np.float64)
    for t0, ln_s, f0, f1 in ((0.00, 0.13, 460.0, 430.0), (0.18, 0.26, 445.0, 355.0)):
        ln = int(round(ln_s * SAMPLE_RATE))
        t = np.arange(ln, dtype=np.float64) / SAMPLE_RATE
        f_cur = f0 + (f1 - f0) * (t / max(0.01, ln_s)) ** 1.6
        ph = 2.0 * math.pi * np.cumsum(f_cur) / SAMPLE_RATE
        hoot = (np.sin(ph) + 0.08 * np.sin(2.0 * ph)) * pad_env(ln, 0.032, ln_s * 0.45)
        mix_at(out, hoot, t0, gain=0.72)
    return butter_filter(out, 1500.0, "low", 2)


# =============================================================================
# 14 BESPOKE HAND-COMPOSED MUSICAL SCORES
# =============================================================================

@dataclass(frozen=True)
class PackProfile:
    pack_id: str
    title: str
    key_name: str
    menu_bpm: float
    menu_bars: int
    beats_per_bar: int
    game_bpm: float
    game_bars: int
    lose_sec: float
    scale_notes: Tuple[str, ...]
    low_scale: Tuple[str, ...]
    chords_8bar: Tuple[Tuple[str, ...], ...]
    game_chords_8bar: Tuple[Tuple[str, ...], ...]
    # Menu score: list of (bar_idx, beat_off, note, dur_beats, vel)
    menu_motif: Tuple[Tuple[int, float, str, float, float], ...]
    # Menu singing lead phrases: list of (bar_idx, beat_off, note, dur_beats, vel)
    menu_lead: Tuple[Tuple[int, float, str, float, float], ...]
    menu_lead_voice: str
    # Game Flow melody: list of (bar_idx, beat_off, note, dur_beats, vel)
    game_melody: Tuple[Tuple[int, float, str, float, float], ...]
    # Game Climax counter-hook: list of (bar_idx, beat_off, note, dur_beats, vel)
    climax_lead: Tuple[Tuple[int, float, str, float, float], ...]
    climax_voice: str
    groove_style: str   # "festival", "lofi", "waltz", "aurora", "healing", "bossa", "ballad", "jazz", "epic", "chiptune", "hiphop", "comedy", "caper", "disco"
    sfx_family: str     # "festival", "lofi", "spooky", "aurora", "healing", "tropical", "piano", "jazz", "epic", "chiptune", "hiphop", "comedy", "witty", "funk"
    base_freq_hz: float
    swing: float = 0.0
    humanize_ms: float = 9.0
    reverb_wet: float = 0.24
    reverb_room: float = 0.74
    rain_bed: float = 0.0
    vinyl: float = 0.0
    sidechain: float = 0.0
    description: str = ""


def _make_standard_8bar_events(
    pat_per_bar: List[List[Tuple[float, str, float, float]]],
) -> Tuple[Tuple[int, float, str, float, float], ...]:
    out = []
    for b, events in enumerate(pat_per_bar):
        for off, nm, dur, vel in events:
            out.append((b, off, nm, dur, vel))
    return tuple(out)


def _shift_note_oct(note: str, delta: int) -> str:
    return f"{note[:-1]}{int(note[-1]) + delta}"


def _shift_events_oct(
    events: Tuple[Tuple[int, float, str, float, float], ...],
    delta: int,
) -> Tuple[Tuple[int, float, str, float, float], ...]:
    return tuple((b, off, _shift_note_oct(nm, delta), dur, vel) for (b, off, nm, dur, vel) in events)


PACKS: List[PackProfile] = [
    # 1. LUNAR FESTIVAL — Joyful Eastern Spring Courtyard (G Maj Pentatonic)
    PackProfile(
        pack_id="lunar_festival",
        title="Lunar Lantern Festival",
        key_name="G Major Pentatonic",
        menu_bpm=86.0, menu_bars=8, beats_per_bar=4,
        game_bpm=112.0, game_bars=8, lose_sec=10.0,
        scale_notes=("G4", "A4", "B4", "D5", "E5", "G5", "A5", "B5"),
        low_scale=("G2", "A2", "B2", "D3", "E3", "G3"),
        chords_8bar=(
            ("G3", "D4", "B4"), ("D3", "A3", "F#4"), ("E3", "B3", "G4"), ("B2", "F#3", "D4"),
            ("C3", "G3", "E4"), ("G3", "D4", "B4"), ("A2", "E3", "C4"), ("D3", "A3", "E4"),
        ),
        game_chords_8bar=(
            ("G3", "B3", "D4"), ("D3", "A3", "D4"), ("E3", "G3", "B3"), ("B2", "F#3", "D4"),
            ("C3", "E3", "G4"), ("G3", "B3", "D4"), ("A2", "E3", "A3"), ("D3", "A3", "E4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "G4", 1.2, 0.78), (1.0, "B4", 1.0, 0.68), (2.0, "D5", 1.4, 0.85), (3.5, "E5", 0.9, 0.72)],
            [(0.0, "D5", 1.6, 0.80), (1.5, "B4", 1.0, 0.66), (2.5, "A4", 1.5, 0.74)],
            [(0.0, "E4", 1.1, 0.76), (1.0, "G4", 1.1, 0.72), (2.0, "B4", 1.5, 0.84), (3.5, "D5", 0.9, 0.75)],
            [(0.0, "B4", 1.8, 0.78), (2.0, "A4", 1.2, 0.68), (3.0, "G4", 1.2, 0.65)],
            [(0.0, "C4", 1.1, 0.80), (1.0, "E4", 1.0, 0.74), (2.0, "G4", 1.2, 0.82), (3.0, "A4", 1.1, 0.78)],
            [(0.0, "B4", 1.4, 0.86), (1.5, "D5", 1.2, 0.82), (3.0, "G5", 1.6, 0.88)],
            [(0.0, "E5", 1.1, 0.80), (1.0, "D5", 1.0, 0.74), (2.0, "B4", 1.1, 0.72), (3.0, "A4", 1.2, 0.68)],
            [(0.0, "G4", 2.2, 0.84), (2.5, "D4", 1.0, 0.62), (3.5, "A4", 0.8, 0.70)],
        ]),
        menu_lead=(
            (1, 0.0, "G5", 1.5, 0.78), (1, 1.5, "E5", 1.0, 0.72), (1, 2.5, "D5", 1.8, 0.80),
            (3, 0.5, "B4", 1.2, 0.70), (3, 1.75, "D5", 1.5, 0.78),
            (5, 0.0, "A5", 1.4, 0.82), (5, 1.5, "G5", 1.2, 0.76), (5, 2.75, "E5", 1.4, 0.74),
            (7, 0.0, "D5", 1.8, 0.75), (7, 2.0, "G5", 2.0, 0.82),
        ),
        menu_lead_voice="dizi",
        game_melody=_make_standard_8bar_events([
            [(0.0, "D5", 0.8, 0.86), (0.5, "E5", 0.7, 0.72), (1.0, "G5", 0.9, 0.88), (2.0, "D5", 0.8, 0.76), (2.5, "B4", 0.7, 0.70), (3.0, "A4", 0.9, 0.74)],
            [(0.0, "G4", 1.0, 0.82), (1.0, "A4", 0.7, 0.70), (1.5, "B4", 0.8, 0.78), (2.5, "D5", 1.2, 0.84)],
            [(0.0, "E5", 0.8, 0.84), (0.5, "G5", 0.7, 0.76), (1.0, "A5", 0.9, 0.90), (2.0, "G5", 0.8, 0.78), (3.0, "E5", 0.9, 0.75)],
            [(0.0, "D5", 1.2, 0.82), (1.5, "B4", 0.8, 0.72), (2.5, "A4", 0.8, 0.70), (3.5, "B4", 0.7, 0.76)],
            [(0.0, "E5", 0.8, 0.84), (1.0, "D5", 0.7, 0.74), (1.5, "C5", 0.8, 0.76), (2.5, "E5", 0.9, 0.82), (3.5, "G5", 0.8, 0.85)],
            [(0.0, "G5", 1.0, 0.90), (1.0, "E5", 0.7, 0.75), (1.5, "D5", 0.8, 0.78), (2.5, "B4", 1.1, 0.76)],
            [(0.0, "A4", 0.8, 0.78), (0.5, "B4", 0.7, 0.72), (1.0, "D5", 0.8, 0.80), (2.0, "E5", 0.9, 0.84), (3.0, "D5", 0.9, 0.76)],
            [(0.0, "B4", 0.9, 0.80), (1.0, "A4", 0.8, 0.72), (2.0, "G4", 1.5, 0.86), (3.5, "D5", 0.7, 0.72)],
        ]),
        climax_lead=(
            (0, 0.0, "G5", 1.4, 0.82), (0, 1.5, "A5", 1.0, 0.80), (0, 2.5, "B5", 1.4, 0.88),
            (2, 0.0, "A5", 1.2, 0.82), (2, 1.5, "G5", 1.2, 0.78), (2, 3.0, "E5", 1.0, 0.74),
            (4, 0.0, "D5", 1.2, 0.78), (4, 1.5, "E5", 1.2, 0.82), (4, 3.0, "G5", 1.2, 0.85),
            (6, 0.0, "A5", 1.4, 0.88), (6, 1.5, "G5", 1.0, 0.82), (6, 2.5, "E5", 1.3, 0.78),
        ),
        climax_voice="dizi", groove_style="festival", sfx_family="festival",
        base_freq_hz=note_hz("G4"), swing=0.0, humanize_ms=8.0, reverb_wet=0.24, reverb_room=0.72, rain_bed=0.03,
        description="Joyful lantern festival courtyard: Pipa & Dan Tranh Karplus-Strong plucks, Sáo Trúc legato & lion drum.",
    ),

    # 2. LO-FI RAIN GARDEN — Warm J Dilla Lo-Fi Hip-Hop Study Beat (F Maj9 / Dm9)
    PackProfile(
        pack_id="lofi_rain_garden",
        title="Lo-Fi Rain Garden",
        key_name="F Major 9 / D Minor 9",
        menu_bpm=70.0, menu_bars=8, beats_per_bar=4,
        game_bpm=82.0, game_bars=8, lose_sec=12.0,
        scale_notes=("F4", "G4", "A4", "C5", "D5", "E5", "G5", "A5"),
        low_scale=("F2", "G2", "A2", "C3", "D3", "F3"),
        chords_8bar=(
            ("F3", "A3", "C4", "E4", "G4"), ("D3", "F3", "A3", "C4", "E4"),
            ("Bb3", "D4", "F4", "A4"), ("C3", "G3", "Bb3", "E4"),
            ("F3", "A3", "C4", "E4", "G4"), ("A2", "E3", "G3", "C4", "E4"),
            ("G2", "D3", "F3", "A3", "C4"), ("C3", "G3", "Bb3", "D4", "E4"),
        ),
        game_chords_8bar=(
            ("F3", "A3", "C4", "E4"), ("D3", "F3", "A3", "C4"),
            ("Bb3", "D4", "F4", "A4"), ("C3", "G3", "Bb3", "E4"),
            ("F3", "A3", "C4", "E4"), ("A2", "E3", "G3", "C4"),
            ("Bb3", "D4", "F4", "A4"), ("C3", "G3", "Bb3", "E4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.5, "C5", 1.4, 0.72), (2.25, "A4", 1.6, 0.66)],
            [(0.0, "G4", 1.2, 0.65), (1.75, "F4", 1.8, 0.70), (3.5, "A4", 0.9, 0.62)],
            [(0.5, "D5", 1.5, 0.74), (2.5, "C5", 1.6, 0.68)],
            [(0.0, "Bb4", 1.4, 0.68), (2.0, "G4", 1.8, 0.64)],
            [(0.5, "A4", 1.2, 0.70), (2.0, "C5", 1.3, 0.76), (3.5, "E5", 1.1, 0.74)],
            [(0.5, "D5", 1.5, 0.72), (2.5, "C5", 1.7, 0.66)],
            [(0.25, "Bb4", 1.3, 0.68), (2.0, "A4", 1.5, 0.65)],
            [(0.0, "G4", 1.8, 0.70), (2.5, "F4", 2.0, 0.74)],
        ]),
        menu_lead=(
            (0, 1.5, "E5", 1.8, 0.62), (1, 0.0, "C5", 1.5, 0.58), (1, 2.0, "A4", 2.2, 0.56),
            (4, 1.0, "G5", 1.6, 0.64), (5, 0.0, "E5", 1.8, 0.60), (5, 2.5, "C5", 1.6, 0.58),
            (7, 0.5, "A4", 2.2, 0.60),
        ),
        menu_lead_voice="ocarina",
        game_melody=_make_standard_8bar_events([
            [(0.0, "A4", 1.1, 0.75), (1.5, "C5", 1.0, 0.78), (2.75, "E5", 1.2, 0.82)],
            [(0.5, "D5", 1.2, 0.76), (2.0, "C5", 1.1, 0.72), (3.5, "A4", 0.8, 0.68)],
            [(0.0, "F4", 1.0, 0.74), (1.5, "A4", 0.9, 0.72), (2.5, "C5", 1.3, 0.80)],
            [(0.5, "Bb4", 1.2, 0.75), (2.0, "G4", 1.5, 0.70)],
            [(0.0, "C5", 1.1, 0.78), (1.5, "E5", 1.0, 0.82), (2.5, "G5", 1.2, 0.85)],
            [(0.5, "E5", 1.2, 0.76), (2.0, "D5", 1.1, 0.72), (3.5, "C5", 0.8, 0.70)],
            [(0.0, "D5", 1.1, 0.76), (1.5, "C5", 0.9, 0.72), (2.5, "A4", 1.3, 0.74)],
            [(0.5, "G4", 1.2, 0.72), (2.0, "F4", 1.8, 0.78)],
        ]),
        climax_lead=(
            (0, 0.0, "G5", 1.8, 0.72), (0, 2.0, "E5", 1.6, 0.68),
            (2, 0.5, "F5", 1.8, 0.74), (2, 2.5, "D5", 1.5, 0.68),
            (4, 0.0, "A5", 1.8, 0.76), (4, 2.0, "G5", 1.6, 0.72),
            (6, 0.5, "F5", 1.6, 0.72), (6, 2.5, "E5", 1.6, 0.68),
        ),
        climax_voice="ocarina", groove_style="lofi", sfx_family="lofi",
        base_freq_hz=note_hz("F4"), swing=0.11, humanize_ms=15.0, reverb_wet=0.22, reverb_room=0.68, rain_bed=0.14, vinyl=0.18,
        description="Rain-soaked lo-fi garden: rolled Maj9 Rhodes chords, dusty J Dilla swing, soft rain & vinyl warmth.",
    ),

    # 3. MOONLIT HALLOWEEN — Mischievous 3/4 Gothic Waltz (A Harmonic Minor)!
    PackProfile(
        pack_id="moonlit_halloween",
        title="Moonlit Spook",
        key_name="A Harmonic Minor (3/4 Waltz)",
        menu_bpm=108.0, menu_bars=8, beats_per_bar=3,
        game_bpm=126.0, game_bars=8, lose_sec=10.5,
        scale_notes=("A4", "B4", "C5", "D5", "E5", "F5", "G#5", "A5"),
        low_scale=("A2", "B2", "C3", "D3", "E3", "G#2"),
        chords_8bar=(
            ("A3", "C4", "E4"), ("E3", "G#3", "B3"), ("A3", "C4", "E4"), ("D3", "F3", "A3"),
            ("F3", "A3", "C4"), ("D3", "F3", "A3"), ("B2", "D3", "F3"), ("E3", "G#3", "B3"),
        ),
        game_chords_8bar=(
            ("A3", "C4", "E4"), ("D3", "F3", "A3"), ("E3", "G#3", "B3"), ("A3", "C4", "E4"),
            ("F3", "A3", "C4"), ("D3", "F3", "A3"), ("E3", "G#3", "B3"), ("A3", "C4", "E4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "E5", 1.2, 0.80), (1.0, "D#5", 0.8, 0.70), (2.0, "E5", 1.0, 0.78)],
            [(0.0, "F5", 1.2, 0.82), (1.0, "E5", 0.8, 0.74), (2.0, "B4", 1.0, 0.72)],
            [(0.0, "C5", 1.4, 0.80), (1.5, "B4", 0.8, 0.70), (2.5, "A4", 0.9, 0.72)],
            [(0.0, "D5", 1.8, 0.78), (2.0, "F5", 1.0, 0.76)],
            [(0.0, "E5", 1.2, 0.82), (1.0, "C5", 0.9, 0.72), (2.0, "A4", 1.0, 0.74)],
            [(0.0, "F5", 1.2, 0.84), (1.0, "D5", 0.9, 0.74), (2.0, "B4", 1.0, 0.72)],
            [(0.0, "G#4", 1.2, 0.78), (1.0, "B4", 0.9, 0.74), (2.0, "D5", 1.0, 0.78)],
            [(0.0, "E5", 2.0, 0.84), (2.0, "G#5", 1.0, 0.76)],
        ]),
        menu_lead=(
            (0, 0.0, "A4", 2.6, 0.65), (2, 0.0, "E5", 2.5, 0.72),
            (4, 0.0, "F5", 2.4, 0.74), (6, 0.0, "G#5", 2.5, 0.78),
        ),
        menu_lead_voice="organ",
        game_melody=_make_standard_8bar_events([
            [(0.0, "A4", 0.9, 0.82), (1.0, "C5", 0.7, 0.74), (1.5, "E5", 0.7, 0.80), (2.0, "A5", 0.9, 0.86)],
            [(0.0, "F5", 0.9, 0.82), (1.0, "D5", 0.8, 0.74), (2.0, "A4", 0.9, 0.72)],
            [(0.0, "G#4", 0.9, 0.80), (1.0, "B4", 0.8, 0.76), (2.0, "E5", 0.9, 0.84)],
            [(0.0, "C5", 1.4, 0.80), (2.0, "B4", 0.9, 0.74)],
            [(0.0, "A5", 0.9, 0.88), (1.0, "G#5", 0.7, 0.78), (2.0, "F5", 0.9, 0.82)],
            [(0.0, "E5", 0.9, 0.82), (1.0, "D5", 0.8, 0.76), (2.0, "C5", 0.9, 0.74)],
            [(0.0, "B4", 0.9, 0.78), (1.0, "E5", 0.8, 0.82), (2.0, "G#5", 0.9, 0.86)],
            [(0.0, "A5", 1.8, 0.88), (2.0, "E5", 0.9, 0.74)],
        ]),
        climax_lead=(
            (0, 0.0, "A5", 2.2, 0.78), (2, 0.0, "G#5", 2.2, 0.80),
            (4, 0.0, "F5", 2.2, 0.82), (6, 0.0, "E5", 2.4, 0.84),
        ),
        climax_voice="strings", groove_style="waltz", sfx_family="spooky",
        base_freq_hz=note_hz("A4"), swing=0.0, humanize_ms=9.0, reverb_wet=0.28, reverb_room=0.78, rain_bed=0.04,
        description="Mischievous 3/4 haunted waltz: music-box celesta, plucked harpsichord, baroque organ & spooky cauldron.",
    ),

    # 4. CRYSTAL AURORA — Radiant Ethereal Northern Lights (Eb Lydian)
    PackProfile(
        pack_id="crystal_aurora",
        title="Crystal Aurora",
        key_name="Eb Lydian",
        menu_bpm=72.0, menu_bars=8, beats_per_bar=4,
        game_bpm=92.0, game_bars=8, lose_sec=11.0,
        scale_notes=("Eb4", "F4", "G4", "A4", "Bb4", "C5", "D5", "Eb5"),
        low_scale=("Eb3", "F3", "G3", "A3", "Bb3", "C4"),
        chords_8bar=(
            ("Eb3", "Bb3", "G4", "D5"), ("F3", "C4", "A4", "Eb5"),
            ("C3", "G3", "D4", "Bb4"), ("Bb2", "F3", "A3", "D4"),
            ("Ab3", "Eb4", "G4", "C5"), ("F3", "C4", "A4", "Eb5"),
            ("G3", "D4", "Bb4"), ("Bb2", "F3", "C4", "Eb4"),
        ),
        game_chords_8bar=(
            ("Eb3", "G3", "Bb3", "D4"), ("F3", "A3", "C4", "Eb4"),
            ("C3", "G3", "Bb3", "D4"), ("Bb2", "F3", "D4"),
            ("Eb3", "G3", "Bb3", "D4"), ("F3", "A3", "C4", "Eb4"),
            ("G3", "Bb3", "D4"), ("Bb2", "F3", "A3", "D4"),
        ),
        menu_motif=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "Eb5", 1.8, 0.72), (1.5, "G5", 1.5, 0.76), (3.0, "Bb5", 1.8, 0.80)],
            [(0.5, "A5", 1.6, 0.78), (2.0, "F5", 1.8, 0.70)],
            [(0.0, "G5", 1.6, 0.74), (1.5, "Bb5", 1.5, 0.78), (3.0, "D6", 1.8, 0.82)],
            [(0.5, "C6", 1.5, 0.76), (2.25, "Bb5", 1.8, 0.72)],
            [(0.0, "Ab5", 1.6, 0.74), (1.5, "G5", 1.5, 0.72), (3.0, "Eb5", 1.6, 0.70)],
            [(0.5, "F5", 1.6, 0.74), (2.0, "A5", 1.8, 0.78)],
            [(0.0, "Bb5", 1.8, 0.80), (2.0, "D6", 1.8, 0.82)],
            [(0.0, "Eb6", 2.2, 0.82), (2.5, "Bb5", 1.6, 0.70)],
        ]), -1),
        menu_lead=_shift_events_oct((
            (0, 1.0, "Bb5", 2.6, 0.65), (2, 1.0, "D6", 2.8, 0.68),
            (4, 1.0, "C6", 2.5, 0.66), (6, 1.0, "Eb6", 2.8, 0.70),
        ), -1),
        menu_lead_voice="aurora_choir",
        game_melody=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "Eb5", 1.0, 0.80), (1.0, "G5", 0.9, 0.76), (2.0, "Bb5", 1.0, 0.84), (3.0, "A5", 1.0, 0.78)],
            [(0.0, "F5", 1.2, 0.78), (1.5, "A5", 1.0, 0.80), (3.0, "C6", 1.1, 0.84)],
            [(0.0, "Bb5", 1.0, 0.82), (1.0, "G5", 0.9, 0.76), (2.0, "Eb5", 1.2, 0.74), (3.5, "G5", 0.8, 0.72)],
            [(0.0, "F5", 1.5, 0.76), (2.0, "D5", 1.5, 0.72)],
            [(0.0, "Eb5", 1.0, 0.80), (1.0, "A5", 1.0, 0.84), (2.0, "Bb5", 1.1, 0.86), (3.0, "D6", 1.1, 0.88)],
            [(0.0, "C6", 1.1, 0.84), (1.5, "A5", 1.0, 0.80), (3.0, "F5", 1.0, 0.74)],
            [(0.0, "G5", 1.0, 0.80), (1.5, "Bb5", 1.0, 0.84), (3.0, "A5", 1.0, 0.80)],
            [(0.0, "Bb5", 2.0, 0.86), (2.5, "Eb5", 1.4, 0.76)],
        ]), -1),
        climax_lead=_shift_events_oct((
            (0, 0.0, "Eb6", 2.2, 0.74), (2, 0.0, "D6", 2.4, 0.76),
            (4, 0.0, "C6", 2.2, 0.74), (6, 0.0, "Bb5", 2.4, 0.72),
        ), -1),
        climax_voice="aurora_choir", groove_style="aurora", sfx_family="aurora",
        base_freq_hz=note_hz("Eb4"), swing=0.0, humanize_ms=10.0, reverb_wet=0.34, reverb_room=0.82, rain_bed=0.03,
        description="Shimmering Eb Lydian sky: celestial harp Karplus-Strong plucks, glass harp & airy aurora choir.",
    ),

    # 5. MIDNIGHT HEALING — Deep Stress Relief & Sleep Spa (A Warm Pentatonic)
    PackProfile(
        pack_id="deep_heal_singing_bowl",
        title="Midnight Healing",
        key_name="A Warm Pentatonic",
        menu_bpm=58.0, menu_bars=8, beats_per_bar=4,
        game_bpm=68.0, game_bars=8, lose_sec=12.0,
        scale_notes=("A4", "B4", "C#5", "E5", "F#5", "A5", "B5", "C#6"),
        low_scale=("A2", "B2", "C#3", "E3", "F#3", "A3"),
        chords_8bar=(
            ("A3", "E4", "C#5"), ("F#3", "C#4", "A4"), ("D3", "A3", "F#4"), ("E3", "B3", "E4"),
            ("A3", "E4", "C#5"), ("F#3", "C#4", "A4"), ("B2", "F#3", "D4"), ("E3", "B3", "G#4"),
        ),
        game_chords_8bar=(
            ("A3", "C#4", "E4"), ("F#3", "A3", "C#4"), ("D3", "F#3", "A3"), ("E3", "B3", "E4"),
            ("A3", "C#4", "E4"), ("F#3", "A3", "C#4"), ("D3", "F#3", "A3"), ("E3", "B3", "E4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "A4", 2.8, 0.68), (2.0, "E5", 2.6, 0.64)],
            [(0.5, "C#5", 2.8, 0.66), (2.5, "A4", 2.6, 0.60)],
            [(0.0, "F#4", 2.8, 0.68), (2.25, "A4", 2.4, 0.64)],
            [(0.5, "B4", 3.2, 0.64)],
            [(0.0, "C#5", 2.6, 0.70), (2.0, "E5", 2.6, 0.68)],
            [(0.5, "F#5", 2.5, 0.72), (2.5, "C#5", 2.4, 0.64)],
            [(0.0, "D5", 2.6, 0.66), (2.0, "B4", 2.4, 0.62)],
            [(0.0, "A4", 3.5, 0.68)],
        ]),
        menu_lead=(
            (1, 1.0, "E5", 2.8, 0.56), (3, 1.0, "C#5", 2.6, 0.54),
            (5, 1.0, "F#5", 2.8, 0.58), (7, 1.0, "A4", 2.8, 0.54),
        ),
        menu_lead_voice="ocarina",
        game_melody=_make_standard_8bar_events([
            [(0.0, "A4", 1.8, 0.70), (1.5, "C#5", 1.6, 0.68), (3.0, "E5", 1.8, 0.74)],
            [(0.5, "C#5", 1.8, 0.70), (2.5, "A4", 2.0, 0.66)],
            [(0.0, "F#4", 1.6, 0.68), (1.5, "A4", 1.6, 0.70), (3.0, "B4", 1.6, 0.68)],
            [(0.5, "E4", 2.4, 0.66)],
            [(0.0, "C#5", 1.6, 0.72), (1.5, "E5", 1.6, 0.74), (3.0, "F#5", 1.8, 0.76)],
            [(0.5, "E5", 1.8, 0.72), (2.5, "C#5", 1.8, 0.68)],
            [(0.0, "B4", 1.8, 0.70), (2.0, "A4", 2.0, 0.68)],
            [(0.5, "E4", 1.6, 0.64), (2.0, "A4", 2.2, 0.70)],
        ]),
        climax_lead=(
            (0, 0.0, "E5", 2.5, 0.64), (2, 0.0, "F#5", 2.5, 0.66),
            (4, 0.0, "A5", 2.6, 0.68), (6, 0.0, "E5", 2.6, 0.64),
        ),
        climax_voice="strings", groove_style="healing", sfx_family="healing",
        base_freq_hz=note_hz("A4"), swing=0.0, humanize_ms=14.0, reverb_wet=0.32, reverb_room=0.80, rain_bed=0.10,
        description="Serene night sanctuary: Tibetan singing bowls, muted wool-felt upright piano & soft stream.",
    ),

    # 6. SUNNY KALIMBA BREEZE — Breezy Bossa-Nova Tropical Island (C Major)
    PackProfile(
        pack_id="tropical_kalimba_breeze",
        title="Sunny Kalimba Breeze",
        key_name="C Major (Bossa Groove)",
        menu_bpm=92.0, menu_bars=8, beats_per_bar=4,
        game_bpm=108.0, game_bars=8, lose_sec=9.0,
        scale_notes=("C4", "D4", "E4", "G4", "A4", "C5", "D5", "E5"),
        low_scale=("C3", "D3", "E3", "G3", "A3", "C4"),
        chords_8bar=(
            ("C3", "G3", "B3", "E4"), ("A2", "E3", "G3", "C4"),
            ("D3", "A3", "C4", "F4"), ("G2", "D3", "F3", "B3"),
            ("C3", "G3", "B3", "E4"), ("F2", "C3", "E3", "A3"),
            ("D3", "A3", "C4", "F4"), ("G2", "D3", "G3", "B3"),
        ),
        game_chords_8bar=(
            ("C3", "E3", "G3", "B3"), ("A2", "E3", "G3", "C4"),
            ("F2", "C3", "E3", "A3"), ("G2", "D3", "F3", "B3"),
            ("C3", "E3", "G3", "B3"), ("A2", "E3", "G3", "C4"),
            ("D3", "F3", "A3", "C4"), ("G2", "D3", "G3", "B3"),
        ),
        menu_motif=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "E5", 0.9, 0.80), (1.5, "G5", 0.9, 0.82), (2.5, "A5", 1.1, 0.84), (3.5, "G5", 0.9, 0.76)],
            [(0.5, "E5", 1.1, 0.78), (2.0, "C5", 1.3, 0.75)],
            [(0.0, "D5", 0.9, 0.76), (1.5, "F5", 0.9, 0.80), (2.5, "A5", 1.0, 0.84)],
            [(0.0, "G5", 1.4, 0.80), (2.0, "D5", 1.2, 0.74), (3.5, "E5", 0.9, 0.76)],
            [(0.0, "C5", 0.9, 0.80), (1.0, "E5", 0.8, 0.76), (2.5, "G5", 1.1, 0.84)],
            [(0.0, "A5", 1.1, 0.86), (1.5, "G5", 0.9, 0.78), (3.0, "E5", 1.0, 0.76)],
            [(0.0, "D5", 1.0, 0.78), (1.5, "E5", 0.9, 0.76), (2.5, "G5", 1.1, 0.82)],
            [(0.0, "C5", 1.8, 0.84), (2.5, "G4", 1.0, 0.68)],
        ]), -1),
        menu_lead=_shift_events_oct((
            (1, 0.5, "C6", 1.6, 0.68), (1, 2.5, "A5", 1.4, 0.64),
            (3, 0.5, "B5", 1.5, 0.66), (3, 2.5, "G5", 1.4, 0.62),
            (5, 0.5, "A5", 1.6, 0.68), (5, 2.5, "F5", 1.4, 0.64),
            (7, 0.5, "E5", 2.0, 0.66),
        ), -1),
        menu_lead_voice="ocarina",
        game_melody=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "E5", 0.8, 0.84), (0.75, "G5", 0.7, 0.78), (1.5, "A5", 0.9, 0.86), (2.5, "G5", 0.9, 0.80), (3.5, "E5", 0.7, 0.76)],
            [(0.5, "C5", 0.9, 0.78), (1.5, "D5", 0.8, 0.74), (2.5, "E5", 1.2, 0.82)],
            [(0.0, "A5", 0.8, 0.86), (0.75, "G5", 0.7, 0.78), (1.5, "F5", 0.9, 0.80), (2.5, "E5", 0.9, 0.76), (3.5, "C5", 0.7, 0.74)],
            [(0.5, "D5", 1.2, 0.78), (2.5, "G5", 1.1, 0.82)],
            [(0.0, "G5", 0.8, 0.84), (0.75, "A5", 0.7, 0.80), (1.5, "C6", 0.9, 0.88), (2.5, "A5", 0.9, 0.82), (3.5, "G5", 0.7, 0.76)],
            [(0.5, "E5", 0.9, 0.80), (1.5, "G5", 0.8, 0.82), (2.5, "C5", 1.1, 0.78)],
            [(0.0, "D5", 0.8, 0.78), (1.0, "E5", 0.8, 0.78), (2.0, "G5", 0.9, 0.82), (3.0, "E5", 0.8, 0.76)],
            [(0.0, "C5", 1.6, 0.86), (2.5, "G5", 1.0, 0.78)],
        ]), -1),
        climax_lead=_shift_events_oct((
            (0, 0.0, "C6", 1.5, 0.76), (0, 2.0, "G5", 1.4, 0.72),
            (2, 0.0, "A5", 1.5, 0.78), (2, 2.0, "F5", 1.4, 0.72),
            (4, 0.0, "E6", 1.5, 0.80), (4, 2.0, "C6", 1.4, 0.76),
            (6, 0.0, "D6", 1.4, 0.78), (6, 2.0, "B5", 1.5, 0.74),
        ), -1),
        climax_voice="ocarina", groove_style="bossa", sfx_family="tropical",
        base_freq_hz=note_hz("C4"), swing=0.0, humanize_ms=9.0, reverb_wet=0.22, reverb_room=0.68, rain_bed=0.04,
        description="Sunlit island breeze: Bossa-nova nylon guitar strums, woody Kalimba, warm Marimba & Congas.",
    ),

    # 7. SAKURA STUDIO PIANO — Expressive Ghibli-esque Nostalgic Ballad (E Maj / C#m)
    PackProfile(
        pack_id="sakura_musicbox_dream",
        title="Sakura Studio Piano",
        key_name="E Major / C# Minor",
        menu_bpm=74.0, menu_bars=8, beats_per_bar=4,
        game_bpm=92.0, game_bars=8, lose_sec=11.0,
        scale_notes=("E4", "F#4", "G#4", "B4", "C#5", "E5", "F#5", "G#5"),
        low_scale=("E2", "F#2", "G#2", "B2", "C#3", "E3"),
        chords_8bar=(
            ("A2", "E3", "B3", "C#4"), ("B2", "F#3", "B3", "D#4"),
            ("G#2", "D#3", "B3", "E4"), ("C#3", "G#3", "B3", "E4"),
            ("F#2", "C#3", "A3", "E4"), ("B2", "F#3", "A3", "D#4"),
            ("E2", "B2", "F#3", "G#3"), ("B2", "F#3", "D#4"),
        ),
        game_chords_8bar=(
            ("A2", "E3", "C#4"), ("B2", "F#3", "D#4"),
            ("G#2", "D#3", "B3"), ("C#3", "G#3", "E4"),
            ("F#2", "C#3", "A3"), ("B2", "F#3", "D#4"),
            ("E2", "B2", "G#3"), ("B2", "F#3", "D#4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "E4", 1.2, 0.72), (0.5, "B4", 1.2, 0.76), (1.5, "C#5", 1.2, 0.80), (2.5, "E5", 1.6, 0.85)],
            [(0.0, "D#5", 1.6, 0.82), (2.0, "B4", 1.5, 0.74), (3.5, "G#4", 0.9, 0.68)],
            [(0.0, "B4", 1.2, 0.76), (1.0, "E5", 1.2, 0.82), (2.5, "G#5", 1.6, 0.86)],
            [(0.0, "F#5", 1.5, 0.82), (1.5, "E5", 1.2, 0.76), (3.0, "C#5", 1.2, 0.72)],
            [(0.0, "A4", 1.2, 0.74), (1.0, "C#5", 1.1, 0.78), (2.0, "E5", 1.3, 0.82), (3.0, "F#5", 1.2, 0.84)],
            [(0.0, "G#5", 1.5, 0.86), (1.5, "F#5", 1.2, 0.78), (3.0, "D#5", 1.2, 0.74)],
            [(0.0, "E5", 2.0, 0.84), (2.0, "B4", 1.5, 0.74)],
            [(0.0, "G#4", 1.6, 0.72), (2.0, "B4", 1.8, 0.74)],
        ]),
        menu_lead=(
            (0, 1.5, "G#5", 2.2, 0.68), (2, 0.0, "E5", 2.4, 0.66),
            (4, 1.0, "F#5", 2.2, 0.70), (6, 0.0, "E5", 2.6, 0.68),
        ),
        menu_lead_voice="strings",
        game_melody=_make_standard_8bar_events([
            [(0.0, "C#5", 1.0, 0.80), (1.0, "E5", 0.9, 0.82), (2.0, "F#5", 1.0, 0.86), (3.0, "G#5", 1.1, 0.88)],
            [(0.0, "F#5", 1.2, 0.82), (1.5, "D#5", 1.0, 0.76), (3.0, "B4", 1.0, 0.74)],
            [(0.0, "G#4", 1.0, 0.76), (1.0, "B4", 0.9, 0.78), (2.0, "E5", 1.1, 0.84), (3.0, "C#5", 1.0, 0.78)],
            [(0.0, "B4", 1.5, 0.80), (2.0, "G#4", 1.4, 0.74)],
            [(0.0, "A4", 1.0, 0.78), (1.0, "C#5", 0.9, 0.80), (2.0, "E5", 1.0, 0.84), (3.0, "F#5", 1.1, 0.86)],
            [(0.0, "D#5", 1.2, 0.82), (1.5, "F#5", 1.0, 0.84), (3.0, "B4", 1.0, 0.76)],
            [(0.0, "E5", 1.1, 0.84), (1.5, "G#5", 1.0, 0.88), (3.0, "F#5", 1.0, 0.80)],
            [(0.0, "E5", 2.0, 0.86), (2.5, "B4", 1.2, 0.72)],
        ]),
        climax_lead=(
            (0, 0.0, "E5", 1.8, 0.74), (0, 2.0, "G#5", 1.8, 0.78),
            (2, 0.0, "B5", 1.8, 0.82), (2, 2.0, "G#5", 1.8, 0.76),
            (4, 0.0, "A5", 1.8, 0.80), (4, 2.0, "F#5", 1.8, 0.74),
            (6, 0.0, "G#5", 2.0, 0.82), (6, 2.0, "B5", 1.8, 0.84),
        ),
        climax_voice="strings", groove_style="ballad", sfx_family="piano",
        base_freq_hz=note_hz("E4"), swing=0.0, humanize_ms=11.0, reverb_wet=0.28, reverb_room=0.78, rain_bed=0.03,
        description="Dreamy anime sakura ballad: stretched-partial grand piano, swelling legato strings & bittersweet cadence.",
    ),

    # 8. VELVET MIDNIGHT JAZZ — Swung Lounge Quartet w/ Walking Bass (Bb Maj7)
    PackProfile(
        pack_id="velvet_jazz_lounge",
        title="Velvet Midnight Jazz",
        key_name="Bb Major 7 (Swing)",
        menu_bpm=78.0, menu_bars=8, beats_per_bar=4,
        game_bpm=98.0, game_bars=8, lose_sec=11.0,
        scale_notes=("Bb4", "C5", "D5", "F5", "G5", "A5", "Bb5", "C6"),
        low_scale=("Bb2", "C3", "D3", "F3", "G3", "A3"),
        chords_8bar=(
            ("C3", "G3", "Bb3", "Eb4", "G4"), ("F2", "Eb3", "A3", "D4"),
            ("Bb2", "F3", "A3", "D4"), ("G2", "F3", "B3", "E4"),
            ("C3", "G3", "Bb3", "Eb4"), ("F2", "Eb3", "A3", "C4"),
            ("D3", "A3", "C4", "F4"), ("G2", "F3", "A3", "D4"),
        ),
        game_chords_8bar=(
            ("C3", "Bb3", "Eb4", "G4"), ("F2", "A3", "D4", "Eb4"),
            ("Bb2", "F3", "A3", "D4"), ("G2", "F3", "B3", "E4"),
            ("C3", "G3", "Bb3", "Eb4"), ("F2", "Eb3", "A3", "D4"),
            ("Bb2", "F3", "A3", "D4"), ("F2", "C3", "Eb4", "A4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.5, "D5", 1.3, 0.78), (2.0, "G5", 1.2, 0.80), (3.5, "F5", 1.0, 0.74)],
            [(0.5, "Eb5", 1.4, 0.78), (2.5, "C5", 1.3, 0.72)],
            [(0.0, "D5", 1.6, 0.80), (2.0, "Bb4", 1.3, 0.72), (3.5, "F5", 0.9, 0.76)],
            [(0.5, "D5", 1.8, 0.74)],
            [(0.5, "Eb5", 1.2, 0.78), (2.0, "G5", 1.3, 0.82), (3.5, "Bb5", 1.1, 0.84)],
            [(0.5, "A5", 1.3, 0.80), (2.0, "G5", 1.2, 0.74), (3.5, "F5", 1.0, 0.72)],
            [(0.0, "F5", 1.4, 0.78), (1.5, "D5", 1.2, 0.74), (3.0, "C5", 1.2, 0.70)],
            [(0.0, "Bb4", 2.4, 0.80)],
        ]),
        menu_lead=(
            (0, 1.5, "F5", 1.6, 0.62), (1, 1.0, "A4", 1.8, 0.60),
            (4, 1.5, "G5", 1.6, 0.64), (5, 1.0, "F5", 1.8, 0.62),
        ),
        menu_lead_voice="ocarina",
        game_melody=_make_standard_8bar_events([
            [(0.0, "G5", 0.9, 0.82), (1.0, "Eb5", 0.8, 0.76), (2.5, "D5", 0.9, 0.78), (3.5, "C5", 0.8, 0.74)],
            [(0.5, "A4", 1.0, 0.76), (2.0, "C5", 0.9, 0.78), (3.0, "Eb5", 1.0, 0.82)],
            [(0.0, "D5", 1.1, 0.84), (1.5, "Bb4", 0.9, 0.76), (3.0, "F5", 1.0, 0.80)],
            [(0.5, "D5", 1.3, 0.78), (2.5, "G5", 1.0, 0.82)],
            [(0.0, "Eb5", 0.9, 0.80), (1.0, "G5", 0.9, 0.84), (2.5, "Bb5", 1.0, 0.88), (3.5, "A5", 0.8, 0.82)],
            [(0.5, "G5", 0.9, 0.80), (1.5, "F5", 0.9, 0.78), (3.0, "Eb5", 1.0, 0.76)],
            [(0.0, "D5", 1.1, 0.82), (1.5, "C5", 0.9, 0.76), (2.5, "D5", 1.0, 0.78)],
            [(0.0, "Bb4", 1.6, 0.84), (2.5, "F5", 1.0, 0.76)],
        ]),
        climax_lead=(
            (0, 0.0, "Bb5", 1.5, 0.76), (0, 2.0, "G5", 1.5, 0.72),
            (2, 0.0, "A5", 1.5, 0.78), (2, 2.0, "F5", 1.5, 0.72),
            (4, 0.0, "G5", 1.5, 0.76), (4, 2.0, "Eb5", 1.5, 0.72),
            (6, 0.0, "F5", 1.6, 0.76), (6, 2.0, "D5", 1.6, 0.72),
        ),
        climax_voice="funk_horn", groove_style="jazz", sfx_family="jazz",
        base_freq_hz=note_hz("Bb4"), swing=0.14, humanize_ms=13.0, reverb_wet=0.22, reverb_room=0.68, rain_bed=0.04,
        description="Midnight velvet lounge: vibraphone shimmer, Rhodes ii-V-I voicings, walking upright bass & brushed ride.",
    ),

    # 9. DRAGON EMPEROR EPIC — Heroic Samurai Battle (D Dorian)
    PackProfile(
        pack_id="samurai_taiko_epic",
        title="Dragon Emperor Epic",
        key_name="D Dorian",
        menu_bpm=88.0, menu_bars=8, beats_per_bar=4,
        game_bpm=118.0, game_bars=8, lose_sec=10.0,
        scale_notes=("D4", "E4", "F4", "G4", "A4", "C5", "D5", "E5"),
        low_scale=("D2", "E2", "F2", "G2", "A2", "C3"),
        chords_8bar=(
            ("D3", "A3", "D4"), ("C3", "G3", "C4"), ("Bb2", "F3", "Bb3"), ("A2", "E3", "A3"),
            ("D3", "A3", "E4"), ("G2", "D3", "B3"), ("C3", "G3", "D4"), ("A2", "E3", "A3"),
        ),
        game_chords_8bar=(
            ("D3", "A3", "D4"), ("C3", "G3", "C4"), ("Bb2", "F3", "D4"), ("A2", "E3", "A3"),
            ("D3", "A3", "D4"), ("F2", "C3", "A3"), ("G2", "D3", "B3"), ("A2", "E3", "A3"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "D4", 1.0, 0.86), (1.0, "A4", 1.0, 0.84), (2.0, "F4", 0.9, 0.78), (3.0, "G4", 1.0, 0.82)],
            [(0.0, "A4", 1.5, 0.88), (2.0, "C5", 1.2, 0.86), (3.0, "A4", 1.0, 0.78)],
            [(0.0, "Bb4", 1.1, 0.84), (1.0, "A4", 0.9, 0.78), (2.0, "G4", 1.0, 0.80), (3.0, "F4", 1.0, 0.76)],
            [(0.0, "E4", 1.6, 0.82), (2.0, "A3", 1.5, 0.78)],
            [(0.0, "D4", 1.0, 0.86), (1.0, "E4", 0.9, 0.80), (2.0, "F4", 1.0, 0.84), (3.0, "A4", 1.1, 0.88)],
            [(0.0, "B4", 1.2, 0.86), (1.5, "A4", 1.0, 0.80), (3.0, "G4", 1.0, 0.78)],
            [(0.0, "C5", 1.2, 0.88), (1.5, "A4", 1.0, 0.82), (3.0, "F4", 1.0, 0.78)],
            [(0.0, "E4", 1.6, 0.84), (2.0, "D4", 1.8, 0.86)],
        ]),
        menu_lead=(
            (0, 0.0, "D5", 2.5, 0.76), (2, 0.0, "C5", 2.4, 0.74),
            (4, 0.0, "D5", 2.6, 0.80), (6, 0.0, "E5", 2.6, 0.82),
        ),
        menu_lead_voice="epic_brass",
        game_melody=_make_standard_8bar_events([
            [(0.0, "D5", 0.8, 0.90), (0.5, "D5", 0.5, 0.75), (1.0, "A4", 0.8, 0.86), (2.0, "F4", 0.8, 0.80), (3.0, "G4", 0.9, 0.84)],
            [(0.0, "A4", 1.0, 0.88), (1.5, "C5", 0.8, 0.86), (2.5, "D5", 1.1, 0.90)],
            [(0.0, "Bb4", 0.9, 0.86), (1.0, "A4", 0.8, 0.82), (2.0, "G4", 0.9, 0.80), (3.0, "F4", 0.9, 0.78)],
            [(0.0, "E4", 1.2, 0.84), (1.5, "G4", 0.8, 0.80), (2.5, "A4", 1.0, 0.86)],
            [(0.0, "D5", 0.8, 0.92), (1.0, "E5", 0.8, 0.88), (2.0, "F5", 0.9, 0.92), (3.0, "D5", 0.9, 0.84)],
            [(0.0, "C5", 0.9, 0.86), (1.0, "A4", 0.8, 0.82), (2.0, "F4", 0.9, 0.78), (3.0, "G4", 0.9, 0.80)],
            [(0.0, "B4", 0.9, 0.86), (1.0, "C5", 0.8, 0.84), (2.0, "D5", 1.0, 0.90), (3.0, "E5", 1.0, 0.92)],
            [(0.0, "A4", 1.6, 0.88), (2.5, "D4", 1.0, 0.84)],
        ]),
        climax_lead=(
            (0, 0.0, "D5", 1.8, 0.86), (0, 2.0, "E5", 1.6, 0.84),
            (2, 0.0, "F5", 1.8, 0.88), (2, 2.0, "C5", 1.6, 0.82),
            (4, 0.0, "D5", 1.8, 0.88), (4, 2.0, "A4", 1.6, 0.82),
            (6, 0.0, "C5", 1.6, 0.86), (6, 2.0, "E5", 1.8, 0.90),
        ),
        climax_voice="epic_brass", groove_style="epic", sfx_family="epic",
        base_freq_hz=note_hz("D4"), swing=0.0, humanize_ms=6.0, reverb_wet=0.26, reverb_room=0.78, sidechain=0.22,
        description="Heroic Dragon Emperor focus: thunderous O-Daiko drums, sharp Koto ostinato & cinematic brass.",
    ),

    # 10. 8-BIT RETRO ARCADE — NES Chiptune Adventure w/ Rapid Arps (C Mixolydian)
    PackProfile(
        pack_id="neon_arcade_8bit",
        title="8-Bit Retro Arcade",
        key_name="C Mixolydian",
        menu_bpm=112.0, menu_bars=8, beats_per_bar=4,
        game_bpm=134.0, game_bars=8, lose_sec=8.0,
        scale_notes=("C4", "D4", "E4", "F4", "G4", "A4", "Bb4", "C5"),
        low_scale=("C3", "D3", "E3", "G3", "Bb3", "C4"),
        chords_8bar=(
            ("C4", "E4", "G4"), ("Bb3", "D4", "F4"), ("F3", "A3", "C4"), ("G3", "B3", "D4"),
            ("C4", "E4", "G4"), ("Bb3", "D4", "F4"), ("Ab3", "C4", "Eb4"), ("Bb3", "D4", "F4"),
        ),
        game_chords_8bar=(
            ("C4", "E4", "G4"), ("Bb3", "D4", "F4"), ("F3", "A3", "C4"), ("G3", "B3", "D4"),
            ("C4", "E4", "G4"), ("Bb3", "D4", "F4"), ("F3", "A3", "C4"), ("G3", "D4", "G4"),
        ),
        menu_motif=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "C5", 0.5, 0.84), (0.5, "E5", 0.5, 0.78), (1.0, "G5", 0.8, 0.88), (2.0, "Bb5", 0.9, 0.86), (3.0, "G5", 0.8, 0.80)],
            [(0.0, "F5", 0.8, 0.82), (1.0, "D5", 0.8, 0.76), (2.0, "Bb4", 1.2, 0.80)],
            [(0.0, "A4", 0.6, 0.78), (1.0, "C5", 0.6, 0.80), (2.0, "F5", 1.0, 0.86), (3.0, "E5", 0.8, 0.80)],
            [(0.0, "D5", 1.2, 0.82), (2.0, "G4", 1.0, 0.74), (3.0, "B4", 0.8, 0.78)],
            [(0.0, "C5", 0.5, 0.84), (0.5, "G5", 0.6, 0.82), (1.5, "C6", 1.0, 0.90), (3.0, "Bb5", 0.8, 0.84)],
            [(0.0, "F5", 0.8, 0.82), (1.0, "G5", 0.8, 0.84), (2.0, "Bb5", 1.2, 0.86)],
            [(0.0, "Ab5", 0.8, 0.84), (1.0, "G5", 0.8, 0.80), (2.0, "Eb5", 1.0, 0.78), (3.0, "F5", 0.8, 0.80)],
            [(0.0, "G5", 1.5, 0.86), (2.0, "D5", 1.0, 0.78), (3.0, "F5", 0.8, 0.80)],
        ]), -1),
        menu_lead=_shift_events_oct((
            (1, 0.0, "Bb5", 1.5, 0.74), (3, 0.0, "G5", 1.5, 0.74),
            (5, 0.0, "D6", 1.5, 0.78), (7, 0.0, "C6", 1.8, 0.80),
        ), -1),
        menu_lead_voice="chiptune_lead",
        game_melody=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "C5", 0.45, 0.88), (0.5, "G5", 0.45, 0.82), (1.0, "E5", 0.5, 0.84), (1.5, "C6", 0.7, 0.92), (2.5, "Bb5", 0.7, 0.86), (3.5, "G5", 0.45, 0.80)],
            [(0.0, "F5", 0.6, 0.84), (1.0, "D5", 0.6, 0.78), (2.0, "Bb4", 0.9, 0.82), (3.0, "D5", 0.7, 0.80)],
            [(0.0, "A4", 0.5, 0.80), (0.5, "C5", 0.5, 0.82), (1.0, "F5", 0.8, 0.88), (2.0, "E5", 0.6, 0.82), (3.0, "C5", 0.7, 0.78)],
            [(0.0, "D5", 0.8, 0.84), (1.0, "G5", 0.8, 0.86), (2.0, "B5", 0.9, 0.88), (3.0, "G5", 0.6, 0.80)],
            [(0.0, "C6", 0.6, 0.92), (1.0, "Bb5", 0.5, 0.86), (1.5, "G5", 0.5, 0.82), (2.5, "E5", 0.7, 0.80), (3.5, "G5", 0.45, 0.82)],
            [(0.0, "Bb5", 0.8, 0.88), (1.0, "F5", 0.6, 0.82), (2.0, "D5", 0.8, 0.80), (3.0, "F5", 0.7, 0.82)],
            [(0.0, "A5", 0.6, 0.86), (1.0, "G5", 0.6, 0.84), (2.0, "F5", 0.7, 0.82), (3.0, "E5", 0.6, 0.80)],
            [(0.0, "D5", 0.7, 0.84), (1.0, "G5", 0.8, 0.86), (2.0, "C6", 1.2, 0.92)],
        ]), -1),
        climax_lead=_shift_events_oct((
            (0, 0.0, "C6", 1.0, 0.76), (0, 1.5, "E6", 1.2, 0.80),
            (2, 0.0, "Bb5", 1.0, 0.76), (2, 1.5, "D6", 1.2, 0.80),
            (4, 0.0, "A5", 1.0, 0.76), (4, 1.5, "C6", 1.2, 0.80),
            (6, 0.0, "G5", 1.0, 0.76), (6, 1.5, "B5", 1.4, 0.82),
        ), -1),
        climax_voice="chiptune_lead", groove_style="chiptune", sfx_family="chiptune",
        base_freq_hz=note_hz("C4"), swing=0.0, humanize_ms=2.0, reverb_wet=0.06, reverb_room=0.45,
        description="Authentic 8-bit chiptune rush: rapid 50Hz chord arpeggios, pulse wave lead & NES triangle bass.",
    ),

    # 11. STREET KOI HIP-HOP — Swaggy Boom-Bap, 808 Glides & DJ Scratches (G Minor Blues)
    PackProfile(
        pack_id="street_hiphop_koi",
        title="Street Koi Hip-Hop",
        key_name="G Minor Blues",
        menu_bpm=86.0, menu_bars=8, beats_per_bar=4,
        game_bpm=96.0, game_bars=8, lose_sec=10.0,
        scale_notes=("G4", "Bb4", "C5", "C#5", "D5", "F5", "G5", "Bb5"),
        low_scale=("G2", "Bb2", "C3", "D3", "F3", "G3"),
        chords_8bar=(
            ("G3", "Bb3", "D4", "F4"), ("Eb3", "G3", "Bb3", "D4"),
            ("C3", "Eb3", "G3", "Bb3"), ("D3", "F3", "A3", "C4"),
            ("G3", "Bb3", "D4", "F4"), ("Eb3", "G3", "Bb3", "F4"),
            ("C3", "Eb3", "Bb3", "D4"), ("D3", "F#3", "C4", "F4"),
        ),
        game_chords_8bar=(
            ("G3", "Bb3", "D4", "F4"), ("Eb3", "G3", "Bb3", "D4"),
            ("C3", "Eb3", "G3", "Bb3"), ("D3", "F3", "A3", "C4"),
            ("G3", "Bb3", "D4", "F4"), ("Eb3", "G3", "Bb3", "D4"),
            ("C3", "G3", "Bb3", "D4"), ("D3", "F3", "A3", "C4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "G4", 0.8, 0.80), (1.0, "Bb4", 0.7, 0.76), (2.0, "C5", 0.6, 0.78), (2.75, "C#5", 0.5, 0.74), (3.5, "D5", 0.9, 0.84)],
            [(0.5, "Bb4", 1.2, 0.76), (2.5, "G4", 1.2, 0.74)],
            [(0.0, "C5", 0.9, 0.80), (1.5, "Bb4", 0.8, 0.76), (2.5, "G4", 1.1, 0.74)],
            [(0.5, "F4", 0.8, 0.74), (1.5, "G4", 0.8, 0.78), (2.5, "D4", 1.2, 0.72)],
            [(0.0, "G5", 0.8, 0.84), (1.0, "F5", 0.7, 0.78), (2.0, "D5", 0.8, 0.76), (3.0, "C#5", 0.7, 0.74)],
            [(0.0, "C5", 0.8, 0.80), (1.0, "Bb4", 0.8, 0.76), (2.5, "G4", 1.2, 0.78)],
            [(0.0, "Bb4", 0.9, 0.78), (1.5, "C5", 0.9, 0.80), (2.5, "D5", 1.1, 0.84)],
            [(0.0, "F5", 0.8, 0.82), (1.0, "D5", 0.8, 0.76), (2.5, "G4", 1.4, 0.80)],
        ]),
        menu_lead=(
            (0, 2.0, "G5", 1.4, 0.72), (1, 1.5, "F5", 1.6, 0.68),
            (4, 2.0, "Bb5", 1.4, 0.74), (5, 1.5, "G5", 1.6, 0.70),
        ),
        menu_lead_voice="hiphop_flute",
        game_melody=_make_standard_8bar_events([
            [(0.0, "D5", 0.6, 0.88), (0.75, "F5", 0.6, 0.84), (1.5, "G5", 0.8, 0.90), (2.5, "C#5", 0.6, 0.82), (3.25, "D5", 0.7, 0.86)],
            [(0.5, "Bb4", 0.9, 0.80), (2.0, "G4", 1.0, 0.76)],
            [(0.0, "C5", 0.7, 0.84), (1.0, "Eb5", 0.7, 0.86), (2.0, "D5", 0.8, 0.82), (3.0, "C5", 0.7, 0.78)],
            [(0.5, "Bb4", 0.8, 0.80), (1.5, "A4", 0.8, 0.76), (2.5, "D5", 1.0, 0.84)],
            [(0.0, "G5", 0.7, 0.90), (1.0, "F5", 0.6, 0.84), (2.0, "D5", 0.7, 0.82), (3.0, "C#5", 0.6, 0.80)],
            [(0.0, "C5", 0.7, 0.84), (1.0, "Bb4", 0.7, 0.80), (2.0, "G4", 1.1, 0.82)],
            [(0.0, "G4", 0.6, 0.80), (1.0, "Bb4", 0.6, 0.82), (2.0, "D5", 0.8, 0.86), (3.0, "F5", 0.8, 0.88)],
            [(0.0, "G5", 1.3, 0.92), (2.0, "D5", 0.9, 0.80)],
        ]),
        climax_lead=(
            (0, 0.0, "G5", 1.0, 0.84), (0, 1.5, "F5", 0.9, 0.78),
            (2, 0.0, "Eb5", 1.0, 0.82), (2, 1.5, "D5", 1.0, 0.80),
            (4, 0.0, "Bb5", 1.0, 0.86), (4, 1.5, "G5", 1.0, 0.82),
            (6, 0.0, "F5", 1.0, 0.84), (6, 1.5, "D5", 1.2, 0.82),
        ),
        climax_voice="hiphop_flute", groove_style="hiphop", sfx_family="hiphop",
        base_freq_hz=note_hz("G4"), swing=0.09, humanize_ms=11.0, reverb_wet=0.16, reverb_room=0.62, vinyl=0.14, sidechain=0.34,
        description="Street Boom-Bap hip-hop: sliding 808 sub, DJ vinyl scratches, snappy 3-layer claps, trap rolls & flute.",
    ),

    # 12. BOING! CARTOON COMEDY — Slapstick Ragtime, Slide Whistles & Rubber Springs (C Major)
    PackProfile(
        pack_id="cartoon_boing_comedy",
        title="Boing! Cartoon Comedy",
        key_name="C Major (Ragtime)",
        menu_bpm=106.0, menu_bars=8, beats_per_bar=4,
        game_bpm=126.0, game_bars=8, lose_sec=8.0,
        scale_notes=("C4", "D4", "E4", "F4", "G4", "A4", "B4", "C5"),
        low_scale=("C2", "D2", "E2", "F2", "G2", "A2"),
        chords_8bar=(
            ("C4", "E4", "G4"), ("A3", "C#4", "E4", "G4"),
            ("D3", "F3", "A3", "C4"), ("G3", "B3", "D4", "F4"),
            ("C4", "E4", "G4"), ("C4", "E4", "G4", "Bb4"),
            ("F3", "A3", "C4"), ("G3", "B3", "D4", "C5"),
        ),
        game_chords_8bar=(
            ("C4", "E4", "G4"), ("A3", "C#4", "G4"),
            ("D3", "A3", "C4"), ("G3", "B3", "F4"),
            ("C4", "E4", "G4"), ("F3", "A3", "C4"),
            ("D3", "F#3", "C4"), ("G3", "B3", "D4"),
        ),
        menu_motif=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "G5", 0.5, 0.86), (0.5, "E5", 0.5, 0.78), (1.0, "C5", 0.6, 0.82), (2.0, "D5", 0.5, 0.78), (2.5, "E5", 0.5, 0.82), (3.0, "G5", 0.7, 0.88)],
            [(0.0, "A5", 0.6, 0.88), (1.0, "G5", 0.6, 0.82), (2.0, "E5", 0.9, 0.84), (3.0, "D5", 0.6, 0.76)],
            [(0.0, "C5", 0.6, 0.82), (0.5, "D5", 0.5, 0.76), (1.0, "E5", 0.6, 0.84), (2.0, "F5", 0.6, 0.82), (3.0, "D5", 0.7, 0.78)],
            [(0.0, "G4", 0.6, 0.80), (1.0, "B4", 0.6, 0.82), (2.0, "D5", 0.8, 0.84), (3.0, "F5", 0.7, 0.82)],
            [(0.0, "E5", 0.5, 0.84), (0.5, "G5", 0.5, 0.86), (1.0, "C6", 0.8, 0.92), (2.0, "A5", 0.7, 0.84), (3.0, "G5", 0.7, 0.80)],
            [(0.0, "E5", 0.6, 0.82), (1.0, "C5", 0.6, 0.78), (2.0, "F5", 0.8, 0.86), (3.0, "E5", 0.7, 0.80)],
            [(0.0, "D5", 0.6, 0.82), (1.0, "A5", 0.7, 0.86), (2.0, "G5", 0.7, 0.82), (3.0, "F5", 0.7, 0.78)],
            [(0.0, "E5", 0.7, 0.84), (1.0, "G5", 0.7, 0.86), (2.0, "C6", 1.2, 0.92)],
        ]), -1),
        menu_lead=_shift_events_oct((
            (1, 2.0, "C5", 0.7, 0.72), (1, 2.75, "C6", 0.8, 0.80),
            (5, 2.0, "G5", 0.7, 0.74), (5, 2.75, "C5", 0.8, 0.72),
        ), -1),
        menu_lead_voice="slide_whistle",
        game_melody=_shift_events_oct(_make_standard_8bar_events([
            [(0.0, "C5", 0.5, 0.86), (0.5, "D#5", 0.4, 0.78), (1.0, "E5", 0.6, 0.88), (2.0, "G5", 0.6, 0.88), (3.0, "A5", 0.6, 0.86), (3.5, "G5", 0.4, 0.78)],
            [(0.0, "E5", 0.5, 0.84), (1.0, "C5", 0.5, 0.80), (2.0, "D5", 0.7, 0.82), (3.0, "E5", 0.6, 0.82)],
            [(0.0, "F5", 0.5, 0.86), (1.0, "A5", 0.6, 0.88), (2.0, "G5", 0.6, 0.84), (3.0, "F5", 0.6, 0.80)],
            [(0.0, "E5", 0.6, 0.84), (1.0, "D5", 0.6, 0.80), (2.0, "G4", 1.1, 0.86)],
            [(0.0, "C5", 0.5, 0.86), (0.5, "E5", 0.45, 0.82), (1.0, "G5", 0.6, 0.88), (2.0, "C6", 0.8, 0.92), (3.0, "A5", 0.7, 0.86)],
            [(0.0, "F5", 0.6, 0.84), (1.0, "D5", 0.6, 0.80), (2.0, "E5", 0.7, 0.84), (3.0, "C5", 0.6, 0.80)],
            [(0.0, "D5", 0.5, 0.82), (1.0, "F#5", 0.6, 0.86), (2.0, "A5", 0.7, 0.88), (3.0, "G5", 0.6, 0.82)],
            [(0.0, "B5", 0.5, 0.88), (1.0, "G5", 0.5, 0.82), (2.0, "C6", 1.0, 0.92)],
        ]), -1),
        climax_lead=_shift_events_oct((
            (0, 2.5, "C5", 0.45, 0.78), (0, 3.0, "C6", 0.7, 0.86),
            (2, 2.5, "G5", 0.45, 0.78), (2, 3.0, "D6", 0.7, 0.86),
            (4, 2.5, "E5", 0.45, 0.78), (4, 3.0, "C6", 0.7, 0.88),
            (6, 2.5, "C6", 0.5, 0.86), (6, 3.0, "G4", 0.8, 0.78),
        ), -1),
        climax_voice="slide_whistle", groove_style="comedy", sfx_family="comedy",
        base_freq_hz=note_hz("C4"), swing=0.05, humanize_ms=8.0, reverb_wet=0.14, reverb_room=0.55,
        description="Slapstick cartoon ragtime: snappy xylophone, tuba oom-pah, slide whistle glides & rubber spring boings!",
    ),

    # 13. CHEEKY TIPTOE MISCHIEF — Pink-Panther Chromatic Caper (E Minor)
    PackProfile(
        pack_id="cheeky_pizzicato_prank",
        title="Cheeky Tiptoe Mischief",
        key_name="E Minor Caper",
        menu_bpm=94.0, menu_bars=8, beats_per_bar=4,
        game_bpm=112.0, game_bars=8, lose_sec=9.0,
        scale_notes=("E4", "F#4", "G4", "A4", "B4", "C5", "D#5", "E5"),
        low_scale=("E2", "F#2", "G2", "A2", "B2", "D#3"),
        chords_8bar=(
            ("E3", "G3", "B3"), ("E3", "G3", "B3", "C#4"), ("C3", "E3", "G3", "B3"), ("B2", "D#3", "F#3", "A3"),
            ("E3", "G3", "B3"), ("A2", "E3", "A3", "C4"), ("F#2", "C3", "E3", "A3"), ("B2", "D#3", "F#3", "A3"),
        ),
        game_chords_8bar=(
            ("E3", "G3", "B3"), ("E3", "G3", "C#4"), ("C3", "E3", "B3"), ("B2", "D#3", "F#3", "A3"),
            ("E3", "G3", "B3"), ("A2", "E3", "C4"), ("C3", "E3", "G3"), ("B2", "D#3", "A3"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "D#4", 0.4, 0.72), (0.5, "E4", 1.1, 0.84), (1.75, "F#4", 0.4, 0.74), (2.25, "G4", 1.2, 0.86)],
            [(0.0, "D#4", 0.4, 0.72), (0.5, "E4", 0.9, 0.80), (2.0, "C5", 0.7, 0.84), (2.75, "B4", 1.2, 0.82)],
            [(0.0, "G4", 0.8, 0.78), (1.0, "E4", 0.8, 0.74), (2.0, "B4", 0.7, 0.82), (2.75, "A#4", 0.5, 0.76), (3.25, "A4", 0.9, 0.80)],
            [(0.0, "G4", 0.7, 0.78), (1.0, "E4", 0.7, 0.72), (2.0, "B3", 1.2, 0.74)],
            [(0.0, "D#4", 0.4, 0.72), (0.5, "E4", 1.0, 0.84), (1.75, "F#4", 0.4, 0.74), (2.25, "G4", 1.2, 0.86)],
            [(0.0, "C5", 0.8, 0.86), (1.0, "A4", 0.8, 0.78), (2.0, "F#4", 0.9, 0.76), (3.0, "A4", 0.8, 0.78)],
            [(0.0, "G4", 0.7, 0.80), (0.75, "A4", 0.7, 0.82), (1.5, "B4", 0.8, 0.84), (2.5, "D#5", 1.0, 0.88)],
            [(0.0, "E5", 1.3, 0.88), (2.5, "B4", 0.9, 0.76)],
        ]),
        menu_lead=(
            (1, 2.0, "C5", 0.7, 0.70), (1, 2.75, "B4", 1.4, 0.74),
            (3, 0.5, "F#4", 1.2, 0.68), (3, 2.0, "B4", 1.3, 0.72),
            (7, 0.0, "E5", 1.5, 0.76),
        ),
        menu_lead_voice="bassoon",
        game_melody=_make_standard_8bar_events([
            [(0.0, "E4", 0.5, 0.82), (0.5, "F#4", 0.4, 0.76), (1.0, "G4", 0.6, 0.84), (2.0, "B4", 0.7, 0.86), (2.75, "A#4", 0.45, 0.80), (3.25, "A4", 0.7, 0.82)],
            [(0.0, "G4", 0.6, 0.80), (1.0, "E4", 0.6, 0.76), (2.0, "B4", 0.9, 0.84), (3.5, "D#5", 0.5, 0.82)],
            [(0.0, "E5", 0.7, 0.88), (1.0, "D#5", 0.6, 0.82), (2.0, "C5", 0.7, 0.84), (3.0, "B4", 0.7, 0.80)],
            [(0.0, "A4", 0.8, 0.80), (1.0, "F#4", 0.8, 0.76), (2.0, "B3", 1.2, 0.78)],
            [(0.0, "E4", 0.5, 0.82), (0.5, "G4", 0.5, 0.80), (1.0, "B4", 0.6, 0.86), (2.0, "E5", 0.8, 0.90), (3.0, "C5", 0.7, 0.82)],
            [(0.0, "A4", 0.7, 0.82), (1.0, "C5", 0.7, 0.84), (2.0, "F#4", 0.8, 0.78), (3.0, "A4", 0.7, 0.80)],
            [(0.0, "G4", 0.6, 0.82), (1.0, "B4", 0.7, 0.86), (2.0, "D#5", 0.8, 0.88), (3.0, "F#5", 0.8, 0.90)],
            [(0.0, "E5", 1.4, 0.90), (2.5, "B4", 0.8, 0.76)],
        ]),
        climax_lead=(
            (0, 0.0, "E5", 1.2, 0.78), (0, 2.0, "B4", 1.2, 0.74),
            (2, 0.0, "C5", 1.2, 0.78), (2, 2.0, "B4", 1.2, 0.76),
            (4, 0.0, "G5", 1.2, 0.82), (4, 2.0, "E5", 1.2, 0.78),
            (6, 0.0, "F#5", 1.2, 0.82), (6, 2.0, "D#5", 1.4, 0.80),
        ),
        climax_voice="bassoon", groove_style="caper", sfx_family="witty",
        base_freq_hz=note_hz("E4"), swing=0.11, humanize_ms=10.0, reverb_wet=0.18, reverb_room=0.60,
        description="Witty Pink-Panther caper: sneaking string pizzicato, playful chromatic turns, cheeky bassoon & finger snaps.",
    ),

    # 14. FUNKY DISCO BOUNCE — Infectious 4-on-floor Disco & Slap Bass (E Dorian Funk)
    PackProfile(
        pack_id="funky_disco_groove",
        title="Funky Disco Bounce",
        key_name="E Dorian Funk",
        menu_bpm=108.0, menu_bars=8, beats_per_bar=4,
        game_bpm=120.0, game_bars=8, lose_sec=9.0,
        scale_notes=("E4", "F#4", "G4", "A4", "B4", "C#5", "D5", "E5"),
        low_scale=("E2", "F#2", "G2", "A2", "B2", "D3"),
        chords_8bar=(
            ("E3", "G3", "B3", "D4"), ("A2", "G3", "C#4", "E4"),
            ("C3", "G3", "B3", "E4"), ("B2", "F#3", "A3", "D4"),
            ("E3", "G3", "B3", "D4"), ("A2", "G3", "C#4", "E4"),
            ("D3", "A3", "C4", "F#4"), ("B2", "A3", "D#4", "F#4"),
        ),
        game_chords_8bar=(
            ("E3", "G3", "B3", "D4"), ("A2", "G3", "C#4", "E4"),
            ("C3", "G3", "B3", "E4"), ("B2", "F#3", "A3", "D4"),
            ("E3", "G3", "B3", "D4"), ("A2", "G3", "C#4", "E4"),
            ("D3", "F#3", "A3", "C#4"), ("B2", "F#3", "A3", "D4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "E5", 0.5, 0.86), (0.75, "D5", 0.5, 0.80), (1.5, "B4", 0.6, 0.82), (2.5, "G4", 0.6, 0.78), (3.5, "A4", 0.6, 0.80)],
            [(0.5, "C#5", 0.8, 0.84), (1.5, "E5", 0.7, 0.86), (2.5, "A4", 1.0, 0.78)],
            [(0.0, "B4", 0.6, 0.82), (1.0, "E5", 0.6, 0.86), (2.0, "D5", 0.7, 0.82), (3.0, "B4", 0.7, 0.78)],
            [(0.5, "A4", 0.7, 0.78), (1.5, "F#4", 0.8, 0.76), (2.5, "B4", 1.0, 0.82)],
            [(0.0, "E5", 0.6, 0.88), (1.0, "D5", 0.5, 0.82), (2.0, "B4", 0.6, 0.84), (3.0, "C#5", 0.7, 0.84)],
            [(0.5, "E5", 0.8, 0.88), (1.5, "G5", 0.8, 0.90), (2.5, "E5", 0.9, 0.82)],
            [(0.0, "D5", 0.6, 0.84), (1.0, "B4", 0.6, 0.80), (2.0, "A4", 0.7, 0.78), (3.0, "G4", 0.7, 0.76)],
            [(0.0, "E4", 1.3, 0.86), (2.5, "B4", 0.9, 0.80)],
        ]),
        menu_lead=(
            (1, 2.0, "E5", 0.8, 0.78), (1, 3.0, "G5", 0.9, 0.82),
            (3, 2.0, "F#5", 0.8, 0.78), (3, 3.0, "D#5", 0.9, 0.76),
            (5, 2.0, "E5", 0.8, 0.80), (5, 3.0, "A5", 0.9, 0.84),
        ),
        menu_lead_voice="funk_horn",
        game_melody=_make_standard_8bar_events([
            [(0.0, "B4", 0.5, 0.86), (0.75, "D5", 0.5, 0.82), (1.5, "E5", 0.6, 0.88), (2.5, "G5", 0.6, 0.90), (3.5, "E5", 0.45, 0.82)],
            [(0.5, "C#5", 0.7, 0.84), (1.5, "A4", 0.6, 0.78), (2.5, "E5", 0.9, 0.86)],
            [(0.0, "B4", 0.5, 0.84), (1.0, "D5", 0.5, 0.82), (2.0, "E5", 0.6, 0.86), (3.0, "G5", 0.7, 0.88)],
            [(0.5, "F#5", 0.7, 0.86), (1.5, "D5", 0.7, 0.80), (2.5, "B4", 0.9, 0.82)],
            [(0.0, "E5", 0.5, 0.88), (0.75, "E5", 0.45, 0.80), (1.5, "G5", 0.6, 0.90), (2.5, "A5", 0.7, 0.92), (3.5, "G5", 0.45, 0.84)],
            [(0.5, "E5", 0.7, 0.86), (1.5, "C#5", 0.6, 0.82), (2.5, "A4", 0.9, 0.80)],
            [(0.0, "D5", 0.6, 0.86), (1.0, "E5", 0.6, 0.86), (2.0, "F#5", 0.7, 0.88), (3.0, "E5", 0.7, 0.84)],
            [(0.0, "D5", 0.8, 0.84), (1.5, "B4", 0.7, 0.80), (2.5, "E5", 1.1, 0.88)],
        ]),
        climax_lead=(
            (0, 0.0, "E5", 1.0, 0.82), (0, 2.0, "G5", 1.1, 0.86),
            (2, 0.0, "A5", 1.0, 0.88), (2, 2.0, "F#5", 1.1, 0.84),
            (4, 0.0, "E5", 1.0, 0.84), (4, 2.0, "B5", 1.1, 0.90),
            (6, 0.0, "A5", 1.0, 0.86), (6, 2.0, "F#5", 1.2, 0.84),
        ),
        climax_voice="funk_horn", groove_style="disco", sfx_family="funk",
        base_freq_hz=note_hz("E4"), swing=0.04, humanize_ms=6.0, reverb_wet=0.18, reverb_room=0.62, sidechain=0.28,
        description="Infectious disco funk bounce: Karplus-Strong slap bass, chicka-wah clavinet strums & party horn punches.",
    ),

    # 15. THEME TET — Lunar Fireworks / Tết Sum Vầy (D Major Xuân Pentatonic)
    PackProfile(
        pack_id="theme_tet_xuan",
        title="Tết Sum Vầy",
        key_name="D Major Xuân Pentatonic",
        menu_bpm=92.0, menu_bars=8, beats_per_bar=4,
        game_bpm=108.0, game_bars=8, lose_sec=9.5,
        scale_notes=("D4", "E4", "F#4", "A4", "B4", "D5", "E5", "F#5"),
        low_scale=("D3", "B2", "G2", "A2", "D3", "G2", "E2", "A2"),
        chords_8bar=(
            ("D3", "A3", "F#4"), ("B2", "F#3", "D4"), ("G2", "D3", "B3"), ("A2", "E3", "C#4"),
            ("D3", "A3", "F#4"), ("G2", "D3", "B3"), ("E3", "B3", "G4"), ("A2", "E3", "A3"),
        ),
        game_chords_8bar=(
            ("D3", "A3", "D4"), ("B2", "F#3", "D4"), ("G2", "D3", "B3"), ("A2", "E3", "A3"),
            ("D3", "A3", "D4"), ("G2", "D3", "B3"), ("E3", "B3", "G4"), ("A2", "E3", "A3"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "F#4", 0.75, 0.80), (0.75, "A4", 0.75, 0.78), (1.5, "B4", 1.0, 0.84), (2.5, "A4", 1.0, 0.78)],
            [(0.0, "F#4", 1.0, 0.80), (1.0, "E4", 0.75, 0.74), (2.0, "D4", 1.5, 0.82)],
            [(0.0, "E4", 0.75, 0.78), (0.75, "F#4", 0.75, 0.80), (1.5, "A4", 1.0, 0.84), (2.5, "B4", 1.0, 0.82)],
            [(0.0, "A4", 1.5, 0.82), (2.0, "E4", 1.25, 0.72)],
            [(0.0, "A4", 0.75, 0.82), (0.75, "B4", 0.75, 0.84), (1.5, "D5", 1.0, 0.88), (2.5, "B4", 0.75, 0.82), (3.25, "A4", 0.75, 0.78)],
            [(0.0, "B4", 1.0, 0.84), (1.0, "A4", 0.75, 0.78), (2.0, "F#4", 1.4, 0.80)],
            [(0.0, "E4", 0.75, 0.78), (1.0, "F#4", 0.75, 0.80), (2.0, "A4", 1.0, 0.84), (3.0, "E4", 0.8, 0.76)],
            [(0.0, "F#4", 1.0, 0.82), (1.0, "E4", 0.8, 0.76), (2.0, "D4", 1.8, 0.86)],
        ]),
        menu_lead=(
            (1, 2.0, "A4", 1.6, 0.68),
            (3, 1.5, "B4", 1.0, 0.70), (3, 2.5, "A4", 1.3, 0.68),
            (5, 2.0, "D5", 1.6, 0.72),
            (7, 1.5, "F#4", 0.9, 0.68), (7, 2.5, "D4", 1.4, 0.72),
        ),
        menu_lead_voice="dan_bau",
        game_melody=_make_standard_8bar_events([
            [(0.0, "A4", 0.6, 0.82), (0.5, "A4", 0.5, 0.76), (1.0, "B4", 0.8, 0.84), (2.0, "A4", 0.7, 0.80), (3.0, "F#4", 0.8, 0.78)],
            [(0.0, "E4", 0.7, 0.78), (1.0, "F#4", 0.7, 0.80), (2.0, "D4", 1.2, 0.82)],
            [(0.0, "B4", 0.6, 0.84), (0.5, "B4", 0.5, 0.78), (1.0, "D5", 0.8, 0.86), (2.0, "B4", 0.7, 0.80), (3.0, "A4", 0.8, 0.80)],
            [(0.0, "F#4", 0.8, 0.80), (1.0, "A4", 0.8, 0.82), (2.0, "E4", 1.2, 0.78)],
            [(0.0, "D4", 0.6, 0.78), (0.5, "E4", 0.5, 0.76), (1.0, "F#4", 0.8, 0.82), (2.0, "A4", 0.8, 0.84), (3.0, "B4", 0.8, 0.84)],
            [(0.0, "D5", 0.9, 0.86), (1.0, "B4", 0.7, 0.80), (2.0, "A4", 1.2, 0.82)],
            [(0.0, "E4", 0.7, 0.78), (1.0, "F#4", 0.7, 0.80), (2.0, "A4", 0.8, 0.84), (3.0, "F#4", 0.7, 0.78)],
            [(0.0, "E4", 0.8, 0.78), (1.0, "F#4", 0.7, 0.80), (2.0, "D4", 1.4, 0.86)],
        ]),
        climax_lead=(
            (0, 1.0, "D5", 1.4, 0.74), (1, 1.0, "B4", 1.5, 0.72),
            (2, 1.0, "E5", 1.4, 0.76), (3, 1.0, "A4", 1.5, 0.70),
            (4, 1.0, "D5", 1.4, 0.76), (5, 1.0, "E5", 1.5, 0.78),
            (6, 1.0, "D5", 1.2, 0.74), (7, 0.0, "B4", 1.0, 0.72), (7, 1.5, "D5", 1.6, 0.78),
        ),
        climax_voice="dizi", groove_style="tet_xuan", sfx_family="tet_xuan",
        base_freq_hz=note_hz("D4"), swing=0.0, humanize_ms=7.0, reverb_wet=0.20, reverb_room=0.66,
        description="Warm Lunar New Year festival: silk Guzheng/Đàn Tranh, singing Đàn Bầu, airy bamboo flute, warm festival drums & crisp paper firecrackers.",
    ),

    # 16. THEME CHRISTMAS — Christmas Jingle / Giáng Sinh An Lành (F Major Cozy Holiday)
    PackProfile(
        pack_id="theme_christmas_noel",
        title="Giáng Sinh An Lành",
        key_name="F Major Festive",
        menu_bpm=96.0, menu_bars=8, beats_per_bar=4,
        game_bpm=112.0, game_bars=8, lose_sec=9.5,
        scale_notes=("F4", "G4", "A4", "Bb4", "C5", "D5", "E5", "F5"),
        low_scale=("F2", "F2", "F2", "F2", "Bb2", "F2", "G2", "C3"),
        chords_8bar=(
            ("F3", "A3", "C4"), ("F3", "A3", "C4"), ("F3", "A3", "C4"), ("F3", "A3", "C4"),
            ("Bb2", "F3", "D4"), ("F3", "A3", "C4"), ("G2", "D3", "F3", "B3"), ("C3", "G3", "Bb3", "E4"),
        ),
        game_chords_8bar=(
            ("F3", "A3", "C4"), ("F3", "A3", "C4"), ("G2", "D3", "Bb3"), ("F3", "A3", "C4"),
            ("C3", "G3", "Bb3"), ("F3", "A3", "C4"), ("Bb2", "F3", "D4"), ("C3", "G3", "E4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "A4", 0.85, 0.80), (1.0, "A4", 0.85, 0.78), (2.0, "A4", 1.65, 0.84)],
            [(0.0, "A4", 0.85, 0.80), (1.0, "A4", 0.85, 0.78), (2.0, "A4", 1.65, 0.84)],
            [(0.0, "A4", 0.85, 0.82), (1.0, "C5", 0.85, 0.86), (2.0, "F4", 1.15, 0.80), (3.25, "G4", 0.65, 0.78)],
            [(0.0, "A4", 2.6, 0.86)],
            [(0.0, "Bb4", 0.85, 0.84), (1.0, "Bb4", 0.85, 0.82), (2.0, "Bb4", 1.15, 0.84), (3.25, "Bb4", 0.65, 0.80)],
            [(0.0, "Bb4", 0.85, 0.82), (1.0, "A4", 0.85, 0.80), (2.0, "A4", 0.85, 0.80), (3.0, "A4", 0.85, 0.78)],
            [(0.0, "A4", 0.85, 0.82), (1.0, "G4", 0.85, 0.80), (2.0, "G4", 0.85, 0.78), (3.0, "A4", 0.85, 0.82)],
            [(0.0, "G4", 1.7, 0.82), (2.0, "C5", 1.6, 0.86)],
        ]),
        menu_lead=(
            (1, 2.0, "C5", 1.8, 0.60), (3, 1.0, "C5", 2.4, 0.64),
            (5, 2.0, "C5", 1.8, 0.62), (7, 2.0, "G4", 1.6, 0.64),
        ),
        menu_lead_voice="strings",
        game_melody=_make_standard_8bar_events([
            [(0.0, "C5", 1.2, 0.84), (1.5, "Bb4", 0.45, 0.78), (2.0, "A4", 0.85, 0.82), (3.0, "G4", 0.85, 0.78)],
            [(0.0, "F4", 0.85, 0.80), (1.0, "G4", 0.85, 0.80), (2.0, "A4", 0.85, 0.82), (3.0, "F4", 0.85, 0.78)],
            [(0.0, "G4", 0.42, 0.78), (0.5, "A4", 0.42, 0.80), (1.0, "Bb4", 0.42, 0.82), (1.5, "G4", 0.42, 0.78), (2.0, "A4", 1.15, 0.84), (3.5, "G4", 0.45, 0.78)],
            [(0.0, "F4", 0.85, 0.80), (1.0, "E4", 0.85, 0.76), (2.0, "F4", 1.5, 0.84)],
            [(0.0, "G4", 1.2, 0.82), (1.5, "A4", 0.45, 0.78), (2.0, "Bb4", 0.85, 0.84), (3.0, "G4", 0.85, 0.78)],
            [(0.0, "A4", 1.2, 0.84), (1.5, "Bb4", 0.45, 0.80), (2.0, "C5", 0.85, 0.86), (3.0, "G4", 0.85, 0.78)],
            [(0.0, "A4", 0.45, 0.80), (0.5, "Bb4", 0.45, 0.82), (1.0, "C5", 0.85, 0.86), (2.0, "D5", 0.85, 0.88), (3.0, "C5", 0.85, 0.82)],
            [(0.0, "Bb4", 0.85, 0.82), (1.0, "A4", 0.85, 0.80), (2.0, "G4", 1.3, 0.82)],
        ]),
        climax_lead=(
            (0, 0.0, "F5", 1.8, 0.72), (1, 0.0, "C5", 1.8, 0.70),
            (2, 0.0, "D5", 1.8, 0.74), (3, 0.0, "C5", 1.8, 0.72),
            (4, 0.0, "E5", 1.8, 0.74), (5, 0.0, "F5", 1.8, 0.76),
            (6, 0.0, "D5", 1.8, 0.74), (7, 0.0, "E5", 1.8, 0.76),
        ),
        climax_voice="strings", groove_style="christmas_noel", sfx_family="christmas_noel",
        base_freq_hz=note_hz("F4"), swing=0.03, humanize_ms=7.0, reverb_wet=0.22, reverb_room=0.70,
        description="Cozy classic Christmas: warm celesta Jingle Bells & Deck the Halls motifs, felt piano, velvet sleigh bells & cathedral chimes.",
    ),

    # 17. THEME HALLOWEEN — Halloween Spooky / Đêm Hội Ma Quái (D Harmonic Minor Whimsical Cartoon)
    PackProfile(
        pack_id="theme_halloween_party",
        title="Đêm Hội Ma Quái",
        key_name="D Harmonic Minor",
        menu_bpm=94.0, menu_bars=8, beats_per_bar=4,
        game_bpm=108.0, game_bars=8, lose_sec=9.5,
        scale_notes=("D4", "E4", "F4", "G#4", "A4", "Bb4", "C#5", "D5"),
        low_scale=("D2", "A2", "G2", "A2", "D2", "Bb2", "E2", "A2"),
        chords_8bar=(
            ("D3", "F3", "A3"), ("A2", "E3", "C#4"), ("G2", "D3", "Bb3"), ("A2", "E3", "C#4"),
            ("D3", "F3", "A3"), ("Bb2", "F3", "D4"), ("G2", "D3", "Bb3"), ("A2", "E3", "C#4"),
        ),
        game_chords_8bar=(
            ("D3", "F3", "A3"), ("A2", "E3", "C#4"), ("D3", "F3", "A3"), ("A2", "E3", "C#4"),
            ("G2", "D3", "Bb3"), ("D3", "F3", "A3"), ("E3", "G3", "Bb3"), ("A2", "E3", "C#4"),
        ),
        menu_motif=_make_standard_8bar_events([
            [(0.0, "D4", 0.7, 0.80), (1.0, "F4", 0.7, 0.78), (2.0, "A4", 0.8, 0.84), (3.0, "Bb4", 0.7, 0.82)],
            [(0.0, "A4", 1.2, 0.82), (1.5, "G#4", 0.6, 0.76), (2.25, "A4", 1.1, 0.80)],
            [(0.0, "Bb4", 0.7, 0.82), (1.0, "A4", 0.7, 0.78), (2.0, "G4", 0.8, 0.80), (3.0, "F4", 0.7, 0.78)],
            [(0.0, "E4", 1.0, 0.78), (1.0, "G4", 0.8, 0.76), (2.0, "A4", 1.3, 0.82)],
            [(0.0, "D5", 0.7, 0.84), (0.75, "C#5", 0.5, 0.76), (1.5, "D5", 0.7, 0.84), (2.5, "A4", 0.9, 0.80)],
            [(0.0, "Bb4", 0.9, 0.84), (1.0, "A4", 0.7, 0.78), (2.0, "F4", 1.3, 0.80)],
            [(0.0, "G4", 0.7, 0.80), (1.0, "F4", 0.7, 0.78), (2.0, "E4", 0.8, 0.80), (3.0, "C#4", 0.8, 0.76)],
            [(0.0, "E4", 0.7, 0.78), (1.0, "A4", 0.7, 0.82), (2.0, "D4", 1.6, 0.86)],
        ]),
        menu_lead=(
            (1, 2.25, "E5", 1.2, 0.58),
            (3, 2.0, "C#5", 1.3, 0.58),
            (5, 2.0, "D5", 1.4, 0.60),
        ),
        menu_lead_voice="theremin",
        game_melody=_make_standard_8bar_events([
            [(0.0, "D4", 0.45, 0.80), (0.5, "E4", 0.45, 0.76), (1.0, "F4", 0.45, 0.82), (1.5, "G4", 0.45, 0.78), (2.0, "A4", 0.45, 0.84), (2.5, "F4", 0.45, 0.78), (3.0, "A4", 0.85, 0.86)],
            [(0.0, "G#4", 0.45, 0.80), (0.5, "E4", 0.45, 0.76), (1.0, "G#4", 0.80, 0.82), (2.0, "G4", 0.45, 0.78), (2.5, "E4", 0.45, 0.74), (3.0, "G4", 0.80, 0.80)],
            [(0.0, "D4", 0.45, 0.80), (0.5, "E4", 0.45, 0.76), (1.0, "F4", 0.45, 0.82), (1.5, "G4", 0.45, 0.78), (2.0, "A4", 0.45, 0.84), (2.5, "F4", 0.45, 0.78), (3.0, "A4", 0.85, 0.86)],
            [(0.0, "D5", 0.5, 0.86), (0.5, "C#5", 0.45, 0.78), (1.0, "A4", 0.85, 0.82), (2.0, "E4", 1.2, 0.78)],
            [(0.0, "G4", 0.5, 0.82), (0.5, "A4", 0.45, 0.78), (1.0, "Bb4", 0.8, 0.86), (2.0, "A4", 0.7, 0.80), (3.0, "G4", 0.8, 0.78)],
            [(0.0, "F4", 0.5, 0.82), (0.5, "G4", 0.45, 0.78), (1.0, "A4", 0.85, 0.86), (2.0, "F4", 1.2, 0.80)],
            [(0.0, "E4", 0.5, 0.80), (0.5, "F4", 0.45, 0.78), (1.0, "G4", 0.7, 0.82), (2.0, "A4", 0.7, 0.84), (3.0, "C#5", 0.8, 0.84)],
            [(0.0, "A4", 0.7, 0.82), (1.0, "E4", 0.7, 0.76), (2.0, "D4", 1.4, 0.86)],
        ]),
        climax_lead=(
            (0, 0.0, "D5", 1.6, 0.70), (1, 0.0, "C#5", 1.6, 0.68),
            (2, 0.0, "D5", 1.6, 0.72), (3, 0.0, "E5", 1.6, 0.72),
            (4, 0.0, "Bb4", 1.6, 0.70), (5, 0.0, "A4", 1.6, 0.70),
            (6, 0.0, "G4", 1.6, 0.70), (7, 0.0, "A4", 1.8, 0.74),
        ),
        climax_voice="organ", groove_style="halloween_party", sfx_family="halloween_party",
        base_freq_hz=note_hz("D4"), swing=0.04, humanize_ms=9.0, reverb_wet=0.22, reverb_room=0.70,
        description="Whimsical cartoon Halloween: warm haunted music-box celesta & marimba, sneaking minor bounce, muted pizzicato, gothic organ & silky ghost whistle.",
    ),
]


# =============================================================================
# INSTRUMENT VOICE DISPATCH (PHYSICAL MODELING PER PACK)
# =============================================================================

def chord_voice_for(pk: PackProfile) -> Callable[[float, float, float, int], np.ndarray]:
    g = pk.groove_style
    if g == "tet_xuan":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.62, damping=0.993, pluck_pos=0.30, body_hz=260.0, body_db=4.2, vel=v, seed=sd)
    if g in ("festival", "epic"):
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.68, damping=0.994, pluck_pos=0.26, body_hz=280.0, body_db=4.2, vel=v, seed=sd)
    if g in ("lofi", "jazz", "hiphop"):
        return lambda f, d, v, sd: inst_rhodes_lush(f, d, vel=v, trem_hz=2.4 if g != "hiphop" else 0.0, seed=sd)
    if g == "halloween_party":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.58, damping=0.986, pluck_pos=0.28, body_hz=310.0, body_db=3.2, vel=v, seed=sd)
    if g == "waltz":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.64, damping=0.990, pluck_pos=0.25, body_hz=350.0, body_db=3.0, vel=v, seed=sd)
    if g == "aurora":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.68, damping=0.996, pluck_pos=0.35, body_hz=260.0, body_db=3.0, vel=v, seed=sd)
    if g in ("healing", "christmas_noel"):
        return lambda f, d, v, sd: inst_piano_rich(f, d, vel=v * 0.85, felt=True, seed=sd)
    if g == "bossa":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.62, damping=0.993, pluck_pos=0.33, body_hz=210.0, body_db=4.5, vel=v, seed=sd)
    if g == "comedy":
        return lambda f, d, v, sd: inst_piano_rich(f, d, vel=v * 0.85, felt=False, seed=sd)
    if g == "ballad":
        return lambda f, d, v, sd: inst_piano_rich(f, d, vel=v, felt=False, seed=sd)
    if g == "caper":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.55, damping=0.980, pluck_pos=0.30, body_hz=240.0, body_db=3.5, vel=v, seed=sd)
    if g == "disco":
        return lambda f, d, v, sd: inst_wah_clav_guitar(f, d, vel=v, muted=True, seed=sd)
    return lambda f, d, v, sd: inst_chiptune_pulse(f, d, duty=0.125, vel=v * 0.7)


def motif_voice_for(pk: PackProfile) -> Callable[[float, float, float, int], np.ndarray]:
    g = pk.groove_style
    if g == "tet_xuan":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.70, damping=0.994, pluck_pos=0.26, body_hz=300.0, body_db=4.5, vel=v, seed=sd)
    if g == "festival":
        return lambda f, d, v, sd: butter_filter(
            ks_string(f, d, brightness=0.62, damping=0.995, pluck_pos=0.30, body_hz=310.0, body_db=4.8, vel=v, seed=sd),
            4200.0, "low", 2,
        )
    if g == "christmas_noel":
        return lambda f, d, v, sd: inst_glockenspiel_noel(f, d, vel=v)
    if g == "halloween_party":
        return lambda f, d, v, sd: butter_filter(
            0.62 * inst_marimba_xylo(f, d, vel=v, bright=0.42, seed=sd)
            + 0.42 * inst_celesta_bell(f, d, vel=v * 0.85, spooky=True),
            4600.0, "low", 2,
        )
    if g == "epic":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.72, damping=0.993, pluck_pos=0.24, body_hz=290.0, body_db=4.8, vel=v, seed=sd)
    if g == "lofi":
        return lambda f, d, v, sd: inst_rhodes_lush(f, d, vel=v, trem_hz=2.8, seed=sd)
    if g == "waltz":
        return lambda f, d, v, sd: butter_filter(inst_celesta_bell(f, d, vel=v, spooky=True), 4800.0, "low", 2)
    if g == "aurora":
        return lambda f, d, v, sd: inst_glass_harp(f, d, vel=v)
    if g == "healing":
        return lambda f, d, v, sd: inst_singing_bowl(f, d, vel=v)
    if g == "bossa":
        return lambda f, d, v, sd: inst_kalimba_wood(f, d, vel=v, seed=sd)
    if g == "ballad":
        return lambda f, d, v, sd: inst_piano_rich(f, d, vel=v, felt=False, seed=sd)
    if g == "jazz":
        return lambda f, d, v, sd: inst_vibraphone_lush(f, d, vel=v)
    if g == "chiptune":
        return lambda f, d, v, sd: inst_chiptune_pulse(f, d, duty=0.25, vel=v)
    if g == "hiphop":
        return lambda f, d, v, sd: inst_rhodes_lush(f, d, vel=v, trem_hz=0.0, seed=sd)
    if g == "comedy":
        return lambda f, d, v, sd: butter_filter(inst_marimba_xylo(f, d, vel=v, bright=0.58, seed=sd), 4600.0, "low", 2)
    if g == "caper":
        return lambda f, d, v, sd: ks_string(f, d, brightness=0.66, damping=0.986, pluck_pos=0.28, body_hz=260.0, body_db=4.5, vel=v, seed=sd)
    return lambda f, d, v, sd: inst_wah_clav_guitar(f, d, vel=v, muted=False, seed=sd)


def bass_voice_for(pk: PackProfile, f: float, dur: float, vel: float = 0.85, pop: bool = False, seed: int = 7) -> np.ndarray:
    g = pk.groove_style
    if g in ("jazz", "lofi", "bossa", "caper", "christmas_noel"):
        return inst_upright_bass_ks(f, dur, vel=vel, seed=seed)
    if g == "disco":
        return inst_slap_bass_ks(f, dur, vel=vel, pop=pop, seed=seed)
    if g == "hiphop":
        return inst_808_glide(f, f * (1.189 if pop else 1.0), dur, vel=vel)
    if g in ("comedy", "halloween_party"):
        return inst_tuba_warm(f, dur, vel=vel)
    if g == "chiptune":
        return inst_chiptune_tri(f, dur, vel=vel)
    if g in ("epic", "tet_xuan"):
        return inst_808_glide(f, f, dur, vel=vel * 0.9) if g == "epic" else inst_upright_bass_ks(f, dur, vel=vel, seed=seed)
    return inst_upright_bass_ks(f, dur, vel=vel * 0.9, seed=seed)


# =============================================================================
# STEREO BGM COMPOSER (7 SEAMLESS, PHASE-LOCKED TRACKS PER PACK)
# =============================================================================

def synth_pack_bgm_tracks(pk: PackProfile) -> Dict[str, Tuple[np.ndarray, float, float]]:
    results: Dict[str, Tuple[np.ndarray, float, float]] = {}
    chord_v = chord_voice_for(pk)
    motif_v = motif_voice_for(pk)
    is_festive_3 = pk.groove_style in ("tet_xuan", "christmas_noel", "halloween_party")
    tail_sec = 2.8

    def swing_offset(beat_off: float, beat_sec: float) -> float:
        # Swing offbeat 8th notes cleanly
        frac = beat_off % 1.0
        if pk.swing > 0.0 and abs(frac - 0.5) < 0.08:
            return (beat_off + pk.swing) * beat_sec
        return beat_off * beat_sec

    # -------------------------------------------------------------------------
    # 1 & 2. MENU & CODEX SANCTUARY (Exact same sample length for phase-lock)
    # -------------------------------------------------------------------------
    m_beat = 60.0 / pk.menu_bpm
    m_bar = pk.beats_per_bar * m_beat
    m_dur = pk.menu_bars * m_bar
    m_loop_smp = int(round(m_dur * SAMPLE_RATE))
    m_tot_smp = m_loop_smp + int(round(tail_sec * SAMPLE_RATE))

    def render_menu(is_codex: bool) -> np.ndarray:
        rng = np.random.default_rng(100 if not is_codex else 200)
        canvas = np.zeros((m_tot_smp, 2), dtype=np.float64)
        kicks: List[float] = []

        if pk.rain_bed > 0.005:
            bed = butter_filter(pink_noise(m_tot_smp, 201 if is_codex else 101), (260.0, 1800.0), "band", 2)
            mix_at_stereo(canvas, np.column_stack((bed, np.roll(bed, 1700))), 0.0, gain=pk.rain_bed * (0.45 if is_codex else 0.78))
        if pk.vinyl > 0.005 and not is_codex:
            crackle = vinyl_crackle_bed(m_tot_smp, density_hz=11.0, seed=303)
            mix_at_stereo(canvas, crackle, 0.0, gain=pk.vinyl * 0.22, pan=0.05)

        for b in range(pk.menu_bars):
            tb = b * m_bar
            ch = list(pk.chords_8bar[b % len(pk.chords_8bar)])
            # Rolled / strummed harmonic bed (chiptune gets authentic 50Hz chord arp!)
            if pk.groove_style == "chiptune":
                mix_at_stereo(canvas, inst_chiptune_arp(ch, m_bar * 0.92, vel=0.58 if is_codex else 0.72), tb, gain=0.22, pan=-0.28)
            else:
                render_rolled_chord(
                    canvas, ch, tb, m_bar * 0.96, chord_v,
                    roll_ms=34.0 if pk.groove_style in ("healing", "aurora", "ballad") else 22.0,
                    gain=0.28 if is_codex else 0.36, vel=0.66 if is_codex else 0.78,
                    pan_center=-0.10, pan_spread=0.45, seed=b * 19 + 5,
                )

            # Warm root anchor in menu (always locked to the bar's chord root!)
            f0_m = note_hz(ch[0])
            m_root_hz = f0_m * 0.5 if f0_m > 145.0 else f0_m
            mix_at_stereo(canvas, bass_voice_for(pk, m_root_hz, m_bar * 0.72, vel=0.68, seed=b + 10), tb, gain=0.28 if is_codex else 0.34, pan=0.0)

            # Genre pocket percussion on Menu (skip in Codex so Sanctuary feels calm)
            if not is_codex:
                g = pk.groove_style
                if g == "hiphop":
                    mix_at_stereo(canvas, drum_kick("hiphop"), tb, gain=0.42)
                    mix_at_stereo(canvas, drum_kick("hiphop"), tb + 2.5 * m_beat, gain=0.34)
                    kicks.extend([tb, tb + 2.5 * m_beat])
                    mix_at_stereo(canvas, drum_snare("hiphop", b), tb + 1.0 * m_beat, gain=0.26, pan=0.05)
                    mix_at_stereo(canvas, drum_snare("hiphop", b + 10), tb + 3.0 * m_beat, gain=0.28, pan=-0.05)
                    if b in (3, 7):
                        mix_at_stereo(canvas, fx_vinyl_scratch(0.18, up=(b == 3), seed=b + 50), tb + 3.5 * m_beat, gain=0.24, pan=0.25)
                elif g == "lofi":
                    mix_at_stereo(canvas, drum_kick("lofi"), tb, gain=0.32)
                    mix_at_stereo(canvas, drum_kick("lofi"), tb + 2.5 * m_beat, gain=0.26)
                    mix_at_stereo(canvas, drum_snare("rim", b), tb + 1.0 * m_beat, gain=0.18, pan=0.14)
                    mix_at_stereo(canvas, drum_snare("rim", b + 9), tb + 3.0 * m_beat, gain=0.20, pan=-0.12)
                elif g == "jazz":
                    mix_at_stereo(canvas, drum_snare("brush", b), tb + 1.0 * m_beat, gain=0.20, pan=0.22)
                    mix_at_stereo(canvas, drum_snare("brush", b + 5), tb + 3.0 * m_beat, gain=0.22, pan=0.22)
                elif g == "comedy":
                    mix_at_stereo(canvas, drum_kick("disco"), tb, gain=0.28)
                    mix_at_stereo(canvas, drum_snare("rim", b), tb + 1.0 * m_beat, gain=0.22, pan=0.16)
                    mix_at_stereo(canvas, drum_snare("rim", b + 5), tb + 3.0 * m_beat, gain=0.22, pan=-0.16)
                    if b in (3, 7):
                        mix_at_stereo(canvas, fx_rubber_boing(235.0, 0.24), tb + 3.25 * m_beat, gain=0.24, pan=0.28)
                elif g == "caper":
                    mix_at_stereo(canvas, fx_finger_snap(b + 1), tb + 1.0 * m_beat, gain=0.26, pan=0.25)
                    mix_at_stereo(canvas, fx_finger_snap(b + 11), tb + 3.0 * m_beat, gain=0.26, pan=-0.25)
                elif g == "disco":
                    mix_at_stereo(canvas, drum_kick("disco"), tb, gain=0.34)
                    mix_at_stereo(canvas, drum_kick("disco"), tb + 2.0 * m_beat, gain=0.30)
                    mix_at_stereo(canvas, drum_hat(False, False, b), tb + 1.5 * m_beat, gain=0.16, pan=0.24)
                    mix_at_stereo(canvas, drum_hat(False, False, b + 8), tb + 3.5 * m_beat, gain=0.16, pan=-0.24)
                elif g == "bossa":
                    for cl in (0.0, 1.5, 3.0):
                        mix_at_stereo(canvas, drum_snare("rim", b + int(cl * 2)), tb + cl * m_beat, gain=0.15, pan=0.18)
                elif g == "tet_xuan":
                    mix_at_stereo(canvas, drum_kick("warm"), tb, gain=0.26)
                    mix_at_stereo(canvas, drum_snare("rim", b), tb + 2.0 * m_beat, gain=0.14, pan=0.16)
                    if b == 4:
                        mix_at_stereo(canvas, drum_lion_cymbal(0.45, b + 5), tb, gain=0.11, pan=0.22)
                    if b == 7:
                        mix_at_stereo(canvas, fx_tet_firecracker(0.36, pops=5, seed=b + 80), tb + 3.0 * m_beat, gain=0.14, pan=-0.18)
                elif g == "christmas_noel":
                    for sb in (1, 3):
                        mix_at_stereo(canvas, fx_sleigh_bells(0.11, 0.58, b * 4 + sb), tb + sb * m_beat, gain=0.11, pan=0.22 if sb == 1 else -0.22)
                    if b in (0, 4):
                        mix_at_stereo(canvas, inst_tubular_bell(note_hz("F4"), 2.2, 0.72), tb, gain=0.18, pan=-0.22)
                elif g == "halloween_party":
                    mix_at_stereo(canvas, drum_kick("lofi"), tb, gain=0.28)
                    mix_at_stereo(canvas, drum_snare("rim", b), tb + 2.0 * m_beat, gain=0.14, pan=0.16)
                    if b == 3:
                        mix_at_stereo(canvas, fx_skeleton_rattle(0.16, b + 9), tb + 3.0 * m_beat, gain=0.14, pan=0.24)
                    if b == 7:
                        mix_at_stereo(canvas, fx_owl_hoot(0.45), tb + 2.5 * m_beat, gain=0.16, pan=0.24)

        # Menu melodic motif with micro-timing & velocity humanization
        for b_i, off_b, nm, d_b, vel in pk.menu_motif:
            if is_codex and b_i % 2 == 1:
                continue  # More peaceful negative space in Sanctuary
            jit = rng.uniform(-pk.humanize_ms, pk.humanize_ms) * 0.001
            t_ev = b_i * m_bar + swing_offset(off_b, m_beat) + jit
            v_eff = vel * (0.72 if is_codex else 1.0) * rng.uniform(0.92, 1.06)
            pan_m = 0.14 * math.sin(b_i * 0.9 + off_b)
            mix_at_stereo(canvas, motif_v(note_hz(nm), max(0.18, d_b * m_beat), v_eff, b_i * 17 + int(off_b * 4)), t_ev, gain=0.26 if is_codex else 0.34, pan=pan_m)

        # Expressive continuous singing lead phrases (only in Menu)
        if not is_codex and pk.menu_lead:
            lead_events = [
                (b_i * m_bar + swing_offset(off_b, m_beat), d_b * m_beat, nm, vel)
                for (b_i, off_b, nm, d_b, vel) in pk.menu_lead
            ]
            render_legato_phrase(canvas, lead_events, pk.menu_lead_voice, gain=0.20 if is_festive_3 else 0.25, pan=0.18, seed=404)

        if kicks and pk.sidechain > 0.01:
            canvas = apply_sidechain_pump(canvas, kicks, depth=pk.sidechain * 0.65, release_sec=0.16)
        canvas = apply_stereo_chorus(canvas, depth_ms=2.2, rate_hz=0.35, mix=0.16 if pk.groove_style != "chiptune" else 0.0)
        canvas = apply_stereo_reverb(canvas, wet=pk.reverb_wet * (1.15 if is_codex else 1.0), room=pk.reverb_room, damp=0.40)
        looped = wrap_seamless_loop_stereo(canvas, m_loop_smp)
        return finalize_bgm_stereo(
            looped,
            target_rms_db=-23.0 if is_codex else (-19.8 if pk.groove_style == "healing" else -19.2),
            slot_dip_db=0.0 if is_codex else -1.5,
            lp_hz=6200.0 if is_codex else 7400.0,
        )

    results["BGM_MENU_ZEN"] = (render_menu(False), pk.menu_bpm, m_dur)
    results["BGM_CODEX_SANCTUARY"] = (render_menu(True), pk.menu_bpm, m_dur)

    # -------------------------------------------------------------------------
    # 3, 4, 5. GAME FLOW, STEM CLIMAX, STEM DANGER (EXACT SAME sample count!)
    # -------------------------------------------------------------------------
    g_beat = 60.0 / pk.game_bpm
    g_bar = pk.beats_per_bar * g_beat
    g_dur = pk.game_bars * g_bar
    g_loop_smp = int(round(g_dur * SAMPLE_RATE))
    g_tot_smp = g_loop_smp + int(round(tail_sec * SAMPLE_RATE))
    rng_g = np.random.default_rng(777)

    flow = np.zeros((g_tot_smp, 2), dtype=np.float64)
    flow_kicks: List[float] = []
    if pk.rain_bed > 0.05:
        bed = butter_filter(pink_noise(g_tot_smp, 305), (300.0, 1750.0), "band", 2)
        mix_at_stereo(flow, np.column_stack((bed, np.roll(bed, 1400))), 0.0, gain=pk.rain_bed * 0.42)
    if pk.vinyl > 0.02:
        mix_at_stereo(flow, vinyl_crackle_bed(g_tot_smp, density_hz=14.0, seed=505), 0.0, gain=pk.vinyl * 0.20)

    g = pk.groove_style
    for b in range(pk.game_bars):
        tb = b * g_bar
        ch = list(pk.game_chords_8bar[b % len(pk.game_chords_8bar)])
        f0_g = note_hz(ch[0])
        root_hz = f0_g * 0.5 if f0_g > 145.0 else f0_g
        fifth_hz = root_hz * 1.498
        f1_c = note_hz(ch[1]) if len(ch) > 1 else root_hz * 1.25
        third_hz = f1_c * 0.5 if f1_c > 190.0 else f1_c

        # Harmonic chord accompaniment per genre
        if g == "chiptune":
            mix_at_stereo(flow, inst_chiptune_arp(ch, g_bar * 0.94, vel=0.68), tb, gain=0.22, pan=-0.26)
        elif g in ("disco", "hiphop"):
            # Funky offbeat chord stabs / Rhodes hits
            stab_beats = (0.0, 1.5, 2.5) if g == "disco" else (0.0, 2.5)
            for sb in stab_beats:
                render_rolled_chord(flow, ch, tb + sb * g_beat, g_beat * 0.65, chord_v, roll_ms=12.0, gain=0.30, vel=0.78, pan_center=-0.18, pan_spread=0.30, seed=b * 31 + int(sb * 4))
        elif g == "waltz":
            # 3/4 Oom-pah-pah waltz accompaniment
            mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.85, vel=0.82, seed=b), tb, gain=0.36)
            render_rolled_chord(flow, ch, tb + g_beat, g_beat * 0.72, chord_v, roll_ms=14.0, gain=0.26, vel=0.72, pan_center=-0.20, pan_spread=0.24, seed=b * 13 + 1)
            render_rolled_chord(flow, ch, tb + 2.0 * g_beat, g_beat * 0.72, chord_v, roll_ms=14.0, gain=0.24, vel=0.66, pan_center=0.20, pan_spread=0.24, seed=b * 13 + 2)
        else:
            render_rolled_chord(flow, ch, tb, g_bar * 0.95, chord_v, roll_ms=22.0, gain=0.30, vel=0.75, pan_center=-0.12, pan_spread=0.40, seed=b * 23)

        # Bass & Groove Engine per beat
        for beat in range(pk.beats_per_bar):
            t_b = tb + beat * g_beat
            if g == "jazz":
                # Chord-tone walking bass: Root -> 3rd -> 5th -> chromatic approach
                walk = (root_hz, third_hz, fifth_hz, root_hz * (0.944 if b % 2 == 0 else 1.059))[beat % 4]
                mix_at_stereo(flow, bass_voice_for(pk, walk, g_beat * 0.92, vel=0.84, seed=b * 4 + beat), t_b, gain=0.42)
                mix_at_stereo(flow, drum_hat(False, False, b * 4 + beat), t_b, gain=0.16, pan=0.24)
                if beat in (1, 3):
                    mix_at_stereo(flow, drum_snare("brush", b + beat), t_b, gain=0.18, pan=-0.18)
                    mix_at_stereo(flow, drum_hat(False, False, 80 + beat), t_b + g_beat * (0.5 + pk.swing), gain=0.13, pan=0.24)
            elif g == "hiphop":
                if beat == 0:
                    mix_at_stereo(flow, drum_kick("hiphop"), t_b, gain=0.56)
                    flow_kicks.append(t_b)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 1.45, vel=0.90, pop=(b % 2 == 1), seed=b), t_b, gain=0.44)
                    if b % 2 == 1:
                        mix_at_stereo(flow, drum_kick("hiphop"), t_b + 0.75 * g_beat, gain=0.42)
                        flow_kicks.append(t_b + 0.75 * g_beat)
                elif beat == 2:
                    mix_at_stereo(flow, drum_kick("hiphop"), t_b + 0.5 * g_beat, gain=0.52)
                    flow_kicks.append(t_b + 0.5 * g_beat)
                    mix_at_stereo(flow, bass_voice_for(pk, fifth_hz, g_beat * 1.15, vel=0.86, pop=True, seed=b + 9), t_b + 0.5 * g_beat, gain=0.40)
                else:
                    mix_at_stereo(flow, drum_snare("hiphop", b * 4 + beat), t_b, gain=0.40, pan=0.04 if beat == 1 else -0.04)
                    if b % 2 == 1 and beat == 3:
                        for sub in range(4):
                            mix_at_stereo(flow, drum_hat(False, False, 120 + sub), t_b + sub * 0.25 * g_beat, gain=0.16, pan=-0.22 + 0.14 * sub)
                mix_at_stereo(flow, drum_hat(False, False, 200 + b * 4 + beat), t_b + (0.5 + pk.swing) * g_beat, gain=0.14, pan=0.22)
            elif g == "disco":
                mix_at_stereo(flow, drum_kick("disco"), t_b, gain=0.48)
                flow_kicks.append(t_b)
                mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.45, vel=0.84, pop=False, seed=b * 4 + beat), t_b, gain=0.36)
                mix_at_stereo(flow, bass_voice_for(pk, root_hz * 2.0, g_beat * 0.38, vel=0.88, pop=True, seed=b * 8 + beat), t_b + 0.5 * g_beat, gain=0.28)
                mix_at_stereo(flow, drum_hat(open_hat=(beat == 2), lofi=False, seed=b * 4 + beat), t_b + 0.5 * g_beat, gain=0.22, pan=0.26)
                if beat in (1, 3):
                    mix_at_stereo(flow, drum_snare("disco", b * 4 + beat), t_b, gain=0.34, pan=-0.06)
            elif g == "bossa":
                # Bossa nova surdo bass (1, 2-and, 3, 4-and) + rimshot clave + congas
                if beat in (0, 2):
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz if beat == 0 else fifth_hz, g_beat * 0.72, vel=0.84, seed=b + beat), t_b, gain=0.36)
                    mix_at_stereo(flow, drum_kick("lofi"), t_b, gain=0.34)
                if beat in (1, 3):
                    mix_at_stereo(flow, drum_snare("rim", b * 4 + beat), t_b + (0.5 if beat == 3 else 0.0) * g_beat, gain=0.22, pan=0.20)
                    mix_at_stereo(flow, drum_conga(high=(beat == 1), seed=b + beat), t_b, gain=0.24, pan=-0.24 if beat == 1 else 0.24)
            elif g == "comedy":
                if beat in (0, 2):
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz if beat == 0 else fifth_hz, g_beat * 0.75, vel=0.88, seed=b), t_b, gain=0.44)
                    mix_at_stereo(flow, drum_kick("disco"), t_b, gain=0.34)
                else:
                    mix_at_stereo(flow, drum_snare("rim", b * 4 + beat), t_b, gain=0.26, pan=0.20 if beat == 1 else -0.20)
            elif g == "caper":
                walk_c = (root_hz, fifth_hz, third_hz, root_hz * 1.059)[beat % 4]
                mix_at_stereo(flow, bass_voice_for(pk, walk_c, g_beat * 0.55, vel=0.80, seed=b + beat), t_b, gain=0.36)
                if beat in (1, 3):
                    mix_at_stereo(flow, fx_finger_snap(b * 4 + beat), t_b, gain=0.30, pan=0.26 if beat == 1 else -0.26)
            elif g == "epic":
                if beat in (0, 2, 3):
                    mix_at_stereo(flow, drum_kick("taiko"), t_b, gain=0.42 if beat == 0 else (0.30 if beat == 2 else 0.24))
                    flow_kicks.append(t_b)
                if beat in (0, 2):
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.9, vel=0.88, seed=b), t_b, gain=0.40)
            elif g == "lofi":
                if beat in (0, 3) if b % 2 == 0 else (0, 2):
                    mix_at_stereo(flow, drum_kick("lofi"), t_b, gain=0.42)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.95, vel=0.80, seed=b), t_b, gain=0.38)
                elif beat in (1, 3):
                    mix_at_stereo(flow, drum_snare("rim", b + beat), t_b, gain=0.22, pan=0.14)
                mix_at_stereo(flow, drum_hat(False, True, b * 4 + beat), t_b + (0.5 + pk.swing) * g_beat, gain=0.14, pan=-0.20)
            elif g == "tet_xuan":
                if beat == 0:
                    mix_at_stereo(flow, drum_kick("warm"), t_b, gain=0.34)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.88, vel=0.82, seed=b), t_b, gain=0.32)
                elif beat == 2:
                    mix_at_stereo(flow, drum_kick("warm"), t_b, gain=0.28)
                    mix_at_stereo(flow, bass_voice_for(pk, fifth_hz, g_beat * 0.78, vel=0.78, seed=b + 4), t_b, gain=0.30)
                else:
                    mix_at_stereo(flow, drum_snare("rim", b * 4 + beat), t_b, gain=0.17, pan=0.18 if beat == 1 else -0.18)
            elif g == "christmas_noel":
                if beat in (0, 2):
                    mix_at_stereo(flow, drum_kick("warm"), t_b, gain=0.30)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz if beat == 0 else fifth_hz, g_beat * 0.85, vel=0.80, seed=b + beat), t_b, gain=0.34)
                else:
                    mix_at_stereo(flow, drum_snare("brush", b * 4 + beat), t_b, gain=0.15, pan=0.16 if beat == 1 else -0.16)
                    mix_at_stereo(flow, fx_sleigh_bells(0.10, 0.55, b * 8 + beat), t_b, gain=0.10, pan=0.22 if beat == 1 else -0.22)
            elif g == "halloween_party":
                if beat in (0, 2):
                    mix_at_stereo(flow, drum_kick("lofi"), t_b, gain=0.34 if beat == 0 else 0.28)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz if beat == 0 else fifth_hz, g_beat * 0.80, vel=0.82, seed=b + beat), t_b, gain=0.38)
                else:
                    mix_at_stereo(flow, drum_snare("rim", b * 4 + beat), t_b, gain=0.18, pan=0.20 if beat == 1 else -0.20)
                mix_at_stereo(flow, drum_hat(False, True, 90 + b * 4 + beat), t_b + (0.5 + pk.swing) * g_beat, gain=0.09, pan=0.16)
            else:
                if beat in (0, 2) and pk.beats_per_bar == 4:
                    mix_at_stereo(flow, drum_kick("warm"), t_b, gain=0.36 if g != "healing" else 0.24)
                    mix_at_stereo(flow, bass_voice_for(pk, root_hz, g_beat * 0.9, vel=0.78, seed=b), t_b, gain=0.34)
                elif beat in (1, 3) and pk.beats_per_bar == 4:
                    mix_at_stereo(flow, drum_hat(False, True, b * 4 + beat), t_b, gain=0.14, pan=0.20 if beat == 1 else -0.20)

        # Bar-4 & Bar-8 playful DJ / cartoon / holiday turnaround fills (gentle headroom)
        if g == "hiphop" and b in (3, 7):
            mix_at_stereo(flow, fx_vinyl_scratch(0.16, up=True, seed=310 + b), tb + 3.5 * g_beat, gain=0.14, pan=0.28)
        elif g == "comedy" and b in (3, 7):
            mix_at_stereo(flow, fx_rubber_boing(245.0, 0.22), tb + 3.5 * g_beat, gain=0.14, pan=-0.26)
        elif g == "tet_xuan":
            if b in (3, 7):
                mix_at_stereo(flow, drum_conga(high=(b == 3), seed=405 + b), tb + 3.5 * g_beat, gain=0.14, pan=0.22)
            if b == 4:
                mix_at_stereo(flow, drum_lion_cymbal(0.42, 410 + b), tb, gain=0.09, pan=0.24)
        elif g == "christmas_noel" and b in (0, 4):
            mix_at_stereo(flow, inst_tubular_bell(note_hz("F4" if b == 0 else "C4"), 1.8, 0.72), tb, gain=0.11, pan=-0.22 if b == 0 else 0.22)
        elif g == "halloween_party":
            if b == 3:
                mix_at_stereo(flow, fx_cauldron_bubble(0.15, 430 + b), tb + 3.0 * g_beat, gain=0.12, pan=-0.22)
            elif b == 7:
                mix_at_stereo(flow, fx_skeleton_rattle(0.14, 440 + b), tb + 3.25 * g_beat, gain=0.13, pan=0.24)

    # Hand-composed Game Flow melody with micro-timing & velocity humanization
    for b_i, off_b, nm, d_b, vel in pk.game_melody:
        jit = rng_g.uniform(-pk.humanize_ms, pk.humanize_ms) * 0.001
        t_ev = b_i * g_bar + swing_offset(off_b, g_beat) + jit
        v_eff = vel * rng_g.uniform(0.92, 1.07)
        pan_m = 0.16 * math.cos(b_i * 0.8 + off_b)
        mix_at_stereo(flow, motif_v(note_hz(nm), max(0.14, d_b * g_beat), v_eff, b_i * 29 + int(off_b * 4)), t_ev, gain=0.31, pan=pan_m)

    if flow_kicks and pk.sidechain > 0.01:
        flow = apply_sidechain_pump(flow, flow_kicks, depth=pk.sidechain, release_sec=0.17)
    flow = apply_stereo_chorus(flow, depth_ms=2.0, rate_hz=0.45, mix=0.14 if g != "chiptune" else 0.0)
    flow = apply_stereo_reverb(flow, wet=pk.reverb_wet * 0.85, room=pk.reverb_room * 0.92, damp=0.42)
    results["BGM_GAME_FLOW"] = (
        finalize_bgm_stereo(
            wrap_seamless_loop_stereo(flow, g_loop_smp),
            target_rms_db=-20.8,
            slot_dip_db=-5.5,
            lp_hz=6800.0,
        ),
        pk.game_bpm,
        g_dur,
    )

    # --- Stem B: Climax Overlay (Synced upper counter-lead + warm soft hats, no duplicate low kicks) ---
    climax = np.zeros((g_tot_smp, 2), dtype=np.float64)
    for b in range(pk.game_bars):
        tb = b * g_bar
        for sub in range(pk.beats_per_bar * 2):
            ts = tb + swing_offset(sub * 0.5, g_beat)
            if g in ("disco", "hiphop"):
                hat_gain = 0.12 if sub % 2 == 0 else 0.06
            elif is_festive_3:
                hat_gain = 0.10 if sub % 2 == 0 else 0.05
            else:
                hat_gain = 0.11 if sub % 2 == 0 else 0.055
            mix_at_stereo(climax, drum_hat(False, True, 400 + b * 8 + sub), ts, gain=hat_gain, pan=0.24 if sub % 2 == 0 else -0.24)
        if g == "hiphop" and b in (3, 7):
            mix_at_stereo(climax, fx_vinyl_scratch(0.18, up=False, seed=570 + b), tb + 3.25 * g_beat, gain=0.15, pan=-0.28)
        elif g == "tet_xuan" and b == 0:
            mix_at_stereo(climax, drum_lion_cymbal(0.45, 590 + b), tb, gain=0.08, pan=-0.24)
        elif g == "halloween_party" and b == 7:
            mix_at_stereo(climax, fx_spooky_theremin(440.0, 587.3, 0.32, 0.65), tb + 3.0 * g_beat, gain=0.10, pan=-0.24)
    climax_events = [
        (b_i * g_bar + swing_offset(off_b, g_beat), d_b * g_beat, nm, vel)
        for (b_i, off_b, nm, d_b, vel) in pk.climax_lead
    ]
    render_legato_phrase(climax, climax_events, pk.climax_voice, gain=0.24 if is_festive_3 else 0.27, pan=0.15, seed=606)
    climax = apply_stereo_reverb(climax, wet=pk.reverb_wet * 0.85, room=0.70, damp=0.42)
    results["BGM_STEM_CLIMAX"] = (
        finalize_bgm_stereo(
            wrap_seamless_loop_stereo(climax, g_loop_smp),
            target_rms_db=-21.8,
            slot_dip_db=-4.5,
            lp_hz=6400.0,
        ),
        pk.game_bpm,
        g_dur,
    )

    # --- Stem C: Danger Overlay (Lub-dub Heartbeat + Tense Sub-Pulse) ---
    danger = np.zeros((g_tot_smp, 2), dtype=np.float64)
    for b in range(pk.game_bars):
        tb = b * g_bar
        for hb in (0.0, 2.0) if pk.beats_per_bar == 4 else (0.0,):
            t_hb = tb + hb * g_beat
            mix_at_stereo(danger, drum_kick("lofi"), t_hb, gain=0.68, pan=0.0)
            mix_at_stereo(danger, drum_kick("lofi"), t_hb + 0.16, gain=0.45, pan=0.0)
        for q in range(pk.beats_per_bar * 2):
            mix_at_stereo(danger, drum_snare("rim", 700 + q), tb + q * 0.5 * g_beat, gain=0.19, pan=-0.28 if q % 2 == 0 else 0.28)
    results["BGM_STEM_DANGER"] = (
        finalize_bgm_stereo(wrap_seamless_loop_stereo(danger, g_loop_smp), target_rms_db=-20.0, slot_dip_db=-3.0),
        pk.game_bpm,
        g_dur,
    )

    # -------------------------------------------------------------------------
    # 6. RESULT WIN LOOP (Warm Celebration Flourish)
    # -------------------------------------------------------------------------
    win_bars = 4
    win_dur = win_bars * g_bar
    win_loop_smp = int(round(win_dur * SAMPLE_RATE))
    win_tot_smp = win_loop_smp + int(round(tail_sec * SAMPLE_RATE))
    win = np.zeros((win_tot_smp, 2), dtype=np.float64)
    for b in range(win_bars):
        tb = b * g_bar
        ch = list(pk.chords_8bar[b % len(pk.chords_8bar)])
        if g == "chiptune":
            mix_at_stereo(win, inst_chiptune_arp(ch, g_bar * 0.94, vel=0.72), tb, gain=0.25, pan=0.0)
        else:
            render_rolled_chord(win, ch, tb, g_bar * 0.98, chord_v, roll_ms=24.0, gain=0.35, vel=0.80, pan_center=0.0, pan_spread=0.42, seed=800 + b)
        for s in range(pk.beats_per_bar):
            nm = pk.scale_notes[(b * 2 + s) % len(pk.scale_notes)]
            mix_at_stereo(win, motif_v(note_hz(nm), g_beat * 1.1, 0.80, 900 + b * 4 + s), tb + s * g_beat, gain=0.30, pan=0.22 * math.sin(s))
    win = apply_stereo_reverb(win, wet=pk.reverb_wet * 1.15, room=0.76, damp=0.38)
    results["BGM_RESULT_WIN_LOOP"] = (
        finalize_bgm_stereo(
            wrap_seamless_loop_stereo(win, win_loop_smp),
            target_rms_db=-19.6,
            lp_hz=7200.0,
        ),
        pk.game_bpm,
        win_dur,
    )

    # -------------------------------------------------------------------------
    # 7. RESULT LOSE AMBIENCE (Reflective Calm Stillness)
    # -------------------------------------------------------------------------
    lose_loop_smp = int(round(pk.lose_sec * SAMPLE_RATE))
    lose_tot_smp = lose_loop_smp + int(round(tail_sec * SAMPLE_RATE))
    lose = np.zeros((lose_tot_smp, 2), dtype=np.float64)
    air_l = butter_filter(pink_noise(lose_tot_smp, 808), (200.0, 1150.0), "band", 2) * 0.12
    mix_at_stereo(lose, np.column_stack((air_l, np.roll(air_l, 1900))), 0.0, gain=1.0)
    ch_l = list(pk.chords_8bar[1])
    render_rolled_chord(lose, ch_l, 0.25, pk.lose_sec * 0.65, chord_v, roll_ms=40.0, gain=0.30, vel=0.68, pan_center=0.0, pan_spread=0.44, seed=910)
    mix_at_stereo(lose, motif_v(note_hz(pk.scale_notes[2]), 2.2, 0.70, 912), 1.5, gain=0.24, pan=-0.16)
    mix_at_stereo(lose, motif_v(note_hz(pk.scale_notes[0]), 2.6, 0.66, 913), pk.lose_sec * 0.52, gain=0.22, pan=0.16)
    lose = apply_stereo_reverb(lose, wet=max(0.28, pk.reverb_wet), room=0.78, damp=0.44)
    results["BGM_RESULT_LOSE_AMBIENCE"] = (
        finalize_bgm_stereo(wrap_seamless_loop_stereo(lose, lose_loop_smp), target_rms_db=-22.5),
        0.0,
        pk.lose_sec,
    )

    return results


# =============================================================================
# GENRE-TAILORED MONO SFX MATRIX (ALL 54 FeedbackIds + VARIANTS = 63 WAVS)
# =============================================================================

MINOR_PENT_PACKS = {
    "moonlit_halloween",
    "samurai_taiko_epic",
    "street_hiphop_koi",
    "cheeky_pizzicato_prank",
    "funky_disco_groove",
    "theme_halloween_party",
}


def pack_sfx_pentatonic_hz(pk: PackProfile) -> List[float]:
    """Build a pure 8-note pentatonic ladder (Major or Minor) rooted at pk.scale_notes[0]."""
    f_root = note_hz(pk.scale_notes[0])
    if pk.pack_id in MINOR_PENT_PACKS:
        semitones = (0, 3, 5, 7, 10, 12, 15, 17)
    else:
        semitones = (0, 2, 4, 7, 9, 12, 14, 16)
    return [f_root * (2.0 ** (st / 12.0)) for st in semitones]


def synth_pack_sfx_matrix(pk: PackProfile) -> Dict[str, np.ndarray]:
    sfx: Dict[str, np.ndarray] = {}
    sc_hz = pack_sfx_pentatonic_hz(pk)
    f_root = sc_hz[0]
    f_low = note_hz(pk.low_scale[0])
    mv = motif_voice_for(pk)
    cv = chord_voice_for(pk)
    fam = pk.sfx_family
    dry_retro = fam == "chiptune"

    def play_n(idx: int, dur: float, vel: float = 0.85, seed: int = 1) -> np.ndarray:
        return mv(sc_hz[idx % len(sc_hz)], dur, vel, seed)

    def fin_warm(sig: np.ndarray, peak: float = 0.76, hp: float = 95.0, lp: float = 5400.0, dip: float = -2.8) -> np.ndarray:
        return finalize_sfx_mono(sig, target_peak=peak, hp_hz=hp, presence_dip_db=dip, lp_hz=lp, lp_order=2, soft_drive=1.04)

    def make_arp(indices: List[int], step_ms: float, note_dur_s: float, lead_tail: bool = False, wet: float = 0.06) -> np.ndarray:
        eff_step = min(step_ms, 32.0) if dry_retro else step_ms
        eff_dur = min(note_dur_s, 0.13) if dry_retro else note_dur_s
        dur = (len(indices) - 1) * eff_step * 0.001 + eff_dur + 0.06
        buf = np.zeros(int(round(dur * SAMPLE_RATE)), dtype=np.float64)
        for k, idx in enumerate(indices):
            clip = play_n(idx, eff_dur, vel=0.78 + 0.03 * k, seed=100 + k)
            mix_at(buf, clip, k * eff_step * 0.001, gain=0.58)
        if lead_tail:
            mix_at(buf, cv(sc_hz[indices[-1] % len(sc_hz)], eff_dur * 1.15, 0.80, 202), (len(indices) - 1) * eff_step * 0.001, gain=0.34)
        return buf if dry_retro else apply_mono_reverb(buf, wet=wet, room=0.45)

    def unpitched_water_splash(v: int) -> np.ndarray:
        f_mul = 0.92 + 0.08 * v
        dur = 0.13 + 0.01 * v
        n = int(round(dur * SAMPLE_RATE))
        rng = np.random.default_rng(430 + v)
        t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
        spray = butter_filter(butter_filter(rng.standard_normal(n), 420.0 * f_mul, "high", 2), 2400.0, "low", 2)
        spray *= np.exp(-t / 0.036) * np.minimum(1.0, t / 0.003)
        droplet = fx_water_bubble(340.0 * f_mul, 820.0 * f_mul, 0.125, 30 + v)
        return mix_two(droplet, spray, 0.78, 0.34)

    # --- Base physical-modeled SFX across all 54 FeedbackIds (Pentatonic-locked & warm/overlap-safe) ---
    is_heal = fam == "healing"
    sfx["UI_BTN_TAP"] = fin_warm(mix_two(play_n(2, 0.080, 0.80, 11), drum_snare("rim", 11), 0.76, 0.20), peak=0.68, lp=5000.0)
    sfx["UI_BTN_PLAY_START"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 44.0, 0.22, True), bass_voice_for(pk, f_low * 1.5, 0.16, 0.84), 0.86, 0.38), peak=0.78, lp=5800.0)
    sfx["UI_TAB_SWITCH"] = fin_warm(mix_two(play_n(3, 0.085, 0.78, 12), fx_water_bubble(f_root * 1.2, f_root * 1.9, 0.070, 12), 0.72, 0.24), peak=0.68, lp=5000.0)
    sfx["UI_TAB_LOCKED"] = fin_warm(mix_two(drum_snare("rim", 13), play_n(1, 0.10, 0.74, 13), 0.64, 0.44), peak=0.74, lp=5800.0)
    sfx["UI_POPUP_OPEN"] = fin_warm(mix_two(make_arp([0, 3], 36.0, 0.14), drum_hat(False, True, 14), 0.76, 0.12), peak=0.68, lp=5000.0)
    sfx["UI_POPUP_CLOSE"] = fin_warm(make_arp([3, 0], 34.0, 0.10), peak=0.66, lp=5000.0)
    sfx["UI_TOGGLE_SWITCH"] = fin_warm(play_n(4, 0.088, 0.80, 15), peak=0.70, lp=5400.0)
    sfx["UI_SPEED_TOGGLE"] = fin_warm(make_arp([2, 5], 32.0, 0.095), peak=0.72, lp=5400.0)
    sfx["UI_TOAST_POP"] = fin_warm(fx_water_bubble(f_root * 1.4, f_root * 2.2, 0.090, 16), peak=0.66, lp=5000.0)
    sfx["UI_TUTORIAL_PROMPT"] = fin_warm(make_arp([2, 3], 58.0, 0.16), peak=0.68, lp=5200.0)

    sfx["SFX_CORE_LEVEL_START"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 68.0, 0.28, True, wet=0.08), bass_voice_for(pk, f_low, 0.22, 0.84), 0.88, 0.40), peak=0.80, lp=5800.0)
    sfx["SFX_CORE_DIFFICULTY_ALERT"] = fin_warm(mix_two(drum_kick("taiko" if fam == "epic" else "disco"), make_arp([0, 2, 0], 64.0, 0.20, True), 0.68, 0.70), peak=0.78, lp=5800.0)
    sfx["SFX_CORE_FISH_TAP"] = fin_warm(
        mix_two(bass_voice_for(pk, f_low * 2.0, 0.070, 0.78), play_n(1, 0.085 if is_heal else 0.095, 0.84, 22), 0.30, 0.84),
        peak=0.70 if is_heal else 0.74, lp=5000.0,
    )
    sfx["SFX_CORE_PRECLAIM_SPARK"] = fin_warm(play_n(5, 0.095, 0.78, 23), peak=0.66, lp=5000.0)

    for v in (1, 2, 3):
        sfx[f"SFX_CORE_POND_SPLASH_{v}"] = fin_warm(unpitched_water_splash(v), peak=0.72, hp=120.0, lp=4800.0)
    sfx["SFX_CORE_POND_SPLASH"] = sfx["SFX_CORE_POND_SPLASH_1"]
    sfx["SFX_CORE_POND_SWIPE_TICK"] = fin_warm(fx_water_bubble(680.0, 1260.0, 0.060, 40), peak=0.56, hp=120.0, lp=4800.0)
    sfx["SFX_CORE_POND_REVERSE"] = fin_warm(mix_two(fx_water_bubble(900.0, 320.0, 0.19, 41), make_arp([3, 2, 0], 40.0, 0.10), 0.70, 0.44), peak=0.76, lp=5400.0)
    sfx["SFX_CORE_FISH_TO_GATE"] = fin_warm(mix_two(play_n(3, 0.135, 0.84, 42), fx_water_bubble(520.0, 1100.0, 0.095, 43), 0.82, 0.22), peak=0.74, lp=5000.0)
    # Sleek supportive pentatonic shimmer bloom (leaves headroom for SFX_COMBO_ASCEND_CHAIN & TASK_COMPLETE)
    sfx["SFX_CORE_DRAGON_ASCEND"] = fin_warm(
        mix_two(make_arp([0, 2, 3, 5], 34.0, 0.17 if is_heal else 0.20, True, wet=0.06), bass_voice_for(pk, f_low, 0.18, 0.82), 0.88, 0.30),
        peak=0.76, lp=5400.0,
    )
    sfx["SFX_CORE_TASK_COMPLETE"] = fin_warm(make_arp([2, 3, 5], 50.0, 0.22, True, wet=0.06), peak=0.76, lp=5400.0)
    sfx["SFX_CORE_HINT_NUDGE"] = fin_warm(play_n(4, 0.13, 0.76, 45), peak=0.62, lp=5000.0)

    sfx["SFX_MECH_LANE_LOCKED"] = fin_warm(mix_two(drum_snare("rim", 50), bass_voice_for(pk, f_low * 0.75, 0.11, 0.84), 0.70, 0.48), peak=0.78, lp=5400.0)
    sfx["SFX_MECH_BAMBOO_UNLOCK"] = fin_warm(mix_two(drum_conga(True, 51), make_arp([0, 3, 5], 40.0, 0.16), 0.50, 0.72), peak=0.76, lp=5800.0)
    sfx["SFX_MECH_CLOUD_REVEAL"] = fin_warm(mix_two(drum_hat(True, True, 52), play_n(4, 0.15, 0.82, 52), 0.30, 0.76), peak=0.72, lp=5400.0)
    sfx["SFX_MECH_CAVE_EMIT"] = fin_warm(mix_two(fx_water_bubble(280.0, 640.0, 0.13, 53), play_n(0, 0.12, 0.80, 53), 0.60, 0.56), peak=0.76, lp=5400.0)
    sfx["SFX_MECH_CAVE_CLOSE"] = fin_warm(mix_two(drum_kick("lofi"), drum_conga(False, 54), 0.74, 0.48), peak=0.78, lp=5200.0)
    # Single crisp tonal chime so PentatonicCombo pitches each chained fish cleanly without mud
    sfx["SFX_MECH_SCHOOL_CHAIN"] = fin_warm(play_n(2, 0.115, 0.82, 55), peak=0.72, lp=5000.0)
    sfx["SFX_MECH_JADE_SLUICE"] = fin_warm(mix_two(drum_conga(True, 55), fx_water_bubble(420.0, 740.0, 0.10, 55), 0.64, 0.40), peak=0.74, lp=5400.0)
    sfx["SFX_MECH_BUBBLE_POP"] = fin_warm(fx_water_bubble(460.0, 1280.0, 0.088, 56), peak=0.76, hp=120.0, lp=4800.0)
    sfx["SFX_MECH_COLOR_FUSION"] = fin_warm(make_arp([0, 2, 3, 5], 40.0, 0.22, True), peak=0.76, lp=5600.0)
    sfx["SFX_BOOST_TARGET_START"] = fin_warm(make_arp([2, 3, 5], 38.0, 0.16), peak=0.76, lp=5600.0)
    sfx["SFX_BOOST_DRAGON_STORM"] = fin_warm(mix_two(make_arp([0, 2, 3, 4, 5], 44.0, 0.38, True, wet=0.08), mix_two(drum_kick("taiko"), drum_hat(True, True, 58), 0.70, 0.28), 0.86, 0.52), peak=0.80, lp=5800.0)
    sfx["SFX_BOOST_RAINBOW_BLESS"] = fin_warm(make_arp([0, 2, 3, 4, 5, 7], 38.0, 0.23, True, wet=0.08), peak=0.78, lp=5800.0)
    sfx["SFX_BOOST_VORTEX_SWIRL"] = fin_warm(mix_two(fx_water_bubble(300.0, 1380.0, 0.34, 60), make_arp([3, 2, 3, 5], 50.0, 0.18), 0.64, 0.58), peak=0.78, lp=5400.0)

    combo_dur = 0.145 if is_heal else 0.175
    combo_peak = 0.70 if is_heal else 0.75
    for tier in range(1, 7):
        sfx[f"SFX_COMBO_ASCEND_CHAIN_X{tier}"] = fin_warm(
            mix_two(play_n(min(tier - 1, 5), combo_dur, 0.84, 65 + tier), drum_snare("rim", 70 + tier), 0.95, 0.05),
            peak=combo_peak, lp=5000.0,
        )
    sfx["SFX_COMBO_ASCEND_CHAIN"] = fin_warm(
        mix_two(play_n(0, combo_dur, 0.84, 77), drum_snare("rim", 77), 0.95, 0.05),
        peak=combo_peak, lp=5000.0,
    )
    sfx["SFX_COMBO_PEARL_CHARGE"] = fin_warm(play_n(5, 0.115, 0.80, 78), peak=0.72, lp=5000.0)
    sfx["SFX_COMBO_FEVER_IGNITE"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 40.0, 0.38, True, wet=0.08), drum_kick("disco"), 0.88, 0.52), peak=0.80, lp=5800.0)
    sfx["SFX_COMBO_FEVER_END"] = fin_warm(make_arp([5, 3, 0], 64.0, 0.18), peak=0.72, lp=5200.0)

    sfx["SFX_DANGER_LAST_SLOT"] = fin_warm(mix_two(bass_voice_for(pk, f_low, 0.20, 0.82), drum_kick("lofi"), 0.66, 0.54), peak=0.76, lp=5200.0)
    sfx["SFX_DANGER_POND_FULL_TAP"] = fin_warm(mix_two(drum_snare("rim", 81), play_n(1, 0.12, 0.76, 81), 0.70, 0.44), peak=0.76, lp=5200.0)
    sfx["SFX_DANGER_GRACE_TICK"] = fin_warm(mix_two(drum_snare("rim", 82), drum_kick("lofi"), 0.64, 0.48), peak=0.76, lp=5200.0)

    sfx["SFX_RESULT_WIN_FANFARE"] = fin_warm(make_arp([0, 2, 3, 5, 7], 74.0, 0.44, True, wet=0.10), peak=0.82, lp=5800.0)
    sfx["SFX_RESULT_CONFETTI_BURST"] = fin_warm(mix_two(drum_hat(True, True, 85), make_arp([3, 5, 7], 30.0, 0.16), 0.54, 0.58), peak=0.74, lp=5400.0)
    sfx["SFX_RESULT_STAR_HIT"] = fin_warm(mix_two(play_n(3, 0.20, 0.84, 86), bass_voice_for(pk, f_low * 2.0, 0.10, 0.82), 0.86, 0.34), peak=0.78, lp=5400.0)
    sfx["SFX_RESULT_LOSE_SIGH"] = fin_warm(make_arp([4, 3, 1, 0], 100.0, 0.28, True, wet=0.10), peak=0.74, lp=4800.0)
    sfx["SFX_RESULT_REVIVE_BLESS"] = fin_warm(make_arp([0, 2, 3, 5, 7], 56.0, 0.34, True, wet=0.08), peak=0.78, lp=5600.0)

    sfx["SFX_META_COIN_FLY_LAND"] = fin_warm(play_n(5, 0.095, 0.80, 90), peak=0.70, lp=5000.0)
    sfx["SFX_META_REWARD_POPUP"] = fin_warm(make_arp([0, 3, 5], 54.0, 0.24, True), peak=0.76, lp=5600.0)
    sfx["SFX_META_SHOP_PURCHASE"] = fin_warm(make_arp([2, 3, 5, 7], 44.0, 0.22, True), peak=0.76, lp=5600.0)
    sfx["SFX_META_SPIN_PEG_TICK"] = fin_warm(drum_snare("rim", 92), peak=0.68, lp=5000.0)
    sfx["SFX_META_CHEST_OPEN_SEQ"] = fin_warm(mix_two(make_arp([0, 2, 3, 5, 7], 68.0, 0.36, True, wet=0.08), drum_hat(True, True, 93), 0.88, 0.18), peak=0.80, lp=5800.0)
    sfx["SFX_META_CODEX_SLIDE"] = fin_warm(mix_two(drum_hat(True, True, 94), fx_water_bubble(320.0, 520.0, 0.10, 94), 0.55, 0.42), peak=10.0 ** (-12.0 / 20.0), lp=5000.0)
    sfx["SFX_META_BLESSING_RITUAL"] = fin_warm(make_arp([0, 2, 3, 5], 88.0, 0.46, True, wet=0.10), peak=10.0 ** (-3.2 / 20.0), lp=5400.0)
    sfx["SFX_META_ZEN_POND_TOUCH"] = fin_warm(mix_two(play_n(3, 0.20, 0.76, 96), fx_water_bubble(360.0, 680.0, 0.13, 96), 0.68, 0.36), peak=0.65, lp=5000.0)

    # --- Genre-Signature Emotional Twists (strictly pentatonic-aligned & overlap-clean) ---
    if fam == "hiphop":
        sfx["UI_BTN_TAP"] = fin_warm(mix_two(play_n(2, 0.080, 0.82, 301), drum_snare("rim", 301), 0.78, 0.20), peak=0.68, lp=4800.0)
        sfx["UI_TAB_LOCKED"] = fin_warm(mix_two(fx_vinyl_scratch(0.15, False, 302), inst_808_glide(84.0, 62.0, 0.11), 0.64, 0.50), peak=0.76, lp=5200.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_warm(mix_two(play_n(1, 0.095, 0.84, 303), bass_voice_for(pk, f_low * 1.5, 0.065, 0.72), 0.86, 0.22), peak=0.74, lp=4800.0)
        sfx["SFX_CORE_POND_REVERSE"] = fin_warm(mix_two(fx_vinyl_scratch(0.20, False, 304), fx_water_bubble(780.0, 280.0, 0.14, 304), 0.74, 0.34), peak=0.76, lp=5400.0)
        sfx["SFX_MECH_LANE_LOCKED"] = fin_warm(mix_two(fx_vinyl_scratch(0.16, False, 305), inst_808_glide(76.0, 52.0, 0.12), 0.66, 0.52), peak=0.78, lp=5200.0)
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_warm(mix_two(fx_vinyl_scratch(0.18, True, 306), make_arp([0, 2, 3, 5], 44.0, 0.30, True, wet=0.08), 0.52, 0.84), peak=0.80, lp=5400.0)
        sfx["SFX_RESULT_WIN_FANFARE"] = fin_warm(mix_two(make_arp([0, 2, 3, 5, 7], 62.0, 0.32, True, wet=0.08), inst_808_glide(f_low * 1.5, f_low, 0.28), 0.84, 0.48), peak=0.82, lp=5400.0)
        n_ld = int(round(0.62 * SAMPLE_RATE))
        t_ld = np.arange(n_ld, dtype=np.float64) / SAMPLE_RATE
        ph_ld = 2.0 * math.pi * np.cumsum(380.0 * np.exp(-t_ld / 0.19) + 42.0) / SAMPLE_RATE
        powerdown = (np.sin(ph_ld) + 0.45 * np.sin(2.0 * ph_ld) + 0.25 * np.sin(3.0 * ph_ld)) * pad_env(n_ld, 0.01, 0.14)
        sfx["SFX_RESULT_LOSE_SIGH"] = fin_warm(mix_two(powerdown, fx_vinyl_scratch(0.22, False, 307), 0.72, 0.36), peak=0.76, lp=5200.0)

    elif fam == "comedy":
        sfx["UI_BTN_TAP"] = fin_warm(inst_marimba_xylo(sc_hz[2], 0.075, 0.82, 0.55, 310), peak=0.68, lp=4600.0)
        sfx["UI_TAB_LOCKED"] = fin_warm(fx_quack_honk(280.0, 0.15), peak=0.76, lp=5000.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_warm(mix_two(inst_marimba_xylo(sc_hz[1], 0.095, 0.84, 0.55, 311), drum_snare("rim", 311), 0.86, 0.14), peak=0.74, lp=4600.0)
        sfx["SFX_CORE_POND_REVERSE"] = fin_warm(fx_slide_whistle(1020.0, 300.0, 0.22, 312), peak=0.76, lp=5000.0)
        sfx["SFX_CORE_FISH_TO_GATE"] = fin_warm(mix_two(fx_slide_whistle(380.0, 880.0, 0.15, 313), inst_marimba_xylo(sc_hz[5], 0.13, 0.82, 0.55, 313), 0.46, 0.72), peak=0.74, lp=4800.0)
        sfx["SFX_MECH_LANE_LOCKED"] = fin_warm(fx_quack_honk(240.0, 0.18), peak=0.78, lp=5000.0)
        sfx["SFX_MECH_BUBBLE_POP"] = fin_warm(mix_two(fx_rubber_boing(380.0, 0.09), fx_water_bubble(480.0, 1280.0, 0.085, 314), 0.44, 0.62), peak=0.76, lp=5000.0)
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_warm(mix_two(fx_slide_whistle(360.0, 1280.0, 0.28, 315), make_arp([0, 2, 3, 5], 38.0, 0.26, True, wet=0.06), 0.52, 0.78), peak=0.80, lp=5200.0)
        sfx["SFX_RESULT_WIN_FANFARE"] = fin_warm(mix_two(make_arp([0, 2, 3, 5, 7], 68.0, 0.32, True, wet=0.08), fx_slide_whistle(440.0, 1180.0, 0.22, 316), 0.84, 0.36), peak=0.82, lp=5200.0)
        wah = np.zeros(int(round(1.15 * SAMPLE_RATE)), dtype=np.float64)
        mix_at(wah, fx_quack_honk(note_hz("Eb4"), 0.19), 0.00, gain=0.68)
        mix_at(wah, fx_quack_honk(note_hz("D4"), 0.19), 0.22, gain=0.68)
        mix_at(wah, fx_quack_honk(note_hz("C#4"), 0.19), 0.44, gain=0.68)
        mix_at(wah, mix_two(inst_tuba_warm(note_hz("C3"), 0.44), fx_slide_whistle(note_hz("C4"), note_hz("A3"), 0.42, 317), 0.72, 0.55), 0.66, gain=0.82)
        sfx["SFX_RESULT_LOSE_SIGH"] = fin_warm(wah, peak=0.76, lp=5000.0)

    elif fam == "witty":
        sfx["UI_BTN_TAP"] = fin_warm(mix_two(play_n(2, 0.080, 0.82, 320), fx_finger_snap(320), 0.84, 0.18), peak=0.68, lp=4800.0)
        sfx["UI_TAB_LOCKED"] = fin_warm(mix_two(fx_quack_honk(210.0, 0.13) * 0.5, fx_finger_snap(321), 0.66, 0.38), peak=0.74, lp=5000.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_warm(mix_two(play_n(1, 0.095, 0.84, 322), fx_finger_snap(322), 0.86, 0.18), peak=0.74, lp=4800.0)
        sfx["SFX_CORE_POND_REVERSE"] = fin_warm(make_arp([5, 3, 2, 0], 40.0, 0.10, True), peak=0.74, lp=5200.0)
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 38.0, 0.26, True, wet=0.06), fx_finger_snap(323), 0.88, 0.32), peak=0.80, lp=5200.0)

    elif fam == "funk":
        sfx["UI_BTN_TAP"] = fin_warm(mix_two(inst_wah_clav_guitar(sc_hz[2], 0.080, 0.80, True, 330), fx_finger_snap(330), 0.82, 0.20), peak=0.68, lp=4800.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_warm(mix_two(inst_wah_clav_guitar(sc_hz[1], 0.095, 0.82, False, 331), inst_slap_bass_ks(f_low * 2.0, 0.075, 0.76, False, 331), 0.80, 0.30), peak=0.74, lp=4800.0)
        sfx["SFX_CORE_DRAGON_ASCEND"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 36.0, 0.20, True, wet=0.06), inst_slap_bass_ks(f_low, 0.19, 0.84, True, 332), 0.86, 0.34), peak=0.76, lp=5200.0)
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_warm(mix_two(make_arp([0, 2, 3, 5], 40.0, 0.34, True, wet=0.08), inst_slap_bass_ks(f_low, 0.22, 0.86, True, 333), 0.86, 0.44), peak=0.80, lp=5200.0)

    elif fam == "tet_xuan":
        def fin_tet(sig: np.ndarray, peak: float = 0.74, hp: float = 100.0, lp: float = 5200.0, dip: float = -3.0) -> np.ndarray:
            return finalize_sfx_mono(sig, target_peak=peak, hp_hz=hp, presence_dip_db=dip, lp_hz=lp, lp_order=2, soft_drive=1.03)

        def clean_arp_tet(indices: List[int], step_ms: float, note_dur_s: float, lead_tail: bool = False, wet: float = 0.05) -> np.ndarray:
            dur = (len(indices) - 1) * step_ms * 0.001 + note_dur_s + 0.06
            buf = np.zeros(int(round(dur * SAMPLE_RATE)), dtype=np.float64)
            for k, idx in enumerate(indices):
                clip = play_n(idx, note_dur_s, vel=0.78 + 0.03 * k, seed=100 + k)
                mix_at(buf, clip, k * step_ms * 0.001, gain=0.58)
            if lead_tail:
                mix_at(buf, cv(sc_hz[indices[-1] % len(sc_hz)], note_dur_s * 1.15, 0.80, 202), (len(indices) - 1) * step_ms * 0.001, gain=0.34)
            return apply_mono_reverb(buf, wet=wet, room=0.44)

        sfx["UI_BTN_TAP"] = fin_tet(mix_two(play_n(2, 0.080, 0.82, 340), drum_snare("rim", 340), 0.80, 0.16), peak=0.68, lp=4900.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_tet(mix_two(play_n(1, 0.100, 0.84, 341), drum_snare("rim", 341), 0.86, 0.14), peak=0.74, lp=4900.0)
        for v in (1, 2, 3):
            sfx[f"SFX_CORE_POND_SPLASH_{v}"] = fin_tet(unpitched_water_splash(v), peak=0.72, hp=120.0, lp=4600.0)
        sfx["SFX_CORE_POND_SPLASH"] = sfx["SFX_CORE_POND_SPLASH_1"]
        sfx["SFX_CORE_FISH_TO_GATE"] = fin_tet(mix_two(play_n(3, 0.135, 0.84, 342), fx_water_bubble(520.0, 1080.0, 0.095, 342), 0.82, 0.20), peak=0.74, lp=4900.0)
        sfx["SFX_CORE_DRAGON_ASCEND"] = fin_tet(clean_arp_tet([0, 2, 3, 5], 34.0, 0.19, True, wet=0.06), peak=0.76, lp=5200.0)
        sfx["SFX_CORE_TASK_COMPLETE"] = fin_tet(clean_arp_tet([2, 3, 5], 48.0, 0.21, True, wet=0.06), peak=0.76, lp=5200.0)
        sfx["SFX_MECH_SCHOOL_CHAIN"] = fin_tet(play_n(2, 0.115, 0.82, 55), peak=0.72, lp=5000.0)
        for tier in range(1, 7):
            sfx[f"SFX_COMBO_ASCEND_CHAIN_X{tier}"] = fin_tet(
                mix_two(play_n(min(tier - 1, 5), 0.175, 0.84, 65 + tier), drum_snare("rim", 70 + tier), 0.95, 0.05),
                peak=0.75, lp=5000.0,
            )
        sfx["SFX_COMBO_ASCEND_CHAIN"] = fin_tet(
            mix_two(play_n(0, 0.175, 0.84, 77), drum_snare("rim", 77), 0.95, 0.05),
            peak=0.75, lp=5000.0,
        )
        sfx["SFX_CORE_LEVEL_START"] = fin_tet(
            mix_two(clean_arp_tet([0, 2, 3, 5], 60.0, 0.28, True, wet=0.08), mix_two(drum_kick("warm"), drum_lion_cymbal(0.45, 345), 0.26, 0.18), 0.86, 0.42),
            peak=0.80, lp=5600.0,
        )
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_tet(
            mix_two(clean_arp_tet([0, 2, 3, 5], 38.0, 0.30, True, wet=0.08), mix_two(fx_tet_firecracker(0.42, pops=6, seed=343), drum_lion_cymbal(0.55, 343), 0.48, 0.24), 0.84, 0.56),
            peak=0.80, lp=5600.0,
        )
        sfx["SFX_RESULT_WIN_FANFARE"] = fin_tet(
            mix_two(clean_arp_tet([0, 2, 3, 5, 7], 66.0, 0.40, True, wet=0.10), mix_two(fx_tet_firecracker(0.48, pops=7, seed=344), drum_lion_cymbal(0.60, 344), 0.46, 0.26), 0.84, 0.56),
            peak=0.82, lp=5800.0,
        )
        sfx["SFX_RESULT_LOSE_SIGH"] = fin_tet(clean_arp_tet([4, 2, 1, 0], 96.0, 0.28, True, wet=0.10), peak=0.72, lp=4600.0)
        sfx["SFX_META_COIN_FLY_LAND"] = fin_tet(inst_glockenspiel_noel(sc_hz[5], 0.095, 0.78), peak=0.70, lp=5000.0)

    elif fam == "christmas_noel":
        def fin_noel(sig: np.ndarray, peak: float = 0.74, hp: float = 100.0, lp: float = 5200.0, dip: float = -3.0) -> np.ndarray:
            return finalize_sfx_mono(sig, target_peak=peak, hp_hz=hp, presence_dip_db=dip, lp_hz=lp, lp_order=2, soft_drive=1.03)

        def clean_arp_noel(indices: List[int], step_ms: float, note_dur_s: float, lead_tail: bool = False, wet: float = 0.05) -> np.ndarray:
            dur = (len(indices) - 1) * step_ms * 0.001 + note_dur_s + 0.06
            buf = np.zeros(int(round(dur * SAMPLE_RATE)), dtype=np.float64)
            for k, idx in enumerate(indices):
                clip = play_n(idx, note_dur_s, vel=0.78 + 0.03 * k, seed=100 + k)
                mix_at(buf, clip, k * step_ms * 0.001, gain=0.58)
            if lead_tail:
                mix_at(buf, cv(sc_hz[indices[-1] % len(sc_hz)], note_dur_s * 1.15, 0.80, 202), (len(indices) - 1) * step_ms * 0.001, gain=0.34)
            return apply_mono_reverb(buf, wet=wet, room=0.44)

        sfx["UI_BTN_TAP"] = fin_noel(mix_two(inst_glockenspiel_noel(sc_hz[4], 0.080, 0.80), drum_snare("rim", 350), 0.82, 0.14), peak=0.68, lp=4900.0)
        sfx["UI_TAB_SWITCH"] = fin_noel(mix_two(inst_glockenspiel_noel(sc_hz[3], 0.090, 0.78), fx_sleigh_bells(0.08, 0.35, 351), 0.84, 0.14), peak=0.68, lp=5000.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_noel(mix_two(inst_glockenspiel_noel(sc_hz[1], 0.100, 0.82), drum_snare("rim", 352), 0.86, 0.12), peak=0.74, lp=4900.0)
        for v in (1, 2, 3):
            sfx[f"SFX_CORE_POND_SPLASH_{v}"] = fin_noel(
                mix_two(unpitched_water_splash(v), inst_glockenspiel_noel(sc_hz[3 + (v % 3)], 0.085, 0.55), 0.88, 0.10),
                peak=0.72, hp=120.0, lp=4800.0,
            )
        sfx["SFX_CORE_POND_SPLASH"] = sfx["SFX_CORE_POND_SPLASH_1"]
        sfx["SFX_CORE_FISH_TO_GATE"] = fin_noel(mix_two(play_n(3, 0.135, 0.84, 353), fx_water_bubble(520.0, 1080.0, 0.095, 353), 0.82, 0.20), peak=0.74, lp=5000.0)
        sfx["SFX_CORE_DRAGON_ASCEND"] = fin_noel(
            mix_two(clean_arp_noel([0, 2, 3, 5], 34.0, 0.19, True, wet=0.06), inst_tubular_bell(sc_hz[0], 0.26, 0.65), 0.88, 0.20),
            peak=0.76, lp=5200.0,
        )
        sfx["SFX_CORE_TASK_COMPLETE"] = fin_noel(clean_arp_noel([2, 3, 5], 48.0, 0.21, True, wet=0.06), peak=0.76, lp=5200.0)
        sfx["SFX_MECH_SCHOOL_CHAIN"] = fin_noel(play_n(2, 0.115, 0.82, 55), peak=0.72, lp=5000.0)
        for tier in range(1, 7):
            sfx[f"SFX_COMBO_ASCEND_CHAIN_X{tier}"] = fin_noel(
                mix_two(play_n(min(tier - 1, 5), 0.175, 0.84, 65 + tier), drum_snare("rim", 70 + tier), 0.95, 0.05),
                peak=0.75, lp=5200.0,
            )
        sfx["SFX_COMBO_ASCEND_CHAIN"] = fin_noel(
            mix_two(play_n(0, 0.175, 0.84, 77), drum_snare("rim", 77), 0.95, 0.05),
            peak=0.75, lp=5200.0,
        )
        sfx["SFX_CORE_LEVEL_START"] = fin_noel(
            mix_two(clean_arp_noel([2, 2, 3], 76.0, 0.24, True, wet=0.08), mix_two(inst_tubular_bell(sc_hz[0], 0.42, 0.72), fx_sleigh_bells(0.16, 0.55, 355), 0.24, 0.24), 0.86, 0.46),
            peak=0.80, lp=5600.0,
        )
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_noel(
            mix_two(clean_arp_noel([0, 2, 3, 5], 40.0, 0.34, True, wet=0.08), fx_sleigh_bells(0.20, 0.65, 357), 0.86, 0.36),
            peak=0.80, lp=5600.0,
        )
        sfx["SFX_RESULT_WIN_FANFARE"] = fin_noel(
            mix_two(clean_arp_noel([0, 2, 3, 5, 7], 70.0, 0.42, True, wet=0.10), mix_two(inst_tubular_bell(sc_hz[0], 0.72, 0.78), fx_sleigh_bells(0.24, 0.68, 358), 0.34, 0.30), 0.86, 0.50),
            peak=0.82, lp=5800.0,
        )
        sfx["SFX_RESULT_LOSE_SIGH"] = fin_noel(
            mix_two(inst_tubular_bell(note_hz("D4"), 0.58, 0.70), inst_piano_rich(note_hz("F4"), 0.48, 0.64, felt=True, seed=359), 0.62, 0.55),
            peak=0.72, lp=4400.0,
        )
        sfx["SFX_META_COIN_FLY_LAND"] = fin_noel(inst_glockenspiel_noel(sc_hz[4], 0.095, 0.78), peak=0.70, lp=5000.0)

    elif fam == "halloween_party":
        def fin_spooky(sig: np.ndarray, peak: float = 0.74, hp: float = 100.0, lp: float = 4800.0, dip: float = -3.0) -> np.ndarray:
            return finalize_sfx_mono(sig, target_peak=peak, hp_hz=hp, presence_dip_db=dip, lp_hz=lp, lp_order=2, soft_drive=1.03)

        def clean_arp_spooky(indices: List[int], step_ms: float, note_dur_s: float, lead_tail: bool = False, wet: float = 0.05) -> np.ndarray:
            dur = (len(indices) - 1) * step_ms * 0.001 + note_dur_s + 0.06
            buf = np.zeros(int(round(dur * SAMPLE_RATE)), dtype=np.float64)
            for k, idx in enumerate(indices):
                clip = play_n(idx, note_dur_s, vel=0.78 + 0.03 * k, seed=100 + k)
                mix_at(buf, clip, k * step_ms * 0.001, gain=0.58)
            if lead_tail:
                mix_at(buf, cv(sc_hz[indices[-1] % len(sc_hz)], note_dur_s * 1.15, 0.80, 202), (len(indices) - 1) * step_ms * 0.001, gain=0.34)
            return apply_mono_reverb(buf, wet=wet, room=0.44)

        sfx["UI_BTN_TAP"] = fin_spooky(mix_two(play_n(2, 0.080, 0.80, 360), drum_snare("rim", 360), 0.80, 0.16), peak=0.68, lp=4600.0)
        sfx["UI_TAB_LOCKED"] = fin_spooky(fx_skeleton_rattle(0.14, 361), peak=0.74, lp=3800.0)
        sfx["SFX_CORE_FISH_TAP"] = fin_spooky(mix_two(play_n(1, 0.100, 0.84, 362), drum_snare("rim", 362), 0.86, 0.14), peak=0.74, lp=4600.0)
        for v in (1, 2, 3):
            sfx[f"SFX_CORE_POND_SPLASH_{v}"] = fin_spooky(unpitched_water_splash(v), peak=0.72, hp=120.0, lp=4600.0)
        sfx["SFX_CORE_POND_SPLASH"] = sfx["SFX_CORE_POND_SPLASH_1"]
        sfx["SFX_CORE_FISH_TO_GATE"] = fin_spooky(mix_two(play_n(3, 0.135, 0.84, 363), fx_water_bubble(480.0, 980.0, 0.095, 363), 0.82, 0.20), peak=0.74, lp=4800.0)
        sfx["SFX_CORE_DRAGON_ASCEND"] = fin_spooky(clean_arp_spooky([0, 2, 3, 5], 34.0, 0.19, True, wet=0.06), peak=0.76, lp=5000.0)
        sfx["SFX_CORE_TASK_COMPLETE"] = fin_spooky(clean_arp_spooky([2, 3, 5], 48.0, 0.21, True, wet=0.06), peak=0.76, lp=5000.0)
        sfx["SFX_MECH_SCHOOL_CHAIN"] = fin_spooky(play_n(2, 0.115, 0.82, 55), peak=0.72, lp=4800.0)
        sfx["SFX_MECH_BUBBLE_POP"] = fin_spooky(fx_cauldron_bubble(0.11, 363), peak=0.76, lp=3600.0)
        sfx["SFX_MECH_CAVE_EMIT"] = fin_spooky(mix_two(fx_cauldron_bubble(0.14, 364), play_n(0, 0.11, 0.78, 364), 0.62, 0.42), peak=0.74, lp=4200.0)
        sfx["SFX_MECH_LANE_LOCKED"] = fin_spooky(mix_two(fx_skeleton_rattle(0.15, 367), inst_tuba_warm(note_hz("D2"), 0.14, 0.80), 0.68, 0.46), peak=0.78, lp=3800.0)
        sfx["SFX_CORE_POND_REVERSE"] = fin_spooky(fx_spooky_theremin(sc_hz[5], sc_hz[0] * 0.75, 0.24, 0.74), peak=0.76, lp=3400.0)
        sfx["SFX_BOOST_VORTEX_SWIRL"] = fin_spooky(mix_two(fx_spooky_theremin(sc_hz[0], sc_hz[5], 0.34, 0.74), fx_cauldron_bubble(0.16, 368), 0.68, 0.38), peak=0.78, lp=4200.0)
        for tier in range(1, 7):
            sfx[f"SFX_COMBO_ASCEND_CHAIN_X{tier}"] = fin_spooky(
                mix_two(play_n(min(tier - 1, 5), 0.175, 0.84, 65 + tier), drum_snare("rim", 70 + tier), 0.95, 0.05),
                peak=0.75, lp=4800.0,
            )
        sfx["SFX_COMBO_ASCEND_CHAIN"] = fin_spooky(
            mix_two(play_n(0, 0.175, 0.84, 77), drum_snare("rim", 77), 0.95, 0.05),
            peak=0.75, lp=4800.0,
        )
        sfx["SFX_CORE_LEVEL_START"] = fin_spooky(
            mix_two(clean_arp_spooky([0, 1, 3, 5], 64.0, 0.26, True, wet=0.08), mix_two(inst_tuba_warm(note_hz("D2"), 0.20, 0.78), fx_spooky_theremin(sc_hz[2], sc_hz[5], 0.26, 0.60), 0.28, 0.18), 0.86, 0.56),
            peak=0.80, lp=5000.0,
        )
        sfx["SFX_COMBO_FEVER_IGNITE"] = fin_spooky(
            mix_two(clean_arp_spooky([0, 2, 3, 5], 38.0, 0.28, True, wet=0.08), fx_spooky_theremin(sc_hz[1], sc_hz[5], 0.28, 0.72), 0.80, 0.34),
            peak=0.80, lp=5000.0,
        )
        sfx["SFX_RESULT_WIN_FANFARE"] = fin_spooky(
            mix_two(clean_arp_spooky([0, 2, 3, 5, 7], 64.0, 0.36, True, wet=0.10), mix_two(fx_spooky_theremin(sc_hz[0], sc_hz[5], 0.32, 0.70), inst_tuba_warm(note_hz("D2"), 0.28, 0.80), 0.56, 0.52), 0.84, 0.36),
            peak=0.82, lp=5200.0,
        )
        sfx["SFX_RESULT_LOSE_SIGH"] = fin_spooky(
            mix_two(fx_owl_hoot(0.46), fx_spooky_theremin(sc_hz[3], sc_hz[0] * 0.65, 0.42, 0.68), 0.68, 0.40),
            peak=0.74, lp=3400.0,
        )
        sfx["SFX_META_COIN_FLY_LAND"] = fin_spooky(play_n(5, 0.095, 0.78, 90), peak=0.70, lp=4800.0)

    return sfx


# =============================================================================
# CLI & MANIFEST BUILDER
# =============================================================================


def write_wav_safe(wav_path: Path, sr: int, pcm16: np.ndarray, retries: int = 12) -> None:
    """Write WAV via hidden temp file + atomic replace with backoff to avoid Windows/Unity file-watcher locks."""
    import io
    import os
    import time

    buf = io.BytesIO()
    wavfile.write(buf, sr, pcm16)
    raw = buf.getvalue()
    tmp_path = wav_path.with_name(f".{wav_path.name}.tmp")
    last_err: Optional[Exception] = None
    for attempt in range(retries):
        try:
            tmp_path.write_bytes(raw)
            os.replace(tmp_path, wav_path)
            return
        except OSError as ex:
            last_err = ex
            try:
                if tmp_path.exists():
                    tmp_path.unlink()
            except OSError:
                pass
            time.sleep(0.15 * (attempt + 1))
    if last_err is not None:
        raise last_err


def generate_all(output_root: Path, only_packs: Optional[List[str]] = None) -> None:
    only_set = {p.lower() for p in only_packs} if only_packs else None
    for pk in PACKS:
        if only_set and pk.pack_id.lower() not in only_set:
            continue

        pack_dir = output_root / pk.pack_id
        pack_dir.mkdir(parents=True, exist_ok=True)

        bgm_map = synth_pack_bgm_tracks(pk)
        sfx_map = synth_pack_sfx_matrix(pk)

        bgm_rows = []
        for track_id, (pcm16, bpm, dur) in bgm_map.items():
            wav_path = pack_dir / f"{track_id}.wav"
            write_wav_safe(wav_path, SAMPLE_RATE, pcm16)
            norm = pcm16 / 32767.0
            peak_db = round(20.0 * math.log10(max(1e-6, float(np.max(np.abs(norm))))), 2)
            rms_db = round(20.0 * math.log10(max(1e-6, float(np.sqrt(np.mean(norm ** 2))))), 2)
            bgm_rows.append({
                "track_id": track_id,
                "file": wav_path.name,
                "channels": int(pcm16.shape[1]) if pcm16.ndim == 2 else 1,
                "bpm": bpm,
                "num_samples": int(pcm16.shape[0]),
                "duration_sec": round(pcm16.shape[0] / SAMPLE_RATE, 4),
                "peak_dbfs": peak_db,
                "rms_dbfs": rms_db,
            })

        sfx_rows = []
        for event_id, pcm16 in sfx_map.items():
            wav_path = pack_dir / f"{event_id}.wav"
            write_wav_safe(wav_path, SAMPLE_RATE, pcm16)
            peak_db = round(20.0 * math.log10(max(1e-6, float(np.max(np.abs(pcm16))) / 32767.0)), 2)
            sfx_rows.append({
                "event_id": event_id,
                "file": wav_path.name,
                "channels": 1,
                "num_samples": int(len(pcm16)),
                "duration_ms": round(len(pcm16) * 1000.0 / SAMPLE_RATE, 2),
                "peak_dbfs": peak_db,
            })

        manifest = {
            "generator_version": "2.0-stereo-physmod",
            "pack_id": pk.pack_id,
            "title": pk.title,
            "key": pk.key_name,
            "meter": f"{pk.beats_per_bar}/4",
            "menu_bpm": pk.menu_bpm,
            "game_bpm": pk.game_bpm,
            "groove_style": pk.groove_style,
            "sfx_family": pk.sfx_family,
            "description": pk.description,
            "bgm_count": len(bgm_rows),
            "sfx_count": len(sfx_rows),
            "bgm_tracks": bgm_rows,
            "sfx_cues": sfx_rows,
        }
        (pack_dir / "pack_manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"[PACK OK v2] {pk.pack_id:<24} | {len(bgm_rows)} Stereo BGM/Stems + {len(sfx_rows)} SFX -> {pack_dir}")


def main() -> None:
    parser = argparse.ArgumentParser(description="Synthesize CarpFlow v2 Stereo Sound & Music suites.")
    default_out = Path(__file__).resolve().parent.parent / "Assets" / "CarpFlow" / "Audio" / "Packs"
    parser.add_argument("-o", "--output-dir", type=Path, default=default_out)
    parser.add_argument("-p", "--pack", nargs="*")
    args = parser.parse_args()
    generate_all(args.output_dir, args.pack)


if __name__ == "__main__":
    main()
