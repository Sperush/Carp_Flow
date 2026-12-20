import argparse
import os
import re
import subprocess
import imageio_ffmpeg
from audio_utils import build_clean_audio_filters, measure_audio_db

IN_DIR = r"c:\Users\Admin\Videos\lv13-20"
OUT_DIR = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt\outputs\Lv13-20"

LEVEL_SPECS = [
    {"code": "LV13", "level": 13, "src": "2026-12-18 23-35-11.mp4", "out": "KoiFlow_Level_13_Hard.mp4",      "start": 0.0,  "end": 66.1,  "hold": 0.8, "badge": "Hard"},
    {"code": "LV14", "level": 14, "src": "2026-12-18 23-36-50.mp4", "out": "KoiFlow_Level_14_Hard.mp4",      "start": 0.0,  "end": 48.4,  "hold": 0.6, "badge": "Hard"},
    {"code": "LV15", "level": 15, "src": "2026-12-18 23-37-49.mp4", "out": "KoiFlow_Level_15.mp4",           "start": 0.0,  "end": 36.7,  "hold": 0.0, "badge": ""},
    {"code": "LV16", "level": 16, "src": "2026-12-18 23-38-50.mp4", "out": "KoiFlow_Level_16.mp4",           "start": 0.0,  "end": 39.6,  "hold": 0.8, "badge": ""},
    {"code": "LV17", "level": 17, "src": "2026-12-18 23-39-38.mp4", "out": "KoiFlow_Level_17.mp4",           "start": 0.0,  "end": 46.5,  "hold": 0.6, "badge": ""},
    {"code": "LV18", "level": 18, "src": "2026-12-18 23-40-30.mp4", "out": "KoiFlow_Level_18_Hard.mp4",      "start": 24.0, "end": 56.3,  "hold": 0.7, "badge": "Hard"},
    {"code": "LV19", "level": 19, "src": "2026-12-18 23-42-24.mp4", "out": "KoiFlow_Level_19_Hard.mp4",      "start": 0.0,  "end": 54.7,  "hold": 0.0, "badge": "Hard"},
    {"code": "LV20", "level": 20, "src": "2026-12-18 23-43-35.mp4", "out": "KoiFlow_Level_20_SuperHard.mp4", "start": 45.6, "end": 104.7, "hold": 0.0, "badge": "Super Hard"},
]


def render_one(ffmpeg, spec):
    src_path = os.path.join(IN_DIR, spec["src"])
    out_path = os.path.join(OUT_DIR, spec["out"])
    start = float(spec["start"])
    end = float(spec["end"])
    hold = float(spec["hold"])
    total_dur = max(0.5, (end - start) + hold)

    v_steps = [f"[0:v]trim=start={start:.2f}:end={end:.2f},setpts=PTS-STARTPTS,fps=60"]
    if hold > 0:
        v_steps.append(f"tpad=stop_mode=clone:stop_duration={hold:.2f}")
    v_chain = ",".join(v_steps) + "[vbase]"

    _, raw_max_db = measure_audio_db(ffmpeg, src_path, f"[0:a]atrim=start={start:.2f}:end={end:.2f},asetpts=PTS-STARTPTS")
    clean_af = build_clean_audio_filters(raw_max_db, hold_sec=hold, total_dur=total_dur)
    a_chain = f"[0:a]atrim=start={start:.2f}:end={end:.2f},asetpts=PTS-STARTPTS,{clean_af}[aout]"

    filter_complex = ";".join([
        v_chain,
        "[vbase]eq=contrast=1.03:saturation=1.07:brightness=0.01,unsharp=3:3:0.25,format=yuv420p[vout]",
        a_chain,
    ])

    cmd = [
        ffmpeg, "-y",
        "-i", src_path,
        "-filter_complex", filter_complex,
        "-map", "[vout]",
        "-map", "[aout]",
        "-c:v", "libx264",
        "-preset", "fast",
        "-crf", "18",
        "-pix_fmt", "yuv420p",
        "-r", "60",
        "-c:a", "aac",
        "-b:a", "192k",
        "-ar", "48000",
        "-movflags", "+faststart",
        out_path,
    ]
    res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if res.returncode != 0:
        print(res.stderr)
        raise RuntimeError(f"Failed rendering {spec['code']} ({spec['src']})")

    chk = subprocess.run([ffmpeg, "-hide_banner", "-i", out_path], capture_output=True, text=True, encoding="utf-8", errors="replace")
    dur_m = re.search(r"Duration:\s*(\d+:\d+:\d+\.\d+)", chk.stderr)
    dur_str = dur_m.group(1) if dur_m else "?"
    wh_m = re.search(r"Video:.*?,\s*(\d{2,5}x\d{2,5})\b", chk.stderr)
    wh_str = wh_m.group(1) if wh_m else "?"
    size_mb = os.path.getsize(out_path) / (1024 * 1024)
    print(f"OK [{spec['code']}] {spec['out']} | {wh_str} | dur={dur_str} | {size_mb:.1f} MB | trim={start:.1f}..{end:.1f} | hold={hold:.1f}s")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", default="", help="Comma-separated codes like LV13,LV18")
    args = parser.parse_args()

    only_set = {c.strip().upper() for c in args.only.split(",") if c.strip()}
    os.makedirs(OUT_DIR, exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()

    for spec in LEVEL_SPECS:
        if only_set and spec["code"] not in only_set:
            continue
        render_one(ffmpeg, spec)


if __name__ == "__main__":
    main()
