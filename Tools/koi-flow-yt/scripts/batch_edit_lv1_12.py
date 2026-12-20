import argparse
import os
import re
import subprocess
import imageio_ffmpeg
from audio_utils import build_clean_audio_filters, measure_audio_db

IN_DIR = r"c:\Users\Admin\Videos\Lv1-12"
OUT_DIR = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt\outputs\Lv1-12"

LEVEL_SPECS = [
    {"code": "LV01", "level": 1,  "src": "2026-12-18 19-08-51.mp4", "out": "KoiFlow_Level_01.mp4", "start": 0.0, "end": 24.1, "crop_bottom": 150, "hold": 0.5},
    {"code": "LV02", "level": 2,  "src": "2026-12-18 19-09-47.mp4", "out": "KoiFlow_Level_02.mp4", "start": 0.0, "end": 11.3, "crop_bottom": 150, "hold": 0.9},
    {"code": "LV03", "level": 3,  "src": "2026-12-18 19-10-27.mp4", "out": "KoiFlow_Level_03.mp4", "start": 0.0, "end": 15.7, "crop_bottom": 150, "hold": 0.4},
    {"code": "LV04", "level": 4,  "src": "2026-12-18 19-10-52.mp4", "out": "KoiFlow_Level_04.mp4", "start": 0.0, "end": 19.4, "crop_bottom": 150, "hold": 0.0},
    {"code": "LV05", "level": 5,  "src": "2026-12-18 19-18-53.mp4", "out": "KoiFlow_Level_05.mp4", "start": 0.0, "end": 22.2, "crop_bottom": 150, "hold": 0.9},
    {"code": "LV06", "level": 6,  "src": "2026-12-18 19-19-29.mp4", "out": "KoiFlow_Level_06.mp4", "start": 0.0, "end": 16.5, "crop_bottom": 150, "hold": 0.6},
    {"code": "LV07", "level": 7,  "src": "2026-12-18 19-20-53.mp4", "out": "KoiFlow_Level_07.mp4", "start": 0.0, "end": 21.7, "crop_bottom": 150, "hold": 0.5},
    {"code": "LV08", "level": 8,  "src": "2026-12-18 19-21-25.mp4", "out": "KoiFlow_Level_08.mp4", "start": 0.0, "end": 21.1, "crop_bottom": 150, "hold": 0.9},
    {"code": "LV09", "level": 9,  "src": "2026-12-18 19-30-23.mp4", "out": "KoiFlow_Level_09.mp4", "start": 1.9, "end": 28.0, "crop_bottom": 0,   "hold": 0.9},
    {"code": "LV10", "level": 10, "src": "2026-12-18 21-20-08.mp4", "out": "KoiFlow_Level_10_SuperHard.mp4", "start": 0.0, "end": 92.6, "crop_bottom": 0, "hold": 0.3},
    {"code": "LV11", "level": 11, "src": "Edit cho EP01.mp4",       "out": "KoiFlow_Level_11.mp4", "start": 1.9, "end": 35.4, "crop_bottom": 0,   "hold": 0.8},
    {"code": "LV12", "level": 12, "src": "2026-12-18 19-33-30.mp4", "out": "KoiFlow_Level_12.mp4", "start": 1.9, "end": 34.8, "crop_bottom": 0,   "hold": 0.9},
]


def render_one(ffmpeg, spec):
    src_path = os.path.join(IN_DIR, spec["src"])
    out_path = os.path.join(OUT_DIR, spec["out"])
    start = float(spec["start"])
    end = float(spec["end"])
    crop_b = int(spec["crop_bottom"])
    hold = float(spec["hold"])
    total_dur = max(0.5, (end - start) + hold)
    fade_start = max(0.0, total_dur - 0.35)

    v_steps = [f"[0:v]trim=start={start:.2f}:end={end:.2f},setpts=PTS-STARTPTS,fps=60"]
    if crop_b > 0:
        v_steps.append(f"crop=iw:ih-{crop_b}:0:0")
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
        "-crf", "19",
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
    size_mb = os.path.getsize(out_path) / (1024 * 1024)
    print(f"OK [{spec['code']}] {spec['out']} | dur={dur_str} | {size_mb:.1f} MB | crop_bottom={crop_b} | hold={hold:.1f}s")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", default="", help="Comma-separated codes like LV01,LV06")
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
