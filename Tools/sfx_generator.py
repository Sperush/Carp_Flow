#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
CarpFlow — Procedural SFX Synthesizer (Core Gameplay & Combo Suite)
===================================================================
Role: Lead Sound Designer & Technical Haptics Engineer
Standard: 44,100 Hz | 16-bit Signed PCM (.wav) | Root Key: D Major Pentatonic (D - E - F# - A - B)

Synthesizes high-craft draft SFX for all [Core Gameplay / Combo] events in
`docs/AUDIO_HAPTIC_MANIFEST.md`, matching exact durations (ms), spectral slots,
ADSR envelopes, frequency sweeps, sub-bass layering, and harmonic chimes
time-aligned to the 10ms Haptic Amplitude/Sharpness envelopes.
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
PEAK_HEADROOM = 0.78  # -2.16 dBFS safety ceiling matching all sound packs for overlap headroom

# D Major Pentatonic Reference Frequencies (Hz)
NOTE_FREQ: Dict[str, float] = {
    "D2": 73.42,
    "A2": 110.00,
    "B2": 123.47,
    "D3": 146.83,
    "E3": 164.81,
    "F#3": 185.00,
    "G#3": 207.65,
    "A3": 220.00,
    "B3": 246.94,
    "D4": 293.66,
    "E4": 329.63,
    "F#4": 369.99,
    "G#4": 415.30,
    "A4": 440.00,
    "B4": 493.88,
    "D5": 587.33,
    "E5": 659.25,
    "F#5": 739.99,
    "G#5": 830.61,
    "A5": 880.00,
    "B5": 987.77,
    "D6": 1174.66,
    "E6": 1318.51,
    "F#6": 1479.98,
    "A6": 1760.00,
    "B6": 1975.53,
    "D7": 2349.32,
}

PENTATONIC_RATIOS: List[Tuple[str, float, str]] = [
    ("X1", 1.000, "D5"),
    ("X2", 1.122, "E5"),
    ("X3", 1.260, "F#5"),
    ("X4", 1.498, "A5"),
    ("X5", 1.682, "B5"),
    ("X6", 2.000, "D6"),
]


@dataclass(frozen=True)
class EventSpec:
    event_id: str
    category: str
    duration_ms: int
    freq_band: str
    haptic_sync_ms: str
    description: str
    synth_fn: Callable[[], np.ndarray]
    target_peak: float = PEAK_HEADROOM


# =============================================================================
# DSP BUILDING BLOCKS (ADSR, Sweeps, Sub-Bass, Modal Chimes, Filtering)
# =============================================================================

def time_axis(duration_ms: float, sr: int = SAMPLE_RATE) -> np.ndarray:
    """Create exact sample-accurate time vector for a given duration in ms."""
    num_samples = max(1, int(round(duration_ms * 0.001 * sr)))
    return np.arange(num_samples, dtype=np.float64) / sr


def adsr_envelope(
    num_samples: int,
    attack_ms: float,
    decay_ms: float,
    sustain_level: float,
    release_ms: float,
    curve: float = 1.8,
    sr: int = SAMPLE_RATE,
) -> np.ndarray:
    """
    Generate a smooth, click-free curved ADSR amplitude envelope.
    Matches exact millisecond phases for tight Haptic transient alignment.
    """
    n_att = max(1, int(round(attack_ms * 0.001 * sr)))
    n_dec = max(1, int(round(decay_ms * 0.001 * sr)))
    n_rel = max(1, int(round(release_ms * 0.001 * sr)))

    if n_att + n_dec + n_rel > num_samples:
        scale = num_samples / float(n_att + n_dec + n_rel)
        n_att = max(1, int(n_att * scale))
        n_dec = max(1, int(n_dec * scale))
        n_rel = max(1, num_samples - n_att - n_dec)

    n_sus = max(0, num_samples - (n_att + n_dec + n_rel))

    att = np.linspace(0.0, 1.0, n_att, endpoint=False) ** (1.0 / max(0.5, curve))
    dec = sustain_level + (1.0 - sustain_level) * (
        np.linspace(1.0, 0.0, n_dec, endpoint=False) ** curve
    )
    sus = np.full(n_sus, sustain_level, dtype=np.float64)
    rel = sustain_level * (np.linspace(1.0, 0.0, n_rel, endpoint=True) ** curve)

    env = np.concatenate([att, dec, sus, rel])
    if len(env) < num_samples:
        env = np.pad(env, (0, num_samples - len(env)))
    return env[:num_samples]


def percussive_envelope(
    t: np.ndarray,
    attack_ms: float = 2.0,
    decay_tau_ms: float = 65.0,
    hold_ms: float = 0.0,
) -> np.ndarray:
    """Fast transient attack with natural exponential resonator decay."""
    att_s = max(0.0004, attack_ms * 0.001)
    hold_s = max(0.0, hold_ms * 0.001)
    tau_s = max(0.003, decay_tau_ms * 0.001)

    env = np.zeros_like(t)
    att_mask = t < att_s
    hold_mask = (t >= att_s) & (t < att_s + hold_s)
    dec_mask = t >= (att_s + hold_s)

    env[att_mask] = np.sin(0.5 * np.pi * (t[att_mask] / att_s))
    env[hold_mask] = 1.0
    env[dec_mask] = np.exp(-(t[dec_mask] - att_s - hold_s) / tau_s)

    # Smooth 2ms cosine tail fade to guarantee zero DC/click at buffer end
    fade_samples = min(len(t) // 6, int(0.0025 * SAMPLE_RATE))
    if fade_samples > 1:
        env[-fade_samples:] *= np.linspace(1.0, 0.0, fade_samples)
    return env


def freq_sweep_osc(
    t: np.ndarray,
    f_start: float,
    f_end: float,
    mode: str = "exp",
    phase_offset: float = 0.0,
) -> np.ndarray:
    """
    Phase-continuous frequency sweep oscillator (exponential or linear).
    Integrates instantaneous frequency phi(t) = 2*pi * integral(f(t) dt).
    """
    duration = max(1e-6, t[-1] if len(t) > 1 else 1.0 / SAMPLE_RATE)
    if mode == "exp" and f_start > 0 and f_end > 0 and abs(f_end - f_start) > 1e-3:
        k = math.log(f_end / f_start) / duration
        phase = 2.0 * np.pi * f_start * (np.exp(k * t) - 1.0) / k
    else:
        k = (f_end - f_start) / duration
        phase = 2.0 * np.pi * (f_start * t + 0.5 * k * (t ** 2))
    return np.sin(phase + phase_offset)


def butter_filter(
    sig: np.ndarray,
    cutoff_hz: float | Tuple[float, float],
    btype: str = "low",
    order: int = 4,
    sr: int = SAMPLE_RATE,
) -> np.ndarray:
    """Zero-phase or causal Butterworth filter using second-order sections (SOS)."""
    nyq = 0.5 * sr
    if isinstance(cutoff_hz, tuple):
        low = max(20.0, min(cutoff_hz[0], nyq * 0.96)) / nyq
        high = max(low + 0.01, min(cutoff_hz[1], nyq * 0.98)) / nyq
        sos = signal.butter(order, [low, high], btype=btype, output="sos")
    else:
        norm_f = max(20.0, min(cutoff_hz, nyq * 0.97)) / nyq
        sos = signal.butter(order, norm_f, btype=btype, output="sos")
    return signal.sosfilt(sos, sig)


def pink_noise(num_samples: int, seed: int = 42) -> np.ndarray:
    """Generate 1/f pink noise via spectral shaping for organic water/air textures."""
    rng = np.random.default_rng(seed)
    white = rng.standard_normal(num_samples)
    fft = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(num_samples, d=1.0 / SAMPLE_RATE)
    scale = np.ones_like(freqs)
    nonzero = freqs > 0
    scale[nonzero] = 1.0 / np.sqrt(freqs[nonzero])
    pink = np.fft.irfft(fft * scale, n=num_samples)
    max_val = np.max(np.abs(pink))
    return pink / max_val if max_val > 1e-9 else pink


def sub_bass_layer(
    t: np.ndarray,
    root_freq: float = 146.83,
    punch_start_hz: float = 195.0,
    decay_ms: float = 85.0,
    drive: float = 1.35,
) -> np.ndarray:
    """
    Synthesize warm tactile sub-bass + upper-bass body (soft-saturated for mobile speakers).
    Aligns with the initial 0-30ms haptic transient impact.
    """
    sweep = freq_sweep_osc(t, punch_start_hz, root_freq, mode="exp")
    second_harm = 0.38 * freq_sweep_osc(t, punch_start_hz * 2.0, root_freq * 2.0, mode="exp")
    env = percussive_envelope(t, attack_ms=1.8, decay_tau_ms=decay_ms)
    raw = (sweep + second_harm) * env
    return np.tanh(raw * drive)


def guzheng_pluck(
    t: np.ndarray,
    freq: float,
    decay_ms: float = 190.0,
    brightness: float = 1.0,
) -> np.ndarray:
    """
    Modal + FM waveguide synthesis of an Eastern Guzheng (Đàn Tranh) pluck
    with fingernail transient attack and warm wood body resonance.
    """
    harmonics = [
        (1.0, 1.00, 1.00),
        (2.0, 0.62 * brightness, 0.72),
        (3.0, 0.38 * brightness, 0.55),
        (4.0, 0.22 * brightness, 0.42),
        (5.0, 0.14 * brightness, 0.30),
        (6.0, 0.08 * brightness, 0.22),
    ]
    out = np.zeros_like(t)
    # Subtle pitch bend on initial pluck tension (+18 cents settling in 22ms)
    bend_env = np.exp(-t / 0.018)
    for mult, amp, dec_scale in harmonics:
        f_inst = freq * mult * (1.0 + 0.0105 * bend_env)
        if np.mean(f_inst) >= SAMPLE_RATE * 0.46:
            continue
        phase = 2.0 * np.pi * np.cumsum(f_inst) / SAMPLE_RATE
        h_env = percussive_envelope(t, attack_ms=1.2, decay_tau_ms=decay_ms * dec_scale)
        out += amp * np.sin(phase) * h_env

    # Jade pick transient click (1.8 kHz - 4.8 kHz, 6ms)
    pick_env = percussive_envelope(t, attack_ms=0.5, decay_tau_ms=4.5)
    pick_noise = butter_filter(pink_noise(len(t), seed=int(freq)), (1600.0, 5200.0), btype="band")
    out += 0.24 * brightness * pick_noise * pick_env
    return out


def jade_chime_layer(
    t: np.ndarray,
    freq: float,
    decay_ms: float = 160.0,
    shimmer: float = 0.5,
) -> np.ndarray:
    """
    Crystalline Jade Chime (Khánh Ngọc Bích) with inharmonic bell partials
    (1 : 2.0 : 2.756 : 4.09) for air & sparkle without ear fatigue.
    """
    partials = [
        (1.000, 0.85, 1.00),
        (2.000, 0.45 * shimmer, 0.80),
        (2.756, 0.30 * shimmer, 0.60),
        (4.090, 0.18 * shimmer, 0.45),
    ]
    sig = np.zeros_like(t)
    for ratio, gain, tau_mult in partials:
        f_p = freq * ratio
        if f_p >= SAMPLE_RATE * 0.45:
            continue
        env = percussive_envelope(t, attack_ms=1.0, decay_tau_ms=decay_ms * tau_mult)
        # Subtle 6.5 Hz vibrato shimmer in the tail
        vib = 1.0 + 0.0018 * np.sin(2.0 * np.pi * 6.5 * t)
        sig += gain * np.sin(2.0 * np.pi * f_p * vib * t) * env
    return sig


def bamboo_clack(
    t: np.ndarray,
    pitch_hz: float = 520.0,
    decay_ms: float = 28.0,
) -> np.ndarray:
    """Hollow resonant bamboo tube strike (Mộc — Mokugyo / Bamboo Claves)."""
    modes = [(1.0, 1.0), (1.58, 0.52), (2.28, 0.28)]
    sig = np.zeros_like(t)
    for ratio, amp in modes:
        f_m = pitch_hz * ratio
        env = percussive_envelope(t, attack_ms=0.6, decay_tau_ms=decay_ms / ratio)
        sig += amp * freq_sweep_osc(t, f_m * 1.06, f_m, mode="exp") * env
    wood_click = butter_filter(pink_noise(len(t), seed=int(pitch_hz) + 7), (900.0, 3200.0), btype="band")
    sig += 0.35 * wood_click * percussive_envelope(t, attack_ms=0.4, decay_tau_ms=5.0)
    return sig


def water_droplet_bloop(
    t: np.ndarray,
    f_start: float = 380.0,
    f_end: float = 920.0,
    duration_ms: float = 65.0,
) -> np.ndarray:
    """Organic Minnaert-bubble water droplet upward frequency sweep."""
    n = min(len(t), max(1, int(duration_ms * 0.001 * SAMPLE_RATE)))
    sub_t = t[:n]
    sweep = freq_sweep_osc(sub_t, f_start, f_end, mode="exp")
    second = 0.22 * freq_sweep_osc(sub_t, f_start * 1.9, f_end * 1.9, mode="exp")
    env = adsr_envelope(n, attack_ms=2.5, decay_ms=duration_ms * 0.45, sustain_level=0.25, release_ms=duration_ms * 0.45)
    out = np.zeros_like(t)
    out[:n] = (sweep + second) * env
    return out


def mix_at(canvas: np.ndarray, clip: np.ndarray, offset_ms: float, gain: float = 1.0) -> None:
    """Mix `clip` into `canvas` at an exact millisecond offset."""
    start = max(0, int(round(offset_ms * 0.001 * SAMPLE_RATE)))
    if start >= len(canvas):
        return
    end = min(len(canvas), start + len(clip))
    canvas[start:end] += gain * clip[: end - start]


def peaking_eq(sig: np.ndarray, center_hz: float, q: float, gain_db: float) -> np.ndarray:
    """RBJ peaking EQ filter to sculpt clarity pockets in synthesized SFX."""
    if abs(gain_db) < 0.05:
        return sig
    w0 = 2.0 * math.pi * center_hz / SAMPLE_RATE
    alpha = math.sin(w0) / (2.0 * max(0.2, q))
    a_lin = 10.0 ** (gain_db / 40.0)
    cos_w0 = math.cos(w0)
    b0 = 1.0 + alpha * a_lin
    b1 = -2.0 * cos_w0
    b2 = 1.0 - alpha * a_lin
    a0 = 1.0 + alpha / a_lin
    a1 = -2.0 * cos_w0
    a2 = 1.0 - alpha / a_lin
    b = np.array([b0 / a0, b1 / a0, b2 / a0], dtype=np.float64)
    a = np.array([1.0, a1 / a0, a2 / a0], dtype=np.float64)
    return signal.lfilter(b, a, sig)


def finalize_wave(sig: np.ndarray, target_peak: float = PEAK_HEADROOM) -> np.ndarray:
    """DC-block, warmth-carve, soft-limit, normalize to target_peak, and quantize to int16."""
    # Remove any DC offset
    sig = sig - np.mean(sig)
    # High-pass at 60 Hz & smooth 2nd-order low-pass at 5.8 kHz for warm, fatigue-free mobile audio
    sig = butter_filter(sig, 60.0, btype="high", order=2)
    sig = butter_filter(sig, 5800.0, btype="low", order=2)
    # -2.8 dB @ 3.2 kHz dip tames harsh digital ringing when SFX overlap
    sig = peaking_eq(sig, 3200.0, 1.15, -2.8)
    peak = np.max(np.abs(sig))
    if peak > 1e-8:
        unit = sig / peak
        # Gentle soft-clipping knee in unit domain, then scale cleanly to target_peak
        sig = (np.tanh(unit * 1.04) / np.tanh(1.04)) * target_peak
    return np.clip(np.round(sig * 32767.0), -32768, 32767).astype(np.int16)


# =============================================================================
# 1. CORE LOOP SYNTHESIZERS (SFX_CORE_*)
# =============================================================================

def synth_core_level_start() -> np.ndarray:
    """
    SFX_CORE_LEVEL_START: 950 ms | 180 Hz - 6.5 kHz
    Stream opening whoosh + Guzheng 5-note D Major Pentatonic glissando (D4-E4-F#4-A4-D5)
    aligned with Haptic Stream Cascade pulses at 150ms, 260ms, 380ms.
    """
    t = time_axis(950)
    out = np.zeros_like(t)

    # Flowing water stream bed (180 Hz - 1.8 kHz) swelling across 150-380ms
    stream = butter_filter(pink_noise(len(t), seed=101), (200.0, 1850.0), btype="band")
    stream_env = adsr_envelope(len(t), attack_ms=140, decay_ms=320, sustain_level=0.30, release_ms=420)
    out += 0.36 * stream * stream_env

    # Warm sub-bass stream pulse at haptic checkpoints (150ms, 260ms, 380ms)
    for ms, f_root, amp in [(150, NOTE_FREQ["D3"], 0.35), (260, NOTE_FREQ["A3"], 0.42), (380, NOTE_FREQ["D4"], 0.50)]:
        t_sub = time_axis(160)
        mix_at(out, sub_bass_layer(t_sub, root_freq=f_root, punch_start_hz=f_root * 1.35, decay_ms=75), ms, amp)

    # Guzheng pentatonic cascade: D4 -> E4 -> F#4 -> A4 -> B4 -> D5
    notes = [
        (40, "D4", 0.55),
        (150, "E4", 0.65),
        (260, "F#4", 0.75),
        (380, "A4", 0.85),
        (485, "B4", 0.90),
        (580, "D5", 1.00),
    ]
    for offset_ms, note, gain in notes:
        t_note = time_axis(370)
        pluck = guzheng_pluck(t_note, NOTE_FREQ[note], decay_ms=210, brightness=1.05)
        chime = jade_chime_layer(t_note, NOTE_FREQ[note] * 2.0, decay_ms=170, shimmer=0.45)
        mix_at(out, pluck + 0.32 * chime, offset_ms, gain)

    return out


def synth_core_difficulty_alert() -> np.ndarray:
    """
    SFX_CORE_DIFFICULTY_ALERT: 850 ms | 90 Hz - 3.8 kHz
    War-Drum Double Taiko Impact (@ 0ms and @ 90ms) + low bronze gong B2 (123.47 Hz)
    + bamboo flute overtone sweep. Matches Haptic [0ms -> 90ms -> 140ms sustain].
    """
    t = time_axis(850)
    out = np.zeros_like(t)

    # First Taiko strike at T=0ms
    t_hit1 = time_axis(280)
    taiko1 = sub_bass_layer(t_hit1, root_freq=92.5, punch_start_hz=175.0, decay_ms=95, drive=1.6)
    skin1 = butter_filter(pink_noise(len(t_hit1), seed=202), (180.0, 1400.0), btype="band") * percussive_envelope(t_hit1, 1.0, 28.0)
    mix_at(out, taiko1 + 0.45 * skin1, 0, 0.85)

    # Second heavier Taiko strike at T=90ms (matching Haptic second accent @ 90ms)
    t_hit2 = time_axis(650)
    taiko2 = sub_bass_layer(t_hit2, root_freq=82.4, punch_start_hz=160.0, decay_ms=180, drive=1.8)
    skin2 = butter_filter(pink_noise(len(t_hit2), seed=203), (150.0, 1600.0), btype="band") * percussive_envelope(t_hit2, 1.2, 42.0)
    mix_at(out, taiko2 + 0.50 * skin2, 90, 1.00)

    # Bronze Gong resonance at B2 (123.47 Hz) + F#3 (185 Hz) fifth
    gong_env = adsr_envelope(len(t), attack_ms=15, decay_ms=320, sustain_level=0.38, release_ms=500)
    gong = (
        0.65 * np.sin(2.0 * np.pi * NOTE_FREQ["B2"] * t)
        + 0.40 * np.sin(2.0 * np.pi * NOTE_FREQ["F#3"] * t)
        + 0.25 * np.sin(2.0 * np.pi * (NOTE_FREQ["B2"] * 2.76) * t)
    ) * gong_env
    mix_at(out, gong, 90, 0.58)

    # Shakuhachi tense trill (D5 -> Eb5 micro-bend) from 120ms to 700ms
    t_flute = time_axis(620)
    vib = 1.0 + 0.012 * np.sin(2.0 * np.pi * 11.0 * t_flute)
    flute_tone = np.sin(2.0 * np.pi * NOTE_FREQ["D5"] * vib * t_flute) + 0.35 * np.sin(2.0 * np.pi * NOTE_FREQ["D6"] * vib * t_flute)
    flute_breath = butter_filter(pink_noise(len(t_flute), seed=204), (1200.0, 3600.0), btype="band")
    flute_env = adsr_envelope(len(t_flute), attack_ms=45, decay_ms=220, sustain_level=0.45, release_ms=340)
    mix_at(out, (0.55 * flute_tone + 0.25 * flute_breath) * flute_env, 110, 0.42)

    return out


def synth_core_fish_tap() -> np.ndarray:
    """
    SFX_CORE_FISH_TAP: 85 ms | 450 Hz - 3.4 kHz
    Crisp Bamboo-Water Pluck with clear 1.8 kHz transient and droplet tail.
    Matches 18ms Crisp Pluck Haptic transient (0.42 / 0.78).
    """
    t = time_axis(85)
    # Tactile bamboo body aligned to first 18ms haptic impulse
    bamboo = bamboo_clack(t, pitch_hz=NOTE_FREQ["D5"], decay_ms=22.0)
    # Crisp 1.8 kHz transient snap
    snap = np.sin(2.0 * np.pi * 1820.0 * t) * percussive_envelope(t, attack_ms=0.8, decay_tau_ms=9.5)
    # Upward hydro-droplet tail (520 Hz -> 1280 Hz)
    droplet = water_droplet_bloop(t, f_start=520.0, f_end=1280.0, duration_ms=72.0)
    # Subtle warm D4 body
    sub = sub_bass_layer(t, root_freq=NOTE_FREQ["D4"], punch_start_hz=420.0, decay_ms=20.0)
    return 0.65 * bamboo + 0.45 * snap + 0.58 * droplet + 0.30 * sub


def synth_core_preclaim_spark() -> np.ndarray:
    """
    SFX_CORE_PRECLAIM_SPARK: 120 ms | 650 Hz - 4.8 kHz
    Warm delicate spirit glint (D5 -> A5 jade harmonic shimmer).
    Silent haptic so FISH_TAP remains crisp.
    """
    t = time_axis(120)
    glint1 = jade_chime_layer(t, NOTE_FREQ["D5"], decay_ms=52.0, shimmer=0.55)
    t2 = time_axis(80)
    glint2 = jade_chime_layer(t2, NOTE_FREQ["A5"], decay_ms=48.0, shimmer=0.55)
    out = 0.65 * glint1
    mix_at(out, glint2, 32, 0.75)
    return butter_filter(out, (650.0, 4800.0), btype="band")


def _synth_pond_splash_variant(seed_offset: int, f_base: float) -> np.ndarray:
    """
    SFX_CORE_POND_SPLASH: 140 ms | 280 Hz - 2.3 kHz
    Crisp pure unpitched organic water droplet/splash (no melodic notes to collide with combo ladders)
    aligned with 22ms soft Water Cushion haptic (0.22 / 0.20).
    """
    t = time_axis(140)
    # Soft water entry thump (0 - 22ms) matching 22ms Haptic cushion
    cushion = freq_sweep_osc(t, f_base * 1.40, f_base * 0.78, mode="exp") * percussive_envelope(t, attack_ms=2.0, decay_tau_ms=22.0)
    # Bubble bloop & soft secondary droplet
    bloop1 = water_droplet_bloop(t, f_start=f_base, f_end=f_base * 2.25, duration_ms=85.0)
    t_b2 = time_axis(80)
    bloop2 = water_droplet_bloop(t_b2, f_start=f_base * 1.25, f_end=f_base * 2.75, duration_ms=65.0)

    # Filtered pink-noise splash spray (320 Hz - 2300 Hz)
    splash_noise = butter_filter(pink_noise(len(t), seed=300 + seed_offset), (320.0, 2300.0), btype="band")
    splash_env = adsr_envelope(len(t), attack_ms=5.0, decay_ms=48.0, sustain_level=0.18, release_ms=80.0)

    out = 0.45 * cushion + 0.52 * bloop1 + 0.45 * splash_noise * splash_env
    mix_at(out, bloop2, 30, 0.38)
    return butter_filter(out, (280.0, 2350.0), btype="band")


def synth_core_pond_splash() -> np.ndarray:
    return _synth_pond_splash_variant(0, 340.0)


def synth_core_pond_splash_1() -> np.ndarray:
    return _synth_pond_splash_variant(1, 320.0)


def synth_core_pond_splash_2() -> np.ndarray:
    return _synth_pond_splash_variant(2, 365.0)


def synth_core_pond_splash_3() -> np.ndarray:
    return _synth_pond_splash_variant(3, 410.0)


def synth_core_pond_swipe_tick() -> np.ndarray:
    """
    SFX_CORE_POND_SWIPE_TICK: 95 ms | 400 Hz - 2.0 kHz
    Silky water swirl micro-tick aligned with 10ms Velvet Ripple Tick haptic.
    """
    t = time_axis(95)
    swirl_noise = butter_filter(pink_noise(len(t), seed=401), (420.0, 1950.0), btype="band")
    env = adsr_envelope(len(t), attack_ms=4.0, decay_ms=35.0, sustain_level=0.25, release_ms=52.0)
    ripple = freq_sweep_osc(t, 480.0, 880.0, mode="exp") * percussive_envelope(t, attack_ms=2.0, decay_tau_ms=28.0)
    return 0.55 * swirl_noise * env + 0.50 * ripple


def synth_core_pond_reverse() -> np.ndarray:
    """
    SFX_CORE_POND_REVERSE: 240 ms | 200 Hz - 2.8 kHz
    Tidal water whoosh-swirl + synchronized koi tail flutter.
    Matches 70ms Continuous Tidal Turn haptic swell (0.35 -> 0.65) + 70ms release snap.
    """
    t = time_axis(240)
    # Bidirectional frequency sweep (down then up around 70ms pivot)
    n_pivot = int(0.070 * SAMPLE_RATE)
    t1, t2 = t[:n_pivot], t[n_pivot:] - t[n_pivot]
    sweep = np.concatenate([
        freq_sweep_osc(t1, 460.0, 220.0, mode="exp"),
        freq_sweep_osc(t2, 220.0, 740.0, mode="exp"),
    ])
    swell_env = adsr_envelope(len(t), attack_ms=65.0, decay_ms=60.0, sustain_level=0.45, release_ms=110.0)
    water = butter_filter(pink_noise(len(t), seed=405), (210.0, 2650.0), btype="band") * swell_env

    # Tail snap accent right at 70ms haptic peak
    t_snap = time_axis(90)
    snap = water_droplet_bloop(t_snap, f_start=380.0, f_end=1120.0, duration_ms=80.0)
    out = 0.55 * sweep * swell_env + 0.60 * water
    mix_at(out, snap, 65, 0.65)
    return out


def synth_core_fish_to_gate() -> np.ndarray:
    """
    SFX_CORE_FISH_TO_GATE: 260 ms | 580 Hz - 6.8 kHz
    Tuned exactly to Root D5 (587.33 Hz): Guzheng pluck + Jade Chime + warm sub-octave
    so PentatonicPitches multiplication produces exact D5-E5-F#5-A5-B5-D6 notes.
    Matches 16ms Gate Arrival Tap haptic.
    """
    t = time_axis(260)
    root = NOTE_FREQ["D5"]  # 587.33 Hz
    pluck = guzheng_pluck(t, root, decay_ms=155.0, brightness=1.0)
    jade = jade_chime_layer(t, root * 2.0, decay_ms=135.0, shimmer=0.65)
    warm_body = np.sin(2.0 * np.pi * NOTE_FREQ["D4"] * t) * percussive_envelope(t, attack_ms=1.5, decay_tau_ms=45.0)
    return butter_filter(0.72 * pluck + 0.42 * jade + 0.28 * warm_body, (520.0, 6800.0), btype="band")


def synth_core_dragon_ascend() -> np.ndarray:
    """
    SFX_CORE_DRAGON_ASCEND: 340 ms | 140 Hz - 9.0 kHz
    Sleek, cohesive D Major Pentatonic shimmer bloom (D5 -> A5 -> D6 at 0, 55, 115 ms)
    plus brief silk whoosh and 110ms D3 sub pulse, leaving headroom for combos & Task Complete.
    """
    t = time_axis(340)
    # 1. Crisp 110ms D3 sub-bass lift (tight so it never muddies follow-up cues)
    t_sub = time_axis(160)
    sub = sub_bass_layer(t_sub, root_freq=NOTE_FREQ["D3"], punch_start_hz=200.0, decay_ms=110.0, drive=1.2)

    # 2. Brief airy silk whoosh (bandpass pink noise blooming cleanly across 0-240ms)
    noise = pink_noise(len(t), seed=501)
    whoosh_low = butter_filter(noise, (400.0, 2200.0), btype="band") * adsr_envelope(len(t), 20, 90, 0.25, 150)
    whoosh_high = butter_filter(noise, (2200.0, 8200.0), btype="band") * adsr_envelope(len(t), 45, 110, 0.30, 140)

    out = 0.30 * (whoosh_low + 0.8 * whoosh_high)
    mix_at(out, sub, 0, 0.42)

    # 3. Sleek D5 -> A5 -> D6 pentatonic shimmer bloom
    for ms, note, gain in [(0, "D5", 0.58), (55, "A5", 0.66), (115, "D6", 0.80)]:
        t_c = time_axis(220)
        mix_at(out, jade_chime_layer(t_c, NOTE_FREQ[note], decay_ms=135.0, shimmer=0.80), ms, gain)

    return out


def synth_core_task_complete() -> np.ndarray:
    """
    SFX_CORE_TASK_COMPLETE: 520 ms | 350 Hz - 8.0 kHz
    D Major triad arpeggio (D5 - F#5 - A5) on Guzheng + Jade Chime, with primary rhythmic
    accents at 0ms and 60ms matching the Satisfying Seal double-pulse Haptic!
    """
    t = time_axis(520)
    out = np.zeros_like(t)

    # Haptic Pulse 1 @ 0ms: D5 + warm D4 root seal
    t_p1 = time_axis(480)
    seal1 = (
        guzheng_pluck(t_p1, NOTE_FREQ["D5"], decay_ms=220.0, brightness=1.05)
        + 0.45 * sub_bass_layer(t_p1, root_freq=NOTE_FREQ["D4"], punch_start_hz=390.0, decay_ms=55.0)
    )
    mix_at(out, seal1, 0, 0.78)

    # Grace passing note @ 30ms: F#5
    t_p2 = time_axis(450)
    mix_at(out, guzheng_pluck(t_p2, NOTE_FREQ["F#5"], decay_ms=210.0, brightness=1.1), 30, 0.72)

    # Haptic Pulse 2 (Hero Seal) @ 60ms: A5 + D6 Jade Chime chord bloom
    t_p3 = time_axis(460)
    seal2 = (
        guzheng_pluck(t_p3, NOTE_FREQ["A5"], decay_ms=260.0, brightness=1.2)
        + 0.65 * jade_chime_layer(t_p3, NOTE_FREQ["D6"], decay_ms=240.0, shimmer=0.90)
        + 0.40 * jade_chime_layer(t_p3, NOTE_FREQ["F#6"], decay_ms=200.0, shimmer=0.75)
        + 0.45 * sub_bass_layer(t_p3, root_freq=NOTE_FREQ["A3"], punch_start_hz=340.0, decay_ms=70.0)
    )
    mix_at(out, seal2, 60, 0.95)

    return butter_filter(out, (340.0, 8000.0), btype="band")


def synth_core_hint_nudge() -> np.ndarray:
    """
    SFX_CORE_HINT_NUDGE: 140 ms | 900 Hz - 3.2 kHz
    Tiny dewdrop falling on a lotus leaf (A5 -> E6 gentle bell droplet). Silent haptic.
    """
    t = time_axis(140)
    drop = water_droplet_bloop(t, f_start=920.0, f_end=1760.0, duration_ms=95.0)
    chime = jade_chime_layer(t, NOTE_FREQ["A5"], decay_ms=75.0, shimmer=0.4)
    return butter_filter(0.60 * drop + 0.40 * chime, (900.0, 3200.0), btype="band")


# =============================================================================
# 2. CORE MECHANICS & BOOSTERS SYNTHESIZERS (SFX_MECH_* & SFX_BOOST_*)
# =============================================================================

def synth_mech_lane_locked() -> np.ndarray:
    """
    SFX_MECH_LANE_LOCKED: 150 ms | 160 Hz - 1.1 kHz
    Hollow bamboo clack double-stop (D4 -> G#3 tritone mechanical block) at 0ms and 50ms.
    Matches Rigid Double-Stop Haptic [0ms -> 50ms, total 75ms].
    """
    t = time_axis(150)
    out = np.zeros_like(t)
    t_hit = time_axis(95)
    hit1 = bamboo_clack(t_hit, pitch_hz=NOTE_FREQ["D4"], decay_ms=26.0) + 0.45 * sub_bass_layer(t_hit, 165.0, 260.0, 24.0)
    hit2 = bamboo_clack(t_hit, pitch_hz=NOTE_FREQ["G#3"], decay_ms=30.0) + 0.45 * sub_bass_layer(t_hit, 145.0, 220.0, 28.0)
    mix_at(out, hit1, 0, 0.95)
    mix_at(out, hit2, 50, 0.80)
    return butter_filter(out, (160.0, 1150.0), btype="band")


def synth_mech_bamboo_unlock() -> np.ndarray:
    """
    SFX_MECH_BAMBOO_UNLOCK: 380 ms | 320 Hz - 5.2 kHz
    Taut rope snap at 0ms + hollow bamboo tube bouncing upward (A4 -> D5 -> F#5).
    Matches Snap & Release Haptic (0ms transient + 90ms continuous release).
    """
    t = time_axis(380)
    out = np.zeros_like(t)

    # Taut rope snap @ 0ms
    t_snap = time_axis(70)
    rope = butter_filter(pink_noise(len(t_snap), seed=601), (800.0, 4800.0), btype="band") * percussive_envelope(t_snap, 0.5, 11.0)
    mix_at(out, rope, 0, 0.80)

    # Ascending hollow bamboo bounce (A4 @ 0ms -> D5 @ 45ms -> F#5 @ 95ms)
    for ms, note, gain in [(0, "A4", 0.85), (45, "D5", 0.90), (95, "F#5", 1.00)]:
        t_b = time_axis(260)
        tube = bamboo_clack(t_b, pitch_hz=NOTE_FREQ[note], decay_ms=55.0)
        chime = jade_chime_layer(t_b, NOTE_FREQ[note] * 2.0, decay_ms=140.0, shimmer=0.55)
        mix_at(out, tube + 0.38 * chime, ms, gain)

    return butter_filter(out, (320.0, 5200.0), btype="band")


def synth_mech_cloud_reveal() -> np.ndarray:
    """
    SFX_MECH_CLOUD_REVEAL: 210 ms | 500 Hz - 6.0 kHz
    Soft airy cloud puff + delicate wind-chime reveal. Matches 18ms Airy Puff haptic.
    """
    t = time_axis(210)
    puff = butter_filter(pink_noise(len(t), seed=602), (520.0, 4200.0), btype="band")
    puff_env = adsr_envelope(len(t), attack_ms=12.0, decay_ms=75.0, sustain_level=0.20, release_ms=115.0)
    chime = jade_chime_layer(t, NOTE_FREQ["E5"], decay_ms=115.0, shimmer=0.70)
    chime2 = jade_chime_layer(t, NOTE_FREQ["B5"], decay_ms=95.0, shimmer=0.65)
    return 0.50 * puff * puff_env + 0.45 * chime + 0.35 * chime2


def synth_mech_cave_emit() -> np.ndarray:
    """
    SFX_MECH_CAVE_EMIT: 170 ms | 190 Hz - 1.6 kHz
    Sub-aquatic cavern bubble thump with short dark reverb tail. Matches 25ms Deep Bubble Thump.
    """
    t = time_axis(170)
    sub_thump = sub_bass_layer(t, root_freq=195.0, punch_start_hz=310.0, decay_ms=42.0)
    cavern_bloop = water_droplet_bloop(t, f_start=240.0, f_end=680.0, duration_ms=110.0)
    # Short cavern reflection at 38ms
    t_echo = time_axis(110)
    echo = water_droplet_bloop(t_echo, f_start=280.0, f_end=590.0, duration_ms=85.0)
    out = 0.62 * sub_thump + 0.65 * cavern_bloop
    mix_at(out, echo, 38, 0.35)
    return butter_filter(out, (190.0, 1600.0), btype="band")


def synth_mech_cave_close() -> np.ndarray:
    """
    SFX_MECH_CAVE_CLOSE: 260 ms | 150 Hz - 2.2 kHz
    Submerged river-stone settle + warm marimba confirmation note (D4 -> A3). Matches 35ms Stone Settle.
    """
    t = time_axis(260)
    stone = sub_bass_layer(t, root_freq=155.0, punch_start_hz=260.0, decay_ms=65.0, drive=1.5)
    marimba1 = bamboo_clack(t, pitch_hz=NOTE_FREQ["D4"], decay_ms=65.0)
    t2 = time_axis(180)
    marimba2 = bamboo_clack(t2, pitch_hz=NOTE_FREQ["A4"], decay_ms=85.0)
    out = 0.65 * stone + 0.55 * marimba1
    mix_at(out, marimba2, 42, 0.50)
    return butter_filter(out, (150.0, 2200.0), btype="band")


def synth_mech_school_chain() -> np.ndarray:
    """
    SFX_MECH_SCHOOL_CHAIN: 95 ms | 550 Hz - 4.5 kHz
    Streamlined magnetic fish launch anchored to D5 (with A5 shimmer) so runtime PentatonicCombo
    steps cleanly across D5 - E5 - F#5 - A5 - B5 - D6.
    """
    t = time_axis(95)
    pluck = guzheng_pluck(t, NOTE_FREQ["D5"], decay_ms=56.0, brightness=1.10)
    swish = freq_sweep_osc(t, 560.0, 2100.0, mode="exp") * percussive_envelope(t, attack_ms=1.2, decay_tau_ms=26.0)
    chime = jade_chime_layer(t, NOTE_FREQ["A5"], decay_ms=52.0, shimmer=0.75)
    return butter_filter(0.70 * pluck + 0.35 * swish + 0.35 * chime, (520.0, 4500.0), btype="band")


def synth_mech_jade_sluice() -> np.ndarray:
    """
    SFX_MECH_JADE_SLUICE: 140 ms | 650 Hz - 4.2 kHz
    Jade stone gate sliding and latching into groove (D5 -> A5). Matches 20ms Jade Latch haptic.
    """
    t = time_axis(140)
    slide = butter_filter(pink_noise(len(t), seed=607), (700.0, 3200.0), btype="band") * adsr_envelope(len(t), 5, 35, 0.3, 85)
    latch1 = jade_chime_layer(t, NOTE_FREQ["D5"], decay_ms=55.0, shimmer=0.65)
    t2 = time_axis(105)
    latch2 = jade_chime_layer(t2, NOTE_FREQ["A5"], decay_ms=65.0, shimmer=0.75) + 0.4 * bamboo_clack(t2, NOTE_FREQ["A5"], 22.0)
    out = 0.40 * slide + 0.60 * latch1
    mix_at(out, latch2, 22, 0.85)
    return butter_filter(out, (650.0, 4200.0), btype="band")


def synth_mech_bubble_pop() -> np.ndarray:
    """
    SFX_MECH_BUBBLE_POP: 150 ms | 380 Hz - 4.6 kHz
    Warm glass-water bubble pop + soft jade harmonic ring. Matches 16ms Crisp Pop haptic.
    """
    t = time_axis(150)
    pop_sweep = freq_sweep_osc(t, 460.0, 1580.0, mode="exp") * percussive_envelope(t, attack_ms=0.8, decay_tau_ms=14.0)
    chime = jade_chime_layer(t, NOTE_FREQ["F#5"], decay_ms=85.0, shimmer=0.55)
    droplet = water_droplet_bloop(t, f_start=520.0, f_end=1280.0, duration_ms=55.0)
    return butter_filter(0.70 * pop_sweep + 0.50 * chime + 0.48 * droplet, (380.0, 4600.0), btype="band")


def synth_mech_color_fusion() -> np.ndarray:
    """
    SFX_MECH_COLOR_FUSION: 310 ms | 450 Hz - 7.2 kHz
    Two intertwining flute/jade tones spiraling into a radiant D5 + A5 fifth chord at 65ms.
    Matches Harmonic Merge haptic (0ms tap -> 65ms continuous convergence).
    """
    t = time_axis(310)
    # Two tones spiraling toward D5 (587.33 Hz) and A5 (880 Hz) over the first 65ms
    spiral1 = freq_sweep_osc(t, NOTE_FREQ["B4"], NOTE_FREQ["D5"], mode="exp")
    spiral2 = freq_sweep_osc(t, NOTE_FREQ["F#5"], NOTE_FREQ["A5"], mode="exp")
    spiral_env = adsr_envelope(len(t), attack_ms=15.0, decay_ms=90.0, sustain_level=0.40, release_ms=195.0)
    out = 0.48 * (spiral1 + spiral2) * spiral_env

    # Harmonic fusion burst at T=65ms (matching peak of 65ms continuous haptic)
    t_burst = time_axis(245)
    chord = (
        guzheng_pluck(t_burst, NOTE_FREQ["D5"], decay_ms=165.0, brightness=1.15)
        + 0.85 * jade_chime_layer(t_burst, NOTE_FREQ["A5"], decay_ms=175.0, shimmer=0.90)
        + 0.55 * jade_chime_layer(t_burst, NOTE_FREQ["D6"], decay_ms=150.0, shimmer=0.85)
    )
    mix_at(out, chord, 65, 0.90)
    return butter_filter(out, (450.0, 7200.0), btype="band")


def synth_boost_target_start() -> np.ndarray:
    """
    SFX_BOOST_TARGET_START: 280 ms | 300 Hz - 6.0 kHz
    Spirit aura gather swell + awaiting jade bell chime. Matches 35ms Focus Charge haptic.
    """
    t = time_axis(280)
    aura = freq_sweep_osc(t, 310.0, NOTE_FREQ["A4"], mode="exp") * adsr_envelope(len(t), 25, 80, 0.45, 165)
    bell = jade_chime_layer(t, NOTE_FREQ["A5"], decay_ms=185.0, shimmer=0.80)
    sub = sub_bass_layer(t, root_freq=NOTE_FREQ["D4"], punch_start_hz=360.0, decay_ms=35.0)
    return butter_filter(0.48 * aura + 0.65 * bell + 0.40 * sub, (300.0, 6000.0), btype="band")


def synth_boost_dragon_storm() -> np.ndarray:
    """
    SFX_BOOST_DRAGON_STORM: 920 ms | 80 Hz - 10 kHz
    Mighty hydro-tempest sub impact (@ 0ms) + 280ms swirling vortex + celestial dragon flute roar.
    Matches Tempest Roar haptic ([0.95/0.80 @ 0ms] -> 280ms continuous swirl).
    """
    t = time_axis(920)
    # 1. Massive 80 Hz sub-bass impact @ 0ms
    sub_hit = sub_bass_layer(t, root_freq=82.4, punch_start_hz=190.0, decay_ms=260.0, drive=1.75)

    # 2. Swirling storm wind (modulated bandpass noise across 0-920ms, peaking in first 280ms)
    noise = pink_noise(len(t), seed=701)
    storm_low = butter_filter(noise, (140.0, 1200.0), btype="band")
    storm_high = butter_filter(noise, (1200.0, 7800.0), btype="band")
    lfo = 0.65 + 0.35 * np.sin(2.0 * np.pi * 5.5 * t)
    storm_env = adsr_envelope(len(t), attack_ms=18.0, decay_ms=270.0, sustain_level=0.52, release_ms=610.0)

    # 3. Celestial Dragon roar + Dizi flute harmonic call (D4 -> A4 -> D5 -> F#5 -> A5)
    roar = (
        freq_sweep_osc(t, NOTE_FREQ["D3"], NOTE_FREQ["D4"], mode="exp")
        + 0.7 * freq_sweep_osc(t, NOTE_FREQ["A3"], NOTE_FREQ["A4"], mode="exp")
        + 0.5 * freq_sweep_osc(t, NOTE_FREQ["D5"], NOTE_FREQ["A5"], mode="exp")
    ) * storm_env

    out = 0.65 * sub_hit + 0.48 * (storm_low + 0.7 * storm_high) * lfo * storm_env + 0.45 * np.tanh(roar * 1.4)

    # Sparkling dragon scale chimes in the upper air (8 - 10 kHz shimmer)
    for ms, note in [(60, "D5"), (140, "A5"), (220, "D6"), (320, "F#6"), (440, "A6")]:
        t_c = time_axis(420)
        mix_at(out, jade_chime_layer(t_c, NOTE_FREQ[note], decay_ms=220.0, shimmer=1.0), ms, 0.38)

    return out


def synth_boost_rainbow_bless() -> np.ndarray:
    """
    SFX_BOOST_RAINBOW_BLESS: 580 ms | 320 Hz - 5.2 kHz
    Warm prismatic Guzheng & Harp glissando (D4-E4-F#4-A4-B4-D5-F#5) with primary shimmer accents
    locked to Haptic Shimmer Cascade at 0ms, 55ms, and 115ms!
    """
    t = time_axis(580)
    out = np.zeros_like(t)
    cascade = [
        (0, "D4", 0.75),     # Haptic pulse 1 @ 0ms
        (28, "E4", 0.70),
        (55, "F#4", 0.85),   # Haptic pulse 2 @ 55ms
        (85, "A4", 0.80),
        (115, "B4", 0.95),   # Haptic pulse 3 @ 115ms
        (150, "D5", 1.00),
        (195, "F#5", 0.85),
    ]
    for ms, note, gain in cascade:
        t_n = time_axis(580 - ms)
        pluck = guzheng_pluck(t_n, NOTE_FREQ[note], decay_ms=210.0, brightness=1.05)
        chime = jade_chime_layer(t_n, NOTE_FREQ[note], decay_ms=190.0, shimmer=0.65)
        mix_at(out, 0.65 * pluck + 0.50 * chime, ms, gain)

    return butter_filter(out, (320.0, 5200.0), btype="band")


def synth_boost_vortex_swirl() -> np.ndarray:
    """
    SFX_BOOST_VORTEX_SWIRL: 680 ms | 130 Hz - 7.5 kHz
    360-degree hydro-vortex swirl (0 - 450ms, matching 320ms sinusoidal Whirlpool Spin haptic)
    followed by bright wind-chime alignment at 450ms.
    """
    t = time_axis(680)
    out = np.zeros_like(t)

    # Sinusoidal vortex modulation peaking around 160ms within the 320ms haptic window
    vortex_env = adsr_envelope(len(t), attack_ms=140.0, decay_ms=200.0, sustain_level=0.35, release_ms=330.0)
    swirl_mod = 0.55 + 0.45 * np.sin(2.0 * np.pi * 3.125 * t)  # 1 full cycle in 320ms

    sub_vortex = freq_sweep_osc(t, 135.0, 293.66, mode="exp") * vortex_env * swirl_mod
    water_body = butter_filter(pink_noise(len(t), seed=709), (180.0, 3400.0), btype="band") * vortex_env * swirl_mod
    out += 0.62 * sub_vortex + 0.58 * water_body

    # Bright wind-chime resolution at 430ms when fish snap into sorted formation
    for ms, note, gain in [(420, "D5", 0.65), (455, "A5", 0.78), (490, "D6", 0.90)]:
        t_c = time_axis(680 - ms)
        mix_at(out, jade_chime_layer(t_c, NOTE_FREQ[note], decay_ms=140.0, shimmer=0.90), ms, gain)

    return out


# =============================================================================
# 3. COMBO, STREAK & FEVER OVERDRIVE SYNTHESIZERS (SFX_COMBO_*)
# =============================================================================

def synth_combo_ascend_tier(tier: int) -> np.ndarray:
    """
    SFX_COMBO_ASCEND_CHAIN (Tier 1 -> 6): 260 ms | 580 Hz - 8.5 kHz
    Locked to D Major Pentatonic scale (D5 -> E5 -> F#5 -> A5 -> B5 -> D6).
    Progressively layers tighter transient attack, warm sub-bass punch, and
    harmonic jade/silver chimes synchronized with the 10ms Haptic progression:
      - Tier 1 (D5, 1.000x): Crisp single transient (15-20ms haptic)
      - Tier 2 (E5, 1.122x): Snappier attack + octave harmonic (20-30ms haptic)
      - Tier 3 (F#5, 1.260x): Added fifth harmonic + sub-warmth (30-40ms haptic)
      - Tier 4 (A5, 1.498x): Micro-double-pulse @ 0ms & 30ms + radiant chime (50ms haptic)
      - Tier 5 (B5, 1.682x): Crisp Double-Tap @ 0ms & 40ms + sub-bass + upper chime (70ms haptic)
      - Tier 6+ (D6, 2.000x): Climax Double-Tap @ 0ms & 40ms + silver harmonic bell cluster (80ms haptic)
    """
    t = time_axis(260)
    _, ratio, note_name = PENTATONIC_RATIOS[min(max(tier, 1), 6) - 1]
    freq = NOTE_FREQ["D5"] * ratio

    # Progressive brightness and tighter attack as combo climbs
    brightness = 0.95 + 0.08 * tier
    decay_ms = 145.0 + 8.0 * tier

    # Primary Guzheng + Jade Chime at T=0ms
    out = 0.70 * guzheng_pluck(t, freq, decay_ms=decay_ms, brightness=brightness)
    out += (0.34 + 0.05 * tier) * jade_chime_layer(t, freq, decay_ms=decay_ms * 0.85, shimmer=0.45 + 0.06 * tier)

    # Sub-bass tactile body scaled carefully to avoid hand numbness while giving punch
    sub_gain = 0.22 + 0.05 * tier
    out += sub_gain * sub_bass_layer(t, root_freq=freq * 0.5, punch_start_hz=freq * 0.75, decay_ms=22.0 + 3.0 * tier)

    # Tier 4: Subtle pre-climax resonance pulse at T=30ms (matching 30ms Haptic secondary crest)
    if tier == 4:
        t_accent = time_axis(230)
        accent = jade_chime_layer(t_accent, freq * 1.5, decay_ms=130.0, shimmer=0.60)
        mix_at(out, accent, 30, 0.42)

    # Tier 5 & Tier 6+: Distinct Double-Tap Accent at T=40ms (matching Haptic Double-Tap peak @ 40-45ms!)
    if tier >= 5:
        t_tap2 = time_axis(220)
        tap2_freq = freq * (1.25 if tier == 5 else 1.5)  # Major 3rd / Perfect 5th harmonic bloom
        tap2 = (
            0.65 * guzheng_pluck(t_tap2, freq, decay_ms=150.0, brightness=1.05)
            + 0.65 * jade_chime_layer(t_tap2, tap2_freq, decay_ms=160.0, shimmer=0.65)
            + 0.40 * sub_bass_layer(t_tap2, root_freq=freq * 0.5, punch_start_hz=freq * 0.85, decay_ms=24.0)
        )
        mix_at(out, tap2, 40, 0.74 if tier == 5 else 0.86)

    # Tier 6+: Warm silver bell shimmer accent
    if tier >= 6:
        t_silver = time_axis(190)
        silver = jade_chime_layer(t_silver, NOTE_FREQ["D6"], decay_ms=140.0, shimmer=0.65)
        mix_at(out, silver, 65, 0.28)

    return butter_filter(out, (380.0, 5400.0), btype="band")


def synth_combo_pearl_charge() -> np.ndarray:
    """
    SFX_COMBO_PEARL_CHARGE: 140 ms | 600 Hz - 4.8 kHz
    Warm crystalline Dragon Pearl harmonic overtone charge (D5 -> A5 shimmer).
    """
    t = time_axis(140)
    sweep = freq_sweep_osc(t, 760.0, 1560.0, mode="exp") * adsr_envelope(len(t), 8, 45, 0.40, 82)
    chime1 = jade_chime_layer(t, NOTE_FREQ["D5"], decay_ms=95.0, shimmer=0.55)
    chime2 = jade_chime_layer(t, NOTE_FREQ["A5"], decay_ms=80.0, shimmer=0.55)
    return butter_filter(0.45 * sweep + 0.55 * chime1 + 0.45 * chime2, (600.0, 4800.0), btype="band")


def synth_combo_fever_ignite() -> np.ndarray:
    """
    SFX_COMBO_FEVER_IGNITE: 880 ms | 75 Hz - 4.8 kHz
    Dragon Pearl Overdrive ignition!
    - T=0ms: Warm deep Taiko sub-impact (75 Hz) + initial gong strike (matches Haptic 0.85/0.90 @ 0ms)
    - T=55ms: Secondary golden gong + Guzheng chord burst in D Major Add9 (D-F#-A-E)
              (matches Haptic secondary accent 0.60/0.70 @ 55ms + 220ms continuous aura)
    """
    t = time_axis(880)
    out = np.zeros_like(t)

    # 1. T=0ms Primary Dragon Pearl Awakening Impact (75 Hz sub-bass + bronze gong)
    t_hit1 = time_axis(500)
    sub1 = sub_bass_layer(t_hit1, root_freq=76.0, punch_start_hz=185.0, decay_ms=170.0, drive=1.55)
    gong1 = jade_chime_layer(t_hit1, NOTE_FREQ["D4"], decay_ms=320.0, shimmer=0.65)
    mix_at(out, 0.85 * sub1 + 0.55 * gong1, 0, 0.90)

    # 2. T=55ms Secondary Golden Burst + D Major Add9 Radiant Chord (D4 - F#4 - A4 - E5 - D5)
    t_hit2 = time_axis(825)
    sub2 = sub_bass_layer(t_hit2, root_freq=NOTE_FREQ["D3"], punch_start_hz=260.0, decay_ms=220.0, drive=1.35)
    mix_at(out, sub2, 55, 0.72)

    chord_notes = [
        (55, "D4", 0.85),
        (70, "F#4", 0.80),
        (88, "A4", 0.85),
        (108, "E5", 0.88),  # Lydian / Add9 celestial color
        (130, "D5", 0.96),
    ]
    for ms, note, gain in chord_notes:
        t_n = time_axis(880 - ms)
        layer = (
            0.65 * guzheng_pluck(t_n, NOTE_FREQ[note], decay_ms=360.0, brightness=1.08)
            + 0.60 * jade_chime_layer(t_n, NOTE_FREQ[note], decay_ms=340.0, shimmer=0.65)
        )
        mix_at(out, layer, ms, gain)

    # 3. 220ms Velvety Golden Aura Shimmer (55ms -> 275ms+)
    aura_noise = butter_filter(pink_noise(len(t), seed=808), (900.0, 4800.0), btype="band")
    aura_env = adsr_envelope(len(t), attack_ms=55.0, decay_ms=220.0, sustain_level=0.32, release_ms=580.0)
    out += 0.24 * aura_noise * aura_env

    return out


def synth_combo_fever_end() -> np.ndarray:
    """
    SFX_COMBO_FEVER_END: 350 ms | 300 Hz - 3.5 kHz
    Gentle descending jade chime resolution (D6 -> A5 -> D5) with warm 80ms exhale tail.
    Matches Soft Exhale continuous haptic (0.30 -> 0.05 over 80ms).
    """
    t = time_axis(350)
    out = np.zeros_like(t)

    # Descending D6 -> A5 -> D5 resolution
    for ms, note, gain in [(0, "D6", 0.70), (55, "A5", 0.65), (115, "D5", 0.80)]:
        t_n = time_axis(350 - ms)
        chime = jade_chime_layer(t_n, NOTE_FREQ[note], decay_ms=145.0, shimmer=0.45)
        pluck = guzheng_pluck(t_n, NOTE_FREQ[note] * 0.5, decay_ms=155.0, brightness=0.75)
        mix_at(out, 0.55 * chime + 0.50 * pluck, ms, gain)

    # Warm downward breath exhale (680 Hz -> 293.66 Hz D4)
    exhale = freq_sweep_osc(t, 680.0, NOTE_FREQ["D4"], mode="exp") * adsr_envelope(len(t), 10, 90, 0.30, 240)
    out += 0.38 * exhale
    return butter_filter(out, (300.0, 3500.0), btype="band")


# =============================================================================
# 4. META & SANCTUARY CODEX SYNTHESIZERS (SFX_META_*)
# =============================================================================

def synth_meta_codex_slide() -> np.ndarray:
    """
    SFX_META_CODEX_SLIDE: 150 ms | 240 Hz - 1.4 kHz (target peak -12.0 dBFS)
    Ultra-soft silk page glide / calm water brush for flipping rapidly through Codex fish
    without high-frequency ear fatigue or sharp transients.
    """
    t = time_axis(150)
    # Soft warm water/silk upward glide (240 Hz -> 520 Hz)
    glide_env = adsr_envelope(len(t), attack_ms=14.0, decay_ms=52.0, sustain_level=0.28, release_ms=80.0)
    glide = 0.65 * freq_sweep_osc(t, 240.0, 520.0, mode="exp") * glide_env

    # Gentle warm brushed silk texture filtered strictly <= 1.4 kHz
    silk = butter_filter(pink_noise(len(t), seed=612), (260.0, 1350.0), btype="band", order=3)
    silk_env = adsr_envelope(len(t), attack_ms=18.0, decay_ms=48.0, sustain_level=0.22, release_ms=78.0)

    # Whisper-soft muted water droplet at 45ms
    drop = water_droplet_bloop(t, f_start=340.0, f_end=580.0, duration_ms=55.0)
    out = glide + 0.32 * silk * silk_env
    mix_at(out, drop, 35.0, 0.25)
    return butter_filter(out, 1400.0, btype="low", order=3)


def synth_meta_blessing_ritual() -> np.ndarray:
    """
    SFX_META_BLESSING_RITUAL: 1,100 ms | 146 Hz - 2.6 kHz
    Warm wooden temple gong & Guzheng D Major bloom (D3 - A3 - D4 - F#4 - A4)
    free of harsh metallic partials or piercing upper-octave resonance.
    """
    t = time_axis(1100)
    out = np.zeros_like(t)

    # 1. Warm felt wooden mallet impact & deep body bloom (D3 = 146.83 Hz)
    body = sub_bass_layer(t, root_freq=NOTE_FREQ["D3"], punch_start_hz=175.0, decay_ms=260.0, drive=1.15)
    body_env = adsr_envelope(len(t), attack_ms=18.0, decay_ms=340.0, sustain_level=0.24, release_ms=720.0)
    out += 0.55 * body * body_env

    # 2. Staggered warm Guzheng & gentle bell chord bloom (D3 - A3 - D4 - F#4 - A4)
    bloom_notes = [
        (0.0, "D3", 0.55),
        (55.0, "A3", 0.60),
        (115.0, "D4", 0.72),
        (180.0, "F#4", 0.68),
        (250.0, "A4", 0.64),
    ]
    for ms, note, gain in bloom_notes:
        t_n = time_axis(1100.0 - ms)
        pluck = guzheng_pluck(t_n, NOTE_FREQ[note], decay_ms=420.0, brightness=0.42)
        warm_bell = jade_chime_layer(t_n, NOTE_FREQ[note], decay_ms=360.0, shimmer=0.12)
        mix_at(out, 0.72 * pluck + 0.28 * warm_bell, ms, gain)

    # 3. Gentle warm silk air wash (500 Hz - 2.1 kHz)
    air = butter_filter(pink_noise(len(t), seed=618), (500.0, 2100.0), btype="band", order=3)
    air_env = adsr_envelope(len(t), attack_ms=110.0, decay_ms=380.0, sustain_level=0.18, release_ms=590.0)
    out += 0.16 * air * air_env
    return butter_filter(out, 2600.0, btype="low", order=3)


# =============================================================================
# REGISTRY OF ALL [CORE GAMEPLAY / COMBO] EVENTS
# =============================================================================

def build_event_registry() -> List[EventSpec]:
    specs: List[EventSpec] = [
        # --- Group 2.2: Core Loop & Pond Interaction (SFX_CORE_*) ---
        EventSpec(
            "SFX_CORE_LEVEL_START",
            "Core Loop",
            950,
            "180 Hz - 6.5 kHz",
            "Stream Cascade @ 150ms, 260ms, 380ms",
            "Stream opening + Guzheng D Major Pentatonic glissando (D4-E4-F#4-A4-B4-D5)",
            synth_core_level_start,
        ),
        EventSpec(
            "SFX_CORE_DIFFICULTY_ALERT",
            "Core Loop",
            850,
            "90 Hz - 3.8 kHz",
            "War-Drum Impact @ 0ms & 90ms + 140ms sustain",
            "Double Taiko war-drum + B2 bronze gong + tense bamboo flute",
            synth_core_difficulty_alert,
        ),
        EventSpec(
            "SFX_CORE_FISH_TAP",
            "Core Loop",
            85,
            "450 Hz - 3.4 kHz",
            "Crisp Pluck 18ms (0.42 / 0.78)",
            "Tactile bamboo-water pluck with 1.8 kHz transient snap",
            synth_core_fish_tap,
        ),
        EventSpec(
            "SFX_CORE_PRECLAIM_SPARK",
            "Core Loop",
            120,
            "650 Hz - 4.8 kHz",
            "0ms (Silent haptic to preserve FISH_TAP clarity)",
            "Warm D5->A5 spirit glint confirming gate slot reservation",
            synth_core_preclaim_spark,
            target_peak=0.68,
        ),
        EventSpec(
            "SFX_CORE_POND_SPLASH",
            "Core Loop",
            160,
            "280 Hz - 2.4 kHz",
            "Water Cushion 22ms (0.22 / 0.20)",
            "Warm organic koi pond splash (primary variant)",
            synth_core_pond_splash,
        ),
        EventSpec(
            "SFX_CORE_POND_SPLASH_1",
            "Core Loop",
            160,
            "280 Hz - 2.4 kHz",
            "Water Cushion 22ms (0.22 / 0.20)",
            "Warm organic koi pond splash (variant 1 - deep)",
            synth_core_pond_splash_1,
        ),
        EventSpec(
            "SFX_CORE_POND_SPLASH_2",
            "Core Loop",
            160,
            "280 Hz - 2.4 kHz",
            "Water Cushion 22ms (0.22 / 0.20)",
            "Warm organic koi pond splash (variant 2 - medium)",
            synth_core_pond_splash_2,
        ),
        EventSpec(
            "SFX_CORE_POND_SPLASH_3",
            "Core Loop",
            160,
            "280 Hz - 2.4 kHz",
            "Water Cushion 22ms (0.22 / 0.20)",
            "Warm organic koi pond splash (variant 3 - bright)",
            synth_core_pond_splash_3,
        ),
        EventSpec(
            "SFX_CORE_POND_SWIPE_TICK",
            "Core Loop",
            95,
            "400 Hz - 2.0 kHz",
            "Velvet Ripple Tick 10ms (0.20 / 0.30)",
            "Silky water swirl micro-tick per 35-degree pond swipe arc",
            synth_core_pond_swipe_tick,
        ),
        EventSpec(
            "SFX_CORE_POND_REVERSE",
            "Core Loop",
            240,
            "200 Hz - 2.8 kHz",
            "Tidal Turn 70ms Continuous (0.35 -> 0.65)",
            "Tidal water whoosh-swirl + synchronized koi school turn",
            synth_core_pond_reverse,
        ),
        EventSpec(
            "SFX_CORE_FISH_TO_GATE",
            "Core Loop",
            260,
            "580 Hz - 6.8 kHz",
            "Gate Arrival Tap 16ms (0.38 / 0.65)",
            "Root D5 (587.33 Hz) Guzheng + Jade Chime for gate arrival",
            synth_core_fish_to_gate,
        ),
        EventSpec(
            "SFX_CORE_DRAGON_ASCEND",
            "Core Loop",
            720,
            "140 Hz - 9.5 kHz",
            "Ascension Lift 110ms Continuous (0.45 -> 0.15)",
            "Cloud thunder sub-bass + silk wind + ascending spirit chimes",
            synth_core_dragon_ascend,
        ),
        EventSpec(
            "SFX_CORE_TASK_COMPLETE",
            "Core Loop",
            520,
            "350 Hz - 8.0 kHz",
            "Satisfying Seal Double-Pulse @ 0ms & 60ms (110ms total)",
            "D Major triad arpeggio (D5-F#5-A5) on Guzheng + Jade Chime",
            synth_core_task_complete,
        ),
        EventSpec(
            "SFX_CORE_HINT_NUDGE",
            "Core Loop",
            140,
            "900 Hz - 3.2 kHz",
            "0ms (Silent haptic)",
            "Subtle lotus dewdrop chime after 4.0s idle",
            synth_core_hint_nudge,
        ),
        # --- Group 2.3: Lane Mechanics, Pond Modifiers & Boosters ---
        EventSpec(
            "SFX_MECH_LANE_LOCKED",
            "Gameplay Mechanics",
            150,
            "160 Hz - 1.1 kHz",
            "Rigid Double-Stop @ 0ms & 50ms (75ms total)",
            "Hollow bamboo clack double-stop (D4 -> G#3 mechanical block)",
            synth_mech_lane_locked,
        ),
        EventSpec(
            "SFX_MECH_BAMBOO_UNLOCK",
            "Gameplay Mechanics",
            380,
            "320 Hz - 5.2 kHz",
            "Snap & Release @ 0ms + 90ms continuous decay",
            "Taut rope snap + ascending hollow bamboo bounce (A4 -> D5 -> F#5)",
            synth_mech_bamboo_unlock,
        ),
        EventSpec(
            "SFX_MECH_CLOUD_REVEAL",
            "Gameplay Mechanics",
            210,
            "500 Hz - 6.0 kHz",
            "Airy Puff 18ms (0.22 / 0.40)",
            "Soft airy cloud puff + delicate wind-chime reveal",
            synth_mech_cloud_reveal,
        ),
        EventSpec(
            "SFX_MECH_CAVE_EMIT",
            "Gameplay Mechanics",
            170,
            "190 Hz - 1.6 kHz",
            "Deep Bubble Thump 25ms (0.35 / 0.25)",
            "Sub-aquatic cavern bubble thump with short dark reflection",
            synth_mech_cave_emit,
        ),
        EventSpec(
            "SFX_MECH_CAVE_CLOSE",
            "Gameplay Mechanics",
            260,
            "150 Hz - 2.2 kHz",
            "Stone Settle 35ms (0.45 / 0.35)",
            "Submerged river-stone settle + warm marimba confirmation",
            synth_mech_cave_close,
        ),
        EventSpec(
            "SFX_MECH_SCHOOL_CHAIN",
            "Gameplay Mechanics",
            90,
            "550 Hz - 4.5 kHz",
            "Rapid Ripple Train 14ms (0.35 / 0.75)",
            "Magnetic school rapid follow-launch with spirit overtone",
            synth_mech_school_chain,
        ),
        EventSpec(
            "SFX_MECH_JADE_SLUICE",
            "Gameplay Mechanics",
            140,
            "650 Hz - 4.2 kHz",
            "Jade Latch 20ms (0.48 / 0.82)",
            "Jade stone sluice sliding and latching into groove (D5 -> A5)",
            synth_mech_jade_sluice,
        ),
        EventSpec(
            "SFX_MECH_BUBBLE_POP",
            "Gameplay Mechanics",
            150,
            "800 Hz - 6.5 kHz",
            "Crisp Pop 16ms (0.50 / 0.90)",
            "Glass-water resonance bubble pop + jade harmonic ring",
            synth_mech_bubble_pop,
        ),
        EventSpec(
            "SFX_MECH_COLOR_FUSION",
            "Gameplay Mechanics",
            310,
            "450 Hz - 7.2 kHz",
            "Harmonic Merge @ 0ms -> 65ms convergence",
            "Two intertwining tones converging into radiant D5+A5 fifth",
            synth_mech_color_fusion,
        ),
        EventSpec(
            "SFX_BOOST_TARGET_START",
            "Boosters",
            280,
            "300 Hz - 6.0 kHz",
            "Focus Charge 35ms (0.45 / 0.65)",
            "Spirit aura gather swell + awaiting jade bell chime",
            synth_boost_target_start,
        ),
        EventSpec(
            "SFX_BOOST_DRAGON_STORM",
            "Boosters",
            920,
            "80 Hz - 10 kHz",
            "Tempest Roar @ 0ms + 280ms continuous swirl",
            "Hydro-tempest 80 Hz sub impact + dragon flute roar + scale chimes",
            synth_boost_dragon_storm,
        ),
        EventSpec(
            "SFX_BOOST_RAINBOW_BLESS",
            "Boosters",
            580,
            "600 Hz - 11 kHz",
            "Shimmer Cascade @ 0ms, 55ms, 115ms",
            "Prismatic D Major Pentatonic glissando (D5-E5-F#5-A5-B5-D6)",
            synth_boost_rainbow_bless,
        ),
        EventSpec(
            "SFX_BOOST_VORTEX_SWIRL",
            "Boosters",
            680,
            "130 Hz - 7.5 kHz",
            "Whirlpool Spin 320ms sinusoidal continuous",
            "360-degree hydro-vortex swirl + wind-chime formation lock",
            synth_boost_vortex_swirl,
        ),
        # --- Group 2.4: Combo, Streak & Fever Overdrive (SFX_COMBO_*) ---
        EventSpec(
            "SFX_COMBO_ASCEND_CHAIN",
            "Combo & Fever",
            260,
            "580 Hz - 8.5 kHz",
            "Escalating Pulse (Base D5 1.000x)",
            "Base D5 ascend combo note (dynamically pitched or used as x1)",
            lambda: synth_combo_ascend_tier(1),
        ),
    ]

    # Add explicit Combo x1 .. x6+ individual files matching the 10ms Haptic Envelope progression
    haptic_tier_desc = {
        1: "Combo x1 (D5 1.000x): Crisp Single Pulse 20ms (Peak 0.35 / 0.60)",
        2: "Combo x2 (E5 1.122x): Snappy Single Pulse 30ms (Peak 0.45 / 0.68)",
        3: "Combo x3 (F#5 1.260x): Punchy Resonant Pulse 40ms (Peak 0.55 / 0.78)",
        4: "Combo x4 (A5 1.498x): Asymmetric Micro-Double-Pulse 50ms (Peak 0.65 / 0.85)",
        5: "Combo x5 (B5 1.682x): Crisp Double-Tap Accent @ 0ms & 40ms, 70ms total (Peak 0.82 / 0.95)",
        6: "Combo x6+ (D6 2.000x): Climax Double-Tap + Silver Shimmer Tail 80ms (Peak 0.90 / 0.98)",
    }
    for tier_idx, (suffix, ratio, note_name) in enumerate(PENTATONIC_RATIOS, start=1):
        specs.append(
            EventSpec(
                f"SFX_COMBO_ASCEND_CHAIN_{suffix}",
                "Combo & Fever",
                260,
                "580 Hz - 8.5 kHz",
                haptic_tier_desc[tier_idx],
                f"Combo Tier {tier_idx} ({note_name}, {ratio:.3f}x) synced to {haptic_tier_desc[tier_idx]}",
                lambda t_idx=tier_idx: synth_combo_ascend_tier(t_idx),
            )
        )

    specs.extend(
        [
            EventSpec(
                "SFX_COMBO_PEARL_CHARGE",
                "Combo & Fever",
                140,
                "600 Hz - 4.8 kHz",
                "Merged with ASCEND_CHAIN haptic (anti-mud)",
                "Warm Dragon Pearl crystalline overtone charge (stacks 1..7)",
                synth_combo_pearl_charge,
                target_peak=0.72,
            ),
            EventSpec(
                "SFX_COMBO_FEVER_IGNITE",
                "Combo & Fever",
                880,
                "75 Hz - 12 kHz",
                "Dragon Awakening @ 0ms -> 55ms -> 220ms Continuous",
                "Stack 8/8 Fever ignition: 75 Hz Taiko + golden gong + D Major Add9 chord",
                synth_combo_fever_ignite,
            ),
            EventSpec(
                "SFX_COMBO_FEVER_END",
                "Combo & Fever",
                350,
                "300 Hz - 3.5 kHz",
                "Soft Exhale 80ms Continuous (0.30 -> 0.05)",
                "Descending jade chime resolution (D6 -> A5 -> D5) closing Fever Mode",
                synth_combo_fever_end,
            ),
            # --- Group 4: Meta & Sanctuary Codex (SFX_META_*) ---
            EventSpec(
                "SFX_META_CODEX_SLIDE",
                "Meta Codex",
                150,
                "240 Hz - 1.4 kHz",
                "Gentle Selection Pulse 14ms (0.22 / 0.45)",
                "Ultra-soft silk glide & calm droplet for flipping fish in Codex (-12 dBFS peak)",
                synth_meta_codex_slide,
                target_peak=10.0 ** (-12.0 / 20.0),
            ),
            EventSpec(
                "SFX_META_BLESSING_RITUAL",
                "Meta Codex",
                1100,
                "146 Hz - 2.6 kHz",
                "Sacred Bloom @ 0ms Transient -> 45ms Continuous Decay (250ms)",
                "Warm wooden gong & Guzheng D Major bloom (D3-A3-D4-F#4-A4) free of harsh highs",
                synth_meta_blessing_ritual,
                target_peak=10.0 ** (-3.5 / 20.0),
            ),
        ]
    )
    return specs


# =============================================================================
# CLI RUNNER
# =============================================================================

def write_wav_safe(wav_path: Path, sr: int, pcm16: np.ndarray, retries: int = 12) -> None:
    """Write WAV via hidden temp file + atomic replace with backoff to avoid Windows/Unity locks."""
    import io
    import os
    import time

    buf = io.BytesIO()
    wavfile.write(buf, sr, pcm16)
    raw = buf.getvalue()
    tmp_path = wav_path.with_name(f".{wav_path.name}.tmp")
    last_err: Exception | None = None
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


def generate_all(output_dir: Path, selected_events: List[str] | None = None) -> List[Dict[str, object]]:
    output_dir.mkdir(parents=True, exist_ok=True)
    registry = build_event_registry()
    filter_set = {e.upper() for e in selected_events} if selected_events else None

    manifest_rows: List[Dict[str, object]] = []
    for spec in registry:
        if filter_set and spec.event_id.upper() not in filter_set:
            continue

        raw_wave = spec.synth_fn()
        pcm16 = finalize_wave(raw_wave, target_peak=spec.target_peak)
        wav_path = output_dir / f"{spec.event_id}.wav"
        write_wav_safe(wav_path, SAMPLE_RATE, pcm16)

        actual_ms = round(len(pcm16) * 1000.0 / SAMPLE_RATE, 2)
        peak_dbfs = round(20.0 * math.log10(max(1e-6, float(np.max(np.abs(pcm16))) / 32767.0)), 2)

        row = {
            "event_id": spec.event_id,
            "category": spec.category,
            "file": wav_path.name,
            "sample_rate_hz": SAMPLE_RATE,
            "bit_depth": 16,
            "channels": 1,
            "target_duration_ms": spec.duration_ms,
            "actual_duration_ms": actual_ms,
            "num_samples": int(len(pcm16)),
            "peak_dbfs": peak_dbfs,
            "freq_band": spec.freq_band,
            "haptic_sync": spec.haptic_sync_ms,
            "description": spec.description,
        }
        manifest_rows.append(row)
        print(
            f"[OK] {spec.event_id:<28} | {actual_ms:>6.1f} ms ({len(pcm16):>5d} smp) "
            f"| Peak {peak_dbfs:>6.2f} dBFS | {wav_path.name}"
        )

    manifest_path = output_dir / "sfx_core_combo_manifest.json"
    merged_rows = manifest_rows
    if filter_set and manifest_path.exists():
        try:
            existing_doc = json.loads(manifest_path.read_text(encoding="utf-8"))
            existing_by_id = {
                str(r.get("event_id", "")).upper(): r
                for r in existing_doc.get("events", [])
                if isinstance(r, dict) and r.get("event_id")
            }
            for r in manifest_rows:
                existing_by_id[str(r["event_id"]).upper()] = r
            ordered_ids = [s.event_id.upper() for s in registry]
            merged_rows = [existing_by_id[eid] for eid in ordered_ids if eid in existing_by_id]
        except Exception:
            merged_rows = manifest_rows

    manifest_doc = {
        "sample_rate_hz": SAMPLE_RATE,
        "bit_depth": 16,
        "channels": 1,
        "count": len(merged_rows),
        "events": merged_rows,
    }
    manifest_path.write_text(json.dumps(manifest_doc, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"\nSynthesized {len(manifest_rows)} WAV files (44.1kHz / 16-bit PCM) -> {output_dir}")
    print(f"Manifest exported -> {manifest_path}")
    return manifest_rows


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Synthesize CarpFlow [Core Gameplay / Combo] 44.1kHz/16-bit WAV suite."
    )
    default_out = Path(__file__).resolve().parent.parent / "Assets" / "CarpFlow" / "Audio" / "Synthesized"
    parser.add_argument(
        "-o",
        "--output-dir",
        type=Path,
        default=default_out,
        help=f"Output directory for generated .wav files (default: {default_out})",
    )
    parser.add_argument(
        "-e",
        "--event",
        nargs="*",
        help="Optional specific Event IDs to synthesize (e.g. SFX_CORE_FISH_TAP SFX_COMBO_FEVER_IGNITE)",
    )
    parser.add_argument(
        "--list",
        action="store_true",
        help="List all registered [Core Gameplay / Combo] events and exit.",
    )
    args = parser.parse_args()

    if args.list:
        for spec in build_event_registry():
            print(f"{spec.event_id:<30} | {spec.duration_ms:>4d} ms | {spec.freq_band:<18} | {spec.description}")
        return

    generate_all(args.output_dir, args.event)


if __name__ == "__main__":
    main()

