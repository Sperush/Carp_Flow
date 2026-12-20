import re
import subprocess


def measure_audio_db(ffmpeg_exe, src_path, audio_filter="[0:a]anull"):
    """Return (mean_volume_db, max_volume_db) for an input audio stream or trimmed chain."""
    cmd = [
        ffmpeg_exe, "-hide_banner", "-i", src_path,
        "-filter_complex", f"{audio_filter},volumedetect[am]",
        "-map", "[am]", "-f", "null", "-"
    ]
    res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    m = re.search(r"mean_volume:\s*([-\d.]+)\s*dB", res.stderr)
    x = re.search(r"max_volume:\s*([-\d.]+)\s*dB", res.stderr)
    return (float(m.group(1)) if m else -99.0, float(x.group(1)) if x else -99.0)


def build_clean_audio_filters(max_db, hold_sec=0.0, total_dur=0.0):
    """
    Build clean linear audio filters without single-pass loudnorm pumping:
    - If raw max < -55 dB (true dead-silence / noise floor only), mute cleanly.
    - If quiet digital recording (-55 <= max_db < -12 dB), boost linearly up to -2.5 dB peak.
    - Otherwise strip 50/60Hz hum (highpass=60, lowpass=18000) + fixed linear peak gain <= +5 dB.
    """
    if max_db < -55.0:
        steps = ["volume=0"]
    elif max_db < -12.0:
        gain_db = min(32.0, max(0.0, -2.5 - max_db))
        steps = ["highpass=f=100", "lowpass=f=17500"]
        if gain_db > 0.1:
            steps.append(f"volume={gain_db:.2f}dB")
    else:
        gain_db = min(5.0, max(0.0, -2.0 - max_db))
        steps = ["highpass=f=60", "lowpass=f=18000"]
        if gain_db > 0.1:
            steps.append(f"volume={gain_db:.2f}dB")

    if hold_sec > 0:
        steps.append(f"apad=pad_dur={hold_sec:.2f}")
    if total_dur > 0.4:
        fade_st = max(0.0, total_dur - 0.35)
        steps.append(f"afade=t=out:st={fade_st:.2f}:d=0.35")
    return ",".join(steps)
