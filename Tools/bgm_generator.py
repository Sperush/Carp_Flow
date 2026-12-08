#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
CarpFlow — Adaptive Multi-Stem BGM Synthesizer
==============================================
Role: Lead Sound Designer & Technical Haptics Engineer
Standard: 44,100 Hz | 16-bit Signed PCM (.wav) | Seamless Tail-Wrapped Loops
Root Key: D Major Pentatonic (D - E - F# - A - B)

Synthesizes 7 seamless, phase-locked Adaptive Background Music tracks & stems
aligned with `docs/AUDIO_HAPTIC_MANIFEST.md`:
  1. BGM_MENU_ZEN.wav         (72 BPM, 26.667s / 1,176,000 samples)
  2. BGM_CODEX_SANCTUARY.wav  (72 BPM, 26.667s / 1,176,000 samples, phase-locked to Menu)
  3. BGM_GAME_FLOW.wav        (96 BPM, 20.000s /   882,000 samples, Stem A Core Bed + EQ slot)
  4. BGM_STEM_CLIMAX.wav      (96 BPM, 20.000s /   882,000 samples, Stem B Double-Time Climax)
  5. BGM_STEM_DANGER.wav      (96 BPM, 20.000s /   882,000 samples, Stem C Tension Heartbeat)
  6. BGM_RESULT_WIN_LOOP.wav  (96 BPM, 10.000s /   441,000 samples, D Major Triumph Pad & Chimes)
  7. BGM_RESULT_LOSE_AMBIENCE.wav (12.000s /       529,200 samples, B Minor / Zen Water Stillness)
"""

from __future__ import annotations

import argparse
import json
import math
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Dict, List, Tuple

import numpy as np
from scipy import signal
from scipy.io import wavfile

SAMPLE_RATE = 44100
PEAK_HEADROOM = 0.87  # ~ -1.2 dBFS ceiling (mobile limiter safe, <= -1.0 dBFS)

# Musical pitch table (Hz) in D Major Pentatonic / Lydian / B Minor relative
NOTE_FREQ: Dict[str, float] = {
    "G1": 49.00,
    "A1": 55.00,
    "B1": 61.74,
    "D2": 73.42,
    "E2": 82.41,
    "F#2": 92.50,
    "G2": 98.00,
    "A2": 110.00,
    "B2": 123.47,
    "D3": 146.83,
    "E3": 164.81,
    "F#3": 185.00,
    "G3": 196.00,
    "G#3": 207.65,
    "A3": 220.00,
    "B3": 246.94,
    "C#4": 277.18,
    "D4": 293.66,
    "E4": 329.63,
    "F#4": 369.99,
    "G4": 392.00,
    "G#4": 415.30,
    "A4": 440.00,
    "B4": 493.88,
    "D5": 587.33,
    "E5": 659.25,
    "F#5": 739.99,
    "G5": 783.99,
    "G#5": 830.61,
    "A5": 880.00,
    "B5": 987.77,
    "D6": 1174.66,
    "E6": 1318.51,
    "F#6": 1479.98,
    "G#6": 1661.22,
    "A6": 1760.00,
    "B6": 1975.53,
    "D7": 2349.32,
}


@dataclass(frozen=True)
class BgmSpec:
    track_id: str
    bpm: float
    loop_sec: float
    key_signature: str
    lufs_target: str
    description: str
    synth_fn: Callable[[], np.ndarray]


# =============================================================================
# SHARED DSP UTILITIES & ACOUSTIC SHAPING
# =============================================================================

def butter_filter(
    sig: np.ndarray,
    cutoff_hz: float | Tuple[float, float],
    btype: str = "low",
    order: int = 4,
    sr: int = SAMPLE_RATE,
) -> np.ndarray:
    nyq = 0.5 * sr
    if isinstance(cutoff_hz, tuple):
        low = max(18.0, min(cutoff_hz[0], nyq * 0.96)) / nyq
        high = max(low + 0.005, min(cutoff_hz[1], nyq * 0.98)) / nyq
        sos = signal.butter(order, [low, high], btype=btype, output="sos")
    else:
        norm = max(18.0, min(cutoff_hz, nyq * 0.97)) / nyq
        sos = signal.butter(order, norm, btype=btype, output="sos")
    return signal.sosfilt(sos, sig)


def peaking_eq(
    sig: np.ndarray,
    center_hz: float,
    q: float,
    gain_db: float,
    sr: int = SAMPLE_RATE,
) -> np.ndarray:
    """Biquad peaking EQ filter (used for Spectral Slotting around 1.8 - 3.4 kHz)."""
    a = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * math.pi * center_hz / sr
    alpha = math.sin(w0) / (2.0 * max(0.2, q))
    cos_w0 = math.cos(w0)

    b0 = 1.0 + alpha * a
    b1 = -2.0 * cos_w0
    b2 = 1.0 - alpha * a
    a0 = 1.0 + alpha / a
    a1 = -2.0 * cos_w0
    a2 = 1.0 - alpha / a

    b = np.array([b0 / a0, b1 / a0, b2 / a0], dtype=np.float64)
    a_coef = np.array([1.0, a1 / a0, a2 / a0], dtype=np.float64)
    return signal.lfilter(b, a_coef, sig)


def pink_noise(num_samples: int, seed: int = 101) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.standard_normal(num_samples)
    fft = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(num_samples, d=1.0 / SAMPLE_RATE)
    scale = np.ones_like(freqs)
    nz = freqs > 0
    scale[nz] = 1.0 / np.sqrt(freqs[nz])
    pink = np.fft.irfft(fft * scale, n=num_samples)
    m = np.max(np.abs(pink))
    return pink / m if m > 1e-9 else pink


def percussive_env(n: int, attack_ms: float, decay_tau_ms: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    att = max(0.0005, attack_ms * 0.001)
    tau = max(0.005, decay_tau_ms * 0.001)
    env = np.empty(n, dtype=np.float64)
    m_att = t < att
    env[m_att] = np.sin(0.5 * np.pi * t[m_att] / att)
    env[~m_att] = np.exp(-(t[~m_att] - att) / tau)
    fade = min(n // 8, int(0.004 * SAMPLE_RATE))
    if fade > 1:
        env[-fade:] *= np.linspace(1.0, 0.0, fade)
    return env


def smooth_pad_env(n: int, attack_sec: float, release_sec: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    dur = n / SAMPLE_RATE
    env = np.ones(n, dtype=np.float64)
    a = min(attack_sec, dur * 0.45)
    r = min(release_sec, dur * 0.45)
    if a > 0:
        m_a = t < a
        env[m_a] = 0.5 * (1.0 - np.cos(np.pi * t[m_a] / a))
    if r > 0:
        m_r = t > (dur - r)
        env[m_r] = np.minimum(env[m_r], 0.5 * (1.0 + np.cos(np.pi * (t[m_r] - (dur - r)) / r)))
    return env


def mix_at(canvas: np.ndarray, clip: np.ndarray, offset_sec: float, gain: float = 1.0) -> None:
    start = int(round(offset_sec * SAMPLE_RATE))
    if start < 0:
        clip = clip[-start:]
        start = 0
    if start >= len(canvas) or len(clip) == 0:
        return
    end = min(len(canvas), start + len(clip))
    canvas[start:end] += gain * clip[: end - start]


def apply_schroeder_tail(sig: np.ndarray, wet: float = 0.20, rt60_scale: float = 0.55) -> np.ndarray:
    """Smooth diffused multi-tap warm tail using prime-spaced delays with alternating polarity to prevent comb ringing."""
    delays_ms = [53.0, 79.0, 113.0, 149.0, 193.0, 241.0]
    acc = np.zeros_like(sig)
    norm_weight = 0.0
    for idx, d_ms in enumerate(delays_ms):
        g = (0.48 * rt60_scale) * math.exp(-0.26 * idx) * (1.0 if idx % 2 == 0 else -1.0)
        d_smp = int(round(d_ms * 0.001 * SAMPLE_RATE))
        if d_smp <= 0 or d_smp >= len(sig):
            continue
        delayed = np.zeros_like(sig)
        delayed[d_smp:] = sig[:-d_smp]
        acc += g * delayed
        norm_weight += abs(g)
    if norm_weight > 1e-6:
        acc /= max(1.0, norm_weight * 0.65)
    acc = butter_filter(acc, 1800.0, btype="low", order=2)
    return (1.0 - wet) * sig + wet * acc


def render_seamless_loop(
    render_fn: Callable[[int, float], np.ndarray],
    loop_sec: float,
    tail_sec: float = 2.5,
) -> np.ndarray:
    """
    Synthesizes `loop_sec + tail_sec` samples, wraps any decay/reverb tails past `loop_sec`
    back onto the beginning `[0 .. tail_sec]`, and applies an exact boundary continuity blend
    so `sample[N-1] -> sample[0]` loops seamlessly with zero clicks or rhythm drift.
    """
    loop_samples = int(round(loop_sec * SAMPLE_RATE))
    tail_samples = min(loop_samples - 1, int(round(tail_sec * SAMPLE_RATE)))
    total_samples = loop_samples + tail_samples

    raw = render_fn(total_samples, loop_sec)
    looped = raw[:loop_samples].copy()
    if tail_samples > 0 and len(raw) > loop_samples:
        avail = min(tail_samples, len(raw) - loop_samples)
        # Equal-cosine fade on wrapped tail edge
        tail = raw[loop_samples : loop_samples + avail].copy()
        edge = min(avail, int(0.08 * SAMPLE_RATE))
        if edge > 1:
            tail[-edge:] *= np.linspace(1.0, 0.0, edge)
        looped[:avail] += tail

    return looped


def finalize_bgm(
    sig: np.ndarray,
    spectral_slot_dip_db: float = 0.0,
    target_rms_dbfs: float = -18.5,
    max_peak: float = PEAK_HEADROOM,
) -> np.ndarray:
    """Apply optional SFX spectral slotting, loudness normalization, ceiling limiting, and int16 PCM."""
    sig = sig - np.mean(sig)
    sig = butter_filter(sig, 32.0, btype="high", order=2)

    if abs(spectral_slot_dip_db) > 0.05:
        # Carve warm spectral space for Core SFX (1.8 kHz - 3.4 kHz)
        sig = peaking_eq(sig, center_hz=2500.0, q=1.1, gain_db=spectral_slot_dip_db)

    # Gentle loudness scaling toward target RMS
    rms = float(np.sqrt(np.mean(sig ** 2)))
    if rms > 1e-8:
        target_rms = 10.0 ** (target_rms_dbfs / 20.0)
        desired_gain = target_rms / rms
        peak = float(np.max(np.abs(sig)))
        safe_gain = min(desired_gain, (max_peak * 1.15) / max(peak, 1e-8))
        sig = sig * safe_gain

    # Transparent soft-knee limiter ensuring Peak <= max_peak (< -1.0 dBFS)
    sig = max_peak * np.tanh(sig / max(1e-6, max_peak * 1.05))
    peak_after = float(np.max(np.abs(sig)))
    if peak_after > max_peak:
        sig *= max_peak / peak_after

    # Ultra-short 1.5ms wrap continuity smooth at exact loop seam
    seam = min(64, len(sig) // 20)
    if seam > 4:
        mid = 0.5 * (sig[0] + sig[-1])
        w = np.linspace(0.0, 1.0, seam)
        sig[:seam] = sig[:seam] * w + mid * (1.0 - w)
        sig[-seam:] = sig[-seam:] * (1.0 - w) + mid * w

    return np.clip(np.round(sig * 32767.0), -32768, 32767).astype(np.int16)


# =============================================================================
# INSTRUMENT VOICES FOR ADAPTIVE BGM
# =============================================================================

def singing_bowl_pad(
    chord_notes: List[str],
    dur_sec: float,
    attack_sec: float = 0.85,
    release_sec: float = 1.40,
    shimmer: float = 0.35,
    lfo_hz: float = 0.25,
) -> np.ndarray:
    """Warm Silk & Singing Bowl Pad tuned to avoid metallic intermodulation buzz or ear fatigue."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    env = smooth_pad_env(n, attack_sec, release_sec)
    lfo = 0.78 + 0.22 * np.sin(2.0 * np.pi * lfo_hz * t)
    breath_octave = 0.55 + 0.45 * np.sin(2.0 * np.pi * 0.25 * t)

    sig = np.zeros(n, dtype=np.float64)
    for idx, note in enumerate(chord_notes):
        f = NOTE_FREQ[note]
        detune = 1.0 + (0.0007 if idx % 2 == 0 else -0.0006)
        fundamental = (
            0.62 * np.sin(2.0 * np.pi * f * t)
            + 0.38 * np.sin(2.0 * np.pi * f * detune * t)
        )
        warm_2nd = (0.08 + 0.05 * shimmer * breath_octave) * np.sin(2.0 * np.pi * (f * 2.0) * t)
        # Keep inharmonic bowl partial whisper-quiet to preserve warmth without buzzing
        bowl_partial = shimmer * 0.008 * np.sin(2.0 * np.pi * (f * 2.756) * t) * np.exp(-t / max(0.8, dur_sec * 0.4))
        sig += fundamental + warm_2nd + bowl_partial

    sig = (sig / max(1, len(chord_notes))) * env * lfo
    return butter_filter(sig, 1800.0, btype="low", order=2)


def pizzicato_wood_bass(note: str, dur_sec: float = 0.55, punch: float = 1.0) -> np.ndarray:
    """Round woody bass pizzicato tailored for phone speakers (fundamental + warm 2nd harmonic)."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f = NOTE_FREQ[note]
    env = percussive_env(n, attack_ms=3.0, decay_tau_ms=175.0)
    h2_env = percussive_env(n, attack_ms=2.0, decay_tau_ms=95.0)

    # Slight initial string pitch settle
    f_inst = f * (1.0 + 0.014 * np.exp(-t / 0.015))
    phase = 2.0 * np.pi * np.cumsum(f_inst) / SAMPLE_RATE
    raw = np.sin(phase) * env + (0.58 * punch) * np.sin(2.0 * phase) * h2_env + 0.16 * np.sin(3.0 * phase) * h2_env
    return np.tanh(raw * 1.15)


def guzheng_note(note: str, dur_sec: float = 1.1, brightness: float = 0.85, seed: int = 1) -> np.ndarray:
    """Delicate Guzheng string pluck with natural wood resonance and low ear fatigue."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f = NOTE_FREQ[note]
    bend = 1.0 + 0.008 * np.exp(-t / 0.022)
    out = np.zeros(n, dtype=np.float64)

    for mult, amp, tau in [
        (1.0, 1.00, 340.0),
        (2.0, 0.52 * brightness, 230.0),
        (3.0, 0.28 * brightness, 160.0),
        (4.0, 0.14 * brightness, 110.0),
    ]:
        if f * mult >= SAMPLE_RATE * 0.44:
            continue
        phase = 2.0 * np.pi * np.cumsum(f * mult * bend) / SAMPLE_RATE
        out += amp * np.sin(phase) * percussive_env(n, 2.0, tau)

    pick = butter_filter(pink_noise(n, seed=seed + int(f)), (1200.0, 3800.0), btype="band")
    out += 0.10 * brightness * pick * percussive_env(n, 0.8, 5.0)
    return butter_filter(out, 5500.0, btype="low", order=2)


def kalimba_tine(note: str, dur_sec: float = 0.45) -> np.ndarray:
    """Warm thumb-piano tine for light arpeggio pulse in Core Flow."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f = NOTE_FREQ[note]
    env1 = percussive_env(n, 1.8, 125.0)
    env2 = percussive_env(n, 1.0, 35.0)
    return (
        np.sin(2.0 * np.pi * f * t) * env1
        + 0.25 * np.sin(2.0 * np.pi * (f * 2.0) * t) * env1
        + 0.14 * np.sin(2.0 * np.pi * (f * 3.92) * t) * env2
    )


def xiao_dizi_flute(
    note: str,
    dur_sec: float,
    breath_amount: float = 0.16,
    vib_hz: float = 5.2,
    vib_depth: float = 0.0055,
    seed: int = 77,
) -> np.ndarray:
    """Expressive bamboo Xiao / Dizi flute phrase with delayed natural vibrato & air breath."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f = NOTE_FREQ[note]
    env = smooth_pad_env(n, attack_sec=min(0.11, dur_sec * 0.28), release_sec=min(0.22, dur_sec * 0.35))

    vib_ramp = np.clip((t - 0.12) / 0.22, 0.0, 1.0)
    f_inst = f * (1.0 + vib_depth * vib_ramp * np.sin(2.0 * np.pi * vib_hz * t))
    phase = 2.0 * np.pi * np.cumsum(f_inst) / SAMPLE_RATE

    tone = (
        np.sin(phase)
        + 0.28 * np.sin(2.0 * phase)
        + 0.09 * np.sin(3.0 * phase)
    )
    breath = butter_filter(pink_noise(n, seed=seed), (max(280.0, f * 0.8), min(4600.0, f * 5.0)), btype="band")
    return (0.85 * tone + breath_amount * breath) * env


def mokugyo_tick(pitch_hz: float = 540.0, dur_sec: float = 0.11) -> np.ndarray:
    """Gentle hollow wooden fish temple block (Mộc Ngư) keeping soft Zen groove."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    env = percussive_env(n, attack_ms=0.9, decay_tau_ms=26.0)
    sig = (
        np.sin(2.0 * np.pi * pitch_hz * t) * env
        + 0.42 * np.sin(2.0 * np.pi * (pitch_hz * 1.56) * t) * percussive_env(n, 0.8, 16.0)
    )
    return butter_filter(sig, 2600.0, btype="low", order=2)


def soft_taiko_hit(freq_hz: float = 92.5, dur_sec: float = 0.36, skin_amt: float = 0.32) -> np.ndarray:
    """Warm felt-mallet Taiko strike (soft skin, punchy fundamental)."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    f_inst = freq_hz * (1.0 + 0.65 * np.exp(-t / 0.022))
    phase = 2.0 * np.pi * np.cumsum(f_inst) / SAMPLE_RATE
    body = np.sin(phase) * percussive_env(n, 2.5, 110.0)
    skin = butter_filter(pink_noise(n, seed=int(freq_hz) + 19), (140.0, 950.0), btype="band")
    return np.tanh((body + skin_amt * skin * percussive_env(n, 1.5, 24.0)) * 1.25)


def bamboo_shaker_16th(accent: float = 1.0, seed: int = 12) -> np.ndarray:
    """Crisp soft bamboo shaker for Climax Double-Time momentum."""
    n = int(0.075 * SAMPLE_RATE)
    env = percussive_env(n, attack_ms=2.2, decay_tau_ms=19.0)
    shk = butter_filter(pink_noise(n, seed=seed), (3400.0, 7800.0), btype="band")
    return accent * shk * env


def flowing_stream_bed(num_samples: int, seed: int = 88, lfo_hz: float = 0.15) -> np.ndarray:
    """Organic gentle stream ambience bed without harsh white-noise hiss."""
    t = np.arange(num_samples, dtype=np.float64) / SAMPLE_RATE
    raw = pink_noise(num_samples, seed=seed)
    water = butter_filter(raw, (240.0, 1450.0), btype="band", order=3)
    swell = 0.72 + 0.28 * np.sin(2.0 * np.pi * lfo_hz * t)
    return water * swell


def soft_water_drop(f_start: float = 420.0, f_end: float = 620.0, dur_sec: float = 0.095) -> np.ndarray:
    """Warm, dark-filtered pond droplet accent free of harsh high-mid transients."""
    n = max(1, int(round(dur_sec * SAMPLE_RATE)))
    t = np.arange(n, dtype=np.float64) / SAMPLE_RATE
    k = math.log(max(1.01, f_end / max(20.0, f_start))) / max(1e-4, dur_sec)
    phase = 2.0 * np.pi * f_start * (np.exp(k * t) - 1.0) / k
    env = percussive_env(n, attack_ms=4.0, decay_tau_ms=24.0)
    return butter_filter(np.sin(phase) * env, 1100.0, btype="low", order=2)


# =============================================================================
# 7 ADAPTIVE BGM COMPOSITIONS (PHASE-LOCKED & MANIFEST-ALIGNED)
# =============================================================================

def synth_bgm_menu_zen() -> np.ndarray:
    """
    1. BGM_MENU_ZEN.wav (72 BPM, 8 bars = 26.666667s, D Major Pentatonic)
    Spacious hydro-zen courtyard: gentle flowing stream + warm Singing Bowl chord pads
    (Dmaj9 -> Gmaj7 -> Bm7 -> Aadd9) + sparse Guzheng + delicate Xiao flute & wind chimes.
    """
    bpm = 72.0
    beat = 60.0 / bpm  # 0.8333333s
    bar = 4.0 * beat   # 3.3333333s
    loop_sec = 8.0 * bar  # 26.666667s

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Layer 1: Gentle zen stream ambience (0.1125 Hz subtle breathing)
        out += 0.055 * flowing_stream_bed(total_samples, seed=108, lfo_hz=3.0 / loop_sec)

        # Layer 2: 8-bar Singing Bowl & Pad progression
        chords = [
            (0 * bar, 2 * bar, ["D3", "A3", "E4", "F#4"], 0.35),   # Bars 1-2: Dmaj9
            (2 * bar, 2 * bar, ["G2", "D3", "F#4", "B4"], 0.38),   # Bars 3-4: Gmaj7
            (4 * bar, 2 * bar, ["B2", "F#3", "D4", "A4"], 0.36),   # Bars 5-6: Bm7
            (6 * bar, 2 * bar, ["A2", "E3", "B3", "F#4"], 0.34),   # Bars 7-8: Aadd9 (6)
        ]
        for start_s, dur_s, notes, shim in chords:
            pad = singing_bowl_pad(notes, dur_s + 0.8, attack_sec=1.0, release_sec=1.3, shimmer=shim, lfo_hz=0.22)
            mix_at(out, pad, start_s, gain=0.42)

        # Layer 3: Sparse meditative Guzheng arpeggio motif (wide negative space)
        guzheng_events = [
            # Bar 1-2 (Dmaj9)
            (0.0 * beat, "D4", 0.34), (1.5 * beat, "A4", 0.30), (3.0 * beat, "F#5", 0.36),
            (4.5 * beat, "E5", 0.28), (6.0 * beat, "D5", 0.32), (7.5 * beat, "A4", 0.24),
            # Bar 3-4 (Gmaj7)
            (8.0 * beat, "G3", 0.34), (9.5 * beat, "D4", 0.30), (11.0 * beat, "B4", 0.35),
            (12.5 * beat, "F#5", 0.32), (14.0 * beat, "D5", 0.28),
            # Bar 5-6 (Bm7)
            (16.0 * beat, "B3", 0.34), (17.5 * beat, "F#4", 0.30), (19.0 * beat, "D5", 0.36),
            (20.5 * beat, "E5", 0.30), (22.0 * beat, "A4", 0.28),
            # Bar 7-8 (A6 -> resolve gently)
            (24.0 * beat, "A3", 0.32), (25.5 * beat, "E4", 0.28), (27.0 * beat, "B4", 0.34),
            (28.5 * beat, "F#5", 0.32), (30.0 * beat, "E5", 0.28), (31.0 * beat, "A4", 0.22),
        ]
        for idx, (beat_t, note, vel) in enumerate(guzheng_events):
            mix_at(out, guzheng_note(note, dur_sec=2.1, brightness=0.72, seed=20 + idx), beat_t, gain=vel)

        # Layer 4: Delicate Xiao bamboo flute answering phrases
        flute_phrases = [
            (2.0 * beat, "A5", 2.2 * beat, 0.20),
            (5.0 * beat, "F#5", 2.0 * beat, 0.18),
            (10.0 * beat, "D6", 2.4 * beat, 0.20),
            (13.0 * beat, "B5", 2.0 * beat, 0.18),
            (18.0 * beat, "F#5", 2.2 * beat, 0.19),
            (21.0 * beat, "E5", 2.4 * beat, 0.17),
            (26.5 * beat, "B5", 2.0 * beat, 0.18),
            (29.0 * beat, "A5", 2.5 * beat, 0.17),
        ]
        for idx, (t_s, note, dur, vel) in enumerate(flute_phrases):
            mix_at(out, xiao_dizi_flute(note, dur, breath_amount=0.18, seed=90 + idx), t_s, gain=vel)

        return apply_schroeder_tail(out, wet=0.28, rt60_scale=0.68)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.8)
    return finalize_bgm(looped, spectral_slot_dip_db=0.0, target_rms_dbfs=-19.5)


def synth_bgm_codex_sanctuary() -> np.ndarray:
    """
    2. BGM_CODEX_SANCTUARY.wav (72 BPM, 26.666667s, phase-locked with Menu)
    Warm, airy Fish Collection Sanctuary:
    Open consonant D Major voicings + natural breathing gaps + sparse Guzheng & Kalimba
    + low-mid Xiao flute (<= 370 Hz) + dark pond droplets. Zero ear fatigue or metallic ringing.
    """
    bpm = 72.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    loop_sec = 8.0 * bar  # Exact match to BGM_MENU_ZEN (1,176,000 samples)

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Gentle airy Zen stream bed (low level, breathing slowly across the loop)
        out += 0.038 * flowing_stream_bed(total_samples, seed=108, lfo_hz=2.0 / loop_sec)

        # Open consonant harmonic cushions with natural breathing spaces (dur_s * 0.88)
        # Strictly Octaves, Fifths & warm open Thirds — zero tritone or semitone beating clusters
        chords = [
            (0 * bar, 2 * bar, ["D3", "A3", "F#4"], 0.25),   # Bars 1-2: Dmaj open
            (2 * bar, 2 * bar, ["G2", "D3", "B3"], 0.24),    # Bars 3-4: G6 open
            (4 * bar, 2 * bar, ["B2", "F#3", "D4"], 0.25),   # Bars 5-6: Bm open
            (6 * bar, 2 * bar, ["A2", "E3", "C#4"], 0.22),   # Bars 7-8: A open
        ]
        for start_s, dur_s, notes, shim in chords:
            pad = singing_bowl_pad(
                notes,
                dur_s * 0.88,
                attack_sec=0.85,
                release_sec=1.40,
                shimmer=shim,
                lfo_hz=0.22,
            )
            mix_at(out, pad, start_s, gain=0.18)

        # Warm, sparse low-mid Guzheng & Kalimba pentatonic arpeggios (D3 - A4 range)
        plucked_motif = [
            (0.0 * beat, "D3", "guzheng", 0.30),
            (1.5 * beat, "A3", "kalimba", 0.26),
            (3.0 * beat, "F#4", "guzheng", 0.28),
            (5.5 * beat, "D4", "kalimba", 0.24),
            (8.0 * beat, "G3", "guzheng", 0.30),
            (9.5 * beat, "D4", "kalimba", 0.26),
            (11.5 * beat, "B3", "guzheng", 0.25),
            (13.5 * beat, "D4", "kalimba", 0.24),
            (16.0 * beat, "B3", "guzheng", 0.29),
            (17.5 * beat, "F#4", "kalimba", 0.26),
            (19.5 * beat, "A4", "guzheng", 0.26),
            (21.5 * beat, "D4", "kalimba", 0.23),
            (24.0 * beat, "A3", "guzheng", 0.28),
            (25.5 * beat, "D4", "kalimba", 0.25),
            (27.5 * beat, "F#4", "guzheng", 0.26),
            (29.5 * beat, "A4", "kalimba", 0.24),
        ]
        for idx, (beat_t, note, instr, vel) in enumerate(plucked_motif):
            if instr == "guzheng":
                clip = guzheng_note(note, dur_sec=2.1, brightness=0.45, seed=50 + idx)
                clip = butter_filter(clip, 2200.0, btype="low", order=2)
            else:
                clip = kalimba_tine(note, dur_sec=0.65)
                clip = butter_filter(clip, 1900.0, btype="low", order=2)
            mix_at(out, clip, beat_t, gain=vel)

        # Warm low-register bamboo Xiao flute whispers (<= F#4 / 370 Hz, zero piercing highs)
        flute_notes = [
            (2.5 * beat, "D4", 2.0 * beat, 0.11),
            (10.5 * beat, "B3", 2.2 * beat, 0.11),
            (18.5 * beat, "F#4", 2.0 * beat, 0.10),
            (26.0 * beat, "E4", 2.2 * beat, 0.10),
            (30.0 * beat, "A3", 1.8 * beat, 0.10),
        ]
        for idx, (beat_t, note, dur_s, vel) in enumerate(flute_notes):
            flute = xiao_dizi_flute(note, dur_s, breath_amount=0.12, vib_hz=4.4, vib_depth=0.0018, seed=90 + idx)
            flute = butter_filter(flute, 1500.0, btype="low", order=2)
            mix_at(out, flute, beat_t, gain=vel)

        # Gentle low-frequency pond water droplets giving open space & depth
        droplet_slots = [
            (4.25 * beat, 420.0, 560.0),
            (14.5 * beat, 460.0, 610.0),
            (22.25 * beat, 410.0, 540.0),
            (28.5 * beat, 440.0, 590.0),
        ]
        for beat_t, f0, f1 in droplet_slots:
            mix_at(out, soft_water_drop(f_start=f0, f_end=f1, dur_sec=0.095), beat_t, gain=0.06)

        wet_sig = apply_schroeder_tail(out, wet=0.14, rt60_scale=0.50)
        return butter_filter(wet_sig, 2400.0, btype="low", order=3)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.8)
    return finalize_bgm(looped, spectral_slot_dip_db=-1.0, target_rms_dbfs=-23.5)


def synth_bgm_game_flow() -> np.ndarray:
    """
    3. BGM_GAME_FLOW.wav (Stem A — Core Bed) (96 BPM, 8 bars = 20.000s / 882,000 samples)
    D Major Pentatonic fluid groove:
    - Round woody bass pizzicato (D2 -> B2 -> G2 -> A2)
    - Soft Mokugyo wooden-block offbeat pulse
    - Flowing Kalimba & Guzheng arpeggios with -3.5 dB EQ dip @ 2.5 kHz for SFX clarity!
    """
    bpm = 96.0
    beat = 60.0 / bpm   # 0.625s
    eighth = 0.5 * beat # 0.3125s
    bar = 4.0 * beat    # 2.500s
    loop_sec = 8.0 * bar  # Exact 20.000s (882,000 samples)

    # Chord progression across 8 bars (2 bars per chord, repeating gently with bar 5-8 variation)
    chord_roots = [
        ("D2", "A2", ["D3", "F#4", "A4", "E5"]),   # Bar 1: Dmaj9
        ("D2", "A2", ["D3", "F#4", "A4", "D5"]),   # Bar 2
        ("B2", "F#2", ["B2", "D4", "F#4", "A4"]),  # Bar 3: Bm7
        ("B2", "F#2", ["B2", "D4", "F#4", "E5"]),  # Bar 4
        ("G2", "D2", ["G2", "D4", "F#4", "B4"]),   # Bar 5: Gmaj7
        ("G2", "D2", ["G2", "E4", "A4", "B4"]),    # Bar 6: G6add9
        ("A2", "E2", ["A2", "E4", "F#4", "D5"]),   # Bar 7: A13sus
        ("A2", "E2", ["A2", "E4", "A4", "F#5"]),   # Bar 8: A6
    ]

    arp_patterns = [
        ["D4", "A4", "E5", "F#5", "A4", "D5", "F#4", "A4"],
        ["D4", "A4", "F#5", "D5", "E5", "A4", "D4", "F#4"],
        ["B3", "F#4", "D5", "E5", "F#4", "A4", "D5", "F#4"],
        ["B3", "F#4", "A4", "D5", "F#5", "D5", "A4", "F#4"],
        ["G3", "D4", "B4", "F#5", "D5", "B4", "A4", "D4"],
        ["G3", "D4", "A4", "B4", "E5", "D5", "B4", "A4"],
        ["A3", "E4", "B4", "D5", "F#5", "D5", "E5", "B4"],
        ["A3", "E4", "A4", "F#5", "E5", "D5", "B4", "A4"],
    ]

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Subtle hydro-zen current underneath
        out += 0.028 * flowing_stream_bed(total_samples, seed=202, lfo_hz=4.0 / loop_sec)

        for b_idx in range(8):
            b_start = b_idx * bar
            root, fifth, pad_notes = chord_roots[b_idx]

            # Warm singing-bowl cushion per bar (low level to leave transient space)
            mix_at(out, singing_bowl_pad(pad_notes, bar + 0.35, attack_sec=0.35, release_sec=0.55, shimmer=0.25), b_start, gain=0.22)

            # Woody Pizzicato Bass (dotted quarter / warm bounce: beats 0, 1.5, 2.5, 3.5)
            mix_at(out, pizzicato_wood_bass(root, 0.55, punch=1.0), b_start + 0.0 * beat, gain=0.46)
            mix_at(out, pizzicato_wood_bass(fifth, 0.45, punch=0.8), b_start + 1.5 * beat, gain=0.34)
            mix_at(out, pizzicato_wood_bass(root, 0.50, punch=0.9), b_start + 2.5 * beat, gain=0.40)
            if b_idx % 2 == 1:
                mix_at(out, pizzicato_wood_bass(fifth, 0.40, punch=0.75), b_start + 3.5 * beat, gain=0.30)

            # Subtle Mokugyo temple block pulse keeping calm arcade momentum
            for beat_i in range(4):
                t_b = b_start + beat_i * beat
                pitch = 493.88 if beat_i % 2 == 0 else 587.33  # B4 / D5 wood resonance
                gain_m = 0.14 if beat_i in (1, 3) else 0.08
                mix_at(out, mokugyo_tick(pitch), t_b, gain=gain_m)
                if beat_i in (0, 2):
                    mix_at(out, mokugyo_tick(659.25), t_b + 0.5 * beat, gain=0.065)

            # Flowing 8th-note Kalimba + Guzheng accents
            seq = arp_patterns[b_idx]
            for s_idx, note in enumerate(seq):
                t_n = b_start + s_idx * eighth
                # Kalimba carries the fluid pulse; Guzheng doubles downbeat & beat 3 for warmth
                vel_k = 0.25 if s_idx % 2 == 0 else 0.18
                mix_at(out, kalimba_tine(note, dur_sec=0.42), t_n, gain=vel_k)
                if s_idx in (0, 3, 6):
                    mix_at(out, guzheng_note(note, dur_sec=1.1, brightness=0.75, seed=b_idx * 10 + s_idx), t_n, gain=0.22)

        return apply_schroeder_tail(out, wet=0.18, rt60_scale=0.52)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.0)
    # Carve -4.5 dB Spectral Slot around 2.5 kHz & lower bed headroom (-19.8 dBFS) so SFX cut cleanly
    return finalize_bgm(looped, spectral_slot_dip_db=-4.5, target_rms_dbfs=-19.8)


def synth_bgm_stem_climax() -> np.ndarray:
    """
    4. BGM_STEM_CLIMAX.wav (Stem B — Climax / Fever Double-Time)
    96 BPM Double-Time Feel, exact 20.000s (882,000 samples) phase-locked with BGM_GAME_FLOW.wav!
    Adds driving felt Taiko percussion, 16th-note bamboo shaker momentum,
    soaring Dizi flute lead (D5 - F#5 - A5 - B5 - D6), and radiant D Major Add9 harmonics.
    Designed to stack cleanly ON TOP OF BGM_GAME_FLOW without muddying low-end or clashing!
    """
    bpm = 96.0
    beat = 60.0 / bpm       # 0.625s
    sixteenth = 0.25 * beat # 0.15625s
    bar = 4.0 * beat        # 2.500s
    loop_sec = 8.0 * bar    # Exact 20.000s (882,000 samples)

    # Soaring Dizi melody in D Major Add9 (plays complementarily above Core Bed)
    lead_phrases = [
        # Bars 1-2 (Bright heroic call)
        (0.0 * beat, "D5", 1.5 * beat, 0.30),
        (1.5 * beat, "F#5", 1.0 * beat, 0.32),
        (2.5 * beat, "A5", 1.5 * beat, 0.36),
        (4.0 * beat, "B5", 1.5 * beat, 0.34),
        (5.5 * beat, "A5", 1.0 * beat, 0.30),
        (6.5 * beat, "F#5", 1.5 * beat, 0.28),
        # Bars 3-4 (Rising anticipation)
        (8.0 * beat, "D5", 1.0 * beat, 0.30),
        (9.0 * beat, "E5", 1.0 * beat, 0.32),
        (10.0 * beat, "F#5", 1.5 * beat, 0.34),
        (11.5 * beat, "A5", 1.5 * beat, 0.36),
        (13.0 * beat, "D6", 2.0 * beat, 0.40),
        (15.0 * beat, "B5", 1.0 * beat, 0.32),
        # Bars 5-6 (Celestial Add9 peak)
        (16.0 * beat, "B5", 1.5 * beat, 0.35),
        (17.5 * beat, "D6", 1.5 * beat, 0.38),
        (19.0 * beat, "E6", 1.5 * beat, 0.40),
        (20.5 * beat, "D6", 1.5 * beat, 0.36),
        (22.0 * beat, "B5", 1.0 * beat, 0.32),
        (23.0 * beat, "A5", 1.0 * beat, 0.30),
        # Bars 7-8 (Resolution drive)
        (24.0 * beat, "A5", 1.5 * beat, 0.34),
        (25.5 * beat, "B5", 1.0 * beat, 0.36),
        (26.5 * beat, "D6", 2.0 * beat, 0.40),
        (28.5 * beat, "A5", 1.5 * beat, 0.34),
        (30.0 * beat, "F#5", 1.5 * beat, 0.30),
    ]

    # Upper chord aura matching Core Bed's harmonic changes
    climax_auras = [
        (0 * bar, 2 * bar, ["F#4", "A4", "E5", "D6"]),
        (2 * bar, 2 * bar, ["D4", "F#4", "A4", "B5"]),
        (4 * bar, 2 * bar, ["D4", "G4", "B4", "E5"]),
        (6 * bar, 2 * bar, ["E4", "A4", "D5", "F#5"]),
    ]

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        for start_s, dur_s, notes in climax_auras:
            pad = singing_bowl_pad(notes, dur_s + 0.4, attack_sec=0.25, release_sec=0.45, shimmer=0.65, lfo_hz=0.8)
            mix_at(out, pad, start_s, gain=0.26)

        for b_idx in range(8):
            b_start = b_idx * bar

            # Driving syncopated Taiko accents (skip beats 0.0 & 2.0 so low kicks don't double Core Bed)
            taiko_hits = [(1.5, 110.0, 0.24), (3.0, 110.0, 0.28), (3.75, 146.83, 0.22)]
            for bt, f_hz, vel in taiko_hits:
                mix_at(out, soft_taiko_hit(f_hz, dur_sec=0.32, skin_amt=0.42), b_start + bt * beat, gain=vel)

            # Continuous 16th-note Double-Time bamboo shaker groove
            for s16 in range(16):
                acc = 0.24 if s16 % 4 == 0 else (0.17 if s16 % 2 == 0 else 0.11)
                mix_at(out, bamboo_shaker_16th(accent=acc, seed=300 + b_idx * 16 + s16), b_start + s16 * sixteenth, gain=1.0)

        for idx, (t_s, note, dur, vel) in enumerate(lead_phrases):
            mix_at(out, xiao_dizi_flute(note, dur, breath_amount=0.14, vib_hz=5.8, seed=400 + idx), t_s, gain=vel)

        return apply_schroeder_tail(out, wet=0.22, rt60_scale=0.55)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.0)
    # High-pass gently at 95 Hz & carve -3.5 dB @ 2.5 kHz so stacking over Core Bed stays crystal clear
    looped = butter_filter(looped, 95.0, btype="high", order=2)
    return finalize_bgm(looped, spectral_slot_dip_db=-3.5, target_rms_dbfs=-20.5)


def synth_bgm_stem_danger() -> np.ndarray:
    """
    5. BGM_STEM_DANGER.wav (Stem C — Danger / LoseGrace Tension Layer)
    96 BPM Synced Tension, exact 20.000s (882,000 samples) phase-locked with BGM_GAME_FLOW.wav!
    Modal shift onto B2 (123.47 Hz) / F#3 (185.00 Hz) heartbeat pulse + tense bamboo tremolo.
    Stays inside D-E-F#-A-B notes so it layers harmoniously over Core Bed without dissonance!
    """
    bpm = 96.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    loop_sec = 8.0 * bar  # Exact 20.000s (882,000 samples)

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Dark B Minor tension pad (B2 - F#3 - D4 - A4)
        for b_idx in range(4):
            pad = singing_bowl_pad(["B2", "F#3", "D4", "A4"], 2.0 * bar + 0.3, attack_sec=0.35, release_sec=0.5, shimmer=0.30, lfo_hz=1.6)
            mix_at(out, pad, b_idx * 2.0 * bar, gain=0.28)

        # Double-heartbeat Lub-Dub pulse on every 2 beats (matching 96 BPM grid cleanly)
        for b_idx in range(8):
            b_start = b_idx * bar
            for half in (0.0, 2.0 * beat):
                t_lub = b_start + half
                t_dub = t_lub + 0.24 * beat  # Tight 150ms Lub-Dub spacing
                mix_at(out, soft_taiko_hit(freq_hz=82.41, dur_sec=0.28, skin_amt=0.25), t_lub, gain=0.68)
                mix_at(out, soft_taiko_hit(freq_hz=92.50, dur_sec=0.34, skin_amt=0.35), t_dub, gain=0.88)

            # Nervous dry bamboo ticks on off-beats (beats 1, 2, 3, 4 eighth subdivisions)
            for s8 in range(8):
                t_tick = b_start + s8 * 0.5 * beat
                p_hz = 739.99 if s8 % 2 == 1 else 493.88  # F#5 / B4 tense interval
                tick_g = 0.20 if s8 % 2 == 1 else 0.12
                mix_at(out, mokugyo_tick(p_hz, dur_sec=0.075), t_tick, gain=tick_g)

            # High tense flute shimmer sustain on bars 3-4 and 7-8
            if b_idx in (2, 3, 6, 7):
                mix_at(out, xiao_dizi_flute("F#5", bar * 0.9, breath_amount=0.26, vib_hz=7.5, vib_depth=0.008, seed=550 + b_idx), b_start, gain=0.16)

        return apply_schroeder_tail(out, wet=0.16, rt60_scale=0.45)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=1.5)
    return finalize_bgm(looped, spectral_slot_dip_db=-3.0, target_rms_dbfs=-20.0)


def synth_bgm_result_win_loop() -> np.ndarray:
    """
    6. BGM_RESULT_WIN_LOOP.wav (96 BPM, 4 bars = 10.000s, D Major Triumph Pad & Chimes)
    Plays softly beneath VictoryPopup after SFX_RESULT_WIN_FANFARE finishes.
    """
    bpm = 96.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    loop_sec = 4.0 * bar  # 10.000s (441,000 samples)

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Radiant D Major -> G Major -> A Major triumph cushion
        chords = [
            (0 * bar, 2 * bar, ["D3", "F#4", "A4", "D5", "E5"]),
            (2 * bar, 1 * bar, ["G2", "B3", "D4", "F#4", "A4"]),
            (3 * bar, 1 * bar, ["A2", "E4", "A4", "B4", "D5"]),
        ]
        for start_s, dur_s, notes in chords:
            mix_at(out, singing_bowl_pad(notes, dur_s + 0.6, attack_sec=0.55, release_sec=0.75, shimmer=0.75, lfo_hz=0.35), start_s, gain=0.48)

        # Celebratory jade chime & guzheng sparkle arpeggios
        sparkles = [
            (0.0 * beat, "D5", 0.34), (1.0 * beat, "F#5", 0.32), (2.0 * beat, "A5", 0.36), (3.0 * beat, "D6", 0.38),
            (4.5 * beat, "A5", 0.30), (6.0 * beat, "F#5", 0.32), (7.0 * beat, "E5", 0.28),
            (8.0 * beat, "G4", 0.32), (9.0 * beat, "B4", 0.34), (10.0 * beat, "D5", 0.36), (11.0 * beat, "F#5", 0.34),
            (12.0 * beat, "A4", 0.32), (13.0 * beat, "E5", 0.34), (14.5 * beat, "A5", 0.38),
        ]
        for idx, (bt, note, vel) in enumerate(sparkles):
            mix_at(out, guzheng_note(note, dur_sec=1.9, brightness=1.05, seed=600 + idx), bt, gain=vel)

        return apply_schroeder_tail(out, wet=0.32, rt60_scale=0.65)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.0)
    return finalize_bgm(looped, spectral_slot_dip_db=0.0, target_rms_dbfs=-20.0)


def synth_bgm_result_lose_ambience() -> np.ndarray:
    """
    7. BGM_RESULT_LOSE_AMBIENCE.wav (12.000s seamless pond ambience + distant bamboo chime)
    Plays quietly under FailedPopup after SFX_RESULT_LOSE_SIGH, inviting 'Play On (Revive)'.
    """
    loop_sec = 12.0

    def render(total_samples: int, _loop_s: float) -> np.ndarray:
        out = np.zeros(total_samples, dtype=np.float64)

        # Still midnight pond water bed
        out += 0.08 * flowing_stream_bed(total_samples, seed=777, lfo_hz=2.0 / loop_sec)

        # Warm quiet B Minor 9 pad (B2 - F#3 - D4 - A4)
        mix_at(out, singing_bowl_pad(["B2", "F#3", "D4", "A4"], 6.4, attack_sec=1.4, release_sec=1.6, shimmer=0.32, lfo_hz=0.16), 0.0, gain=0.35)
        mix_at(out, singing_bowl_pad(["G2", "D3", "B3", "F#4"], 6.4, attack_sec=1.4, release_sec=1.6, shimmer=0.30, lfo_hz=0.16), 6.0, gain=0.33)

        # Gentle distant flute sigh & soft chimes
        mix_at(out, xiao_dizi_flute("F#4", 2.8, breath_amount=0.22, seed=780), 1.0, gain=0.18)
        mix_at(out, xiao_dizi_flute("D4", 3.0, breath_amount=0.24, seed=781), 6.8, gain=0.16)
        mix_at(out, guzheng_note("B4", dur_sec=2.2, brightness=0.55, seed=782), 3.6, gain=0.20)
        mix_at(out, guzheng_note("A4", dur_sec=2.4, brightness=0.55, seed=783), 9.4, gain=0.18)

        return apply_schroeder_tail(out, wet=0.34, rt60_scale=0.68)

    looped = render_seamless_loop(render, loop_sec=loop_sec, tail_sec=2.5)
    return finalize_bgm(looped, spectral_slot_dip_db=0.0, target_rms_dbfs=-22.5)


# =============================================================================
# REGISTRY & CLI RUNNER
# =============================================================================

def build_bgm_registry() -> List[BgmSpec]:
    return [
        BgmSpec(
            "BGM_MENU_ZEN",
            72.0,
            26.666667,
            "D Major Pentatonic",
            "-19.5 dBFS RMS",
            "Courtyard hydro-zen flow: stream bed, singing bowls, Guzheng & Xiao flute",
            synth_bgm_menu_zen,
        ),
        BgmSpec(
            "BGM_CODEX_SANCTUARY",
            72.0,
            26.666667,
            "D Major Pentatonic",
            "-23.5 dBFS RMS",
            "Warm airy Codex Sanctuary phase-locked to Menu (open chords, Guzheng, Kalimba, low Xiao)",
            synth_bgm_codex_sanctuary,
        ),
        BgmSpec(
            "BGM_GAME_FLOW",
            96.0,
            20.0,
            "D Major Pentatonic",
            "-17.5 dBFS RMS",
            "Stem A Core Gameplay Bed: wood bass, Mokugyo groove, Kalimba/Guzheng + -3.5dB SFX slot",
            synth_bgm_game_flow,
        ),
        BgmSpec(
            "BGM_STEM_CLIMAX",
            96.0,
            20.0,
            "D Major Add9",
            "-18.0 dBFS RMS",
            "Stem B Vertical Climax Layer (phase-locked 20.000s): Taiko, 16th shaker, soaring Dizi",
            synth_bgm_stem_climax,
        ),
        BgmSpec(
            "BGM_STEM_DANGER",
            96.0,
            20.0,
            "B Minor Pentatonic (synced)",
            "-18.5 dBFS RMS",
            "Stem C Vertical Danger Layer (phase-locked 20.000s): Lub-Dub heartbeat & nervous ticks",
            synth_bgm_stem_danger,
        ),
        BgmSpec(
            "BGM_RESULT_WIN_LOOP",
            96.0,
            10.0,
            "D Major",
            "-20.0 dBFS RMS",
            "Victory celebration pad & jade sparkles loop under VictoryPopup",
            synth_bgm_result_win_loop,
        ),
        BgmSpec(
            "BGM_RESULT_LOSE_AMBIENCE",
            0.0,
            12.0,
            "B Minor / Pond",
            "-22.5 dBFS RMS",
            "Calm midnight pond & distant chime inviting Revive / Play On",
            synth_bgm_result_lose_ambience,
        ),
    ]


def generate_all(output_dir: Path, selected_tracks: List[str] | None = None) -> Dict[str, object]:
    output_dir.mkdir(parents=True, exist_ok=True)
    registry = build_bgm_registry()
    filter_set = {t.upper() for t in selected_tracks} if selected_tracks else None

    rows: List[Dict[str, object]] = []
    for spec in registry:
        if filter_set and spec.track_id.upper() not in filter_set:
            continue

        pcm16 = spec.synth_fn()
        wav_path = output_dir / f"{spec.track_id}.wav"
        wavfile.write(str(wav_path), SAMPLE_RATE, pcm16)

        actual_sec = round(len(pcm16) / SAMPLE_RATE, 4)
        peak_dbfs = round(20.0 * math.log10(max(1e-6, float(np.max(np.abs(pcm16))) / 32767.0)), 2)
        rms_dbfs = round(20.0 * math.log10(max(1e-6, float(np.sqrt(np.mean((pcm16 / 32767.0) ** 2))))), 2)

        row = {
            "track_id": spec.track_id,
            "file": wav_path.name,
            "bpm": spec.bpm,
            "key": spec.key_signature,
            "sample_rate_hz": SAMPLE_RATE,
            "bit_depth": 16,
            "channels": 1,
            "num_samples": int(len(pcm16)),
            "duration_sec": actual_sec,
            "peak_dbfs": peak_dbfs,
            "rms_dbfs": rms_dbfs,
            "description": spec.description,
        }
        rows.append(row)
        print(
            f"[OK] {spec.track_id:<26} | {actual_sec:>7.3f}s ({len(pcm16):>7d} smp) "
            f"| Peak {peak_dbfs:>6.2f} dBFS | RMS {rms_dbfs:>6.2f} dBFS | {wav_path.name}"
        )

    manifest_doc = {
        "version": 1,
        "sample_rate_hz": SAMPLE_RATE,
        "bit_depth": 16,
        "channels": 1,
        "count": len(rows),
        "tracks": rows,
    }
    manifest_path = output_dir / "bgm_manifest.json"
    manifest_path.write_text(json.dumps(manifest_doc, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"\nSynthesized {len(rows)} BGM/Stem WAV files (44.1kHz / 16-bit PCM) -> {output_dir}")
    print(f"BGM Manifest exported -> {manifest_path}")
    return manifest_doc


def main() -> None:
    parser = argparse.ArgumentParser(description="Synthesize CarpFlow Adaptive Multi-Stem BGM suite.")
    default_out = Path(__file__).resolve().parent.parent / "Assets" / "CarpFlow" / "Audio" / "Synthesized"
    parser.add_argument("-o", "--output-dir", type=Path, default=default_out)
    parser.add_argument("-t", "--track", nargs="*", help="Optional track IDs to synthesize")
    args = parser.parse_args()
    generate_all(args.output_dir, args.track)


if __name__ == "__main__":
    main()
