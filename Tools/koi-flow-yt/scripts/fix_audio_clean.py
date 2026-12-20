import os
import re
import subprocess
import tempfile
import imageio_ffmpeg
from batch_edit_lv1_12 import IN_DIR, LEVEL_SPECS, OUT_DIR
from edit_ep01_aso_v2 import HOLD_TAIL_SEC, INPUT_VIDEO as EP01_SRC, OUTPUT_VIDEO as EP01_OUT, SEGMENTS as EP01_SEGS

ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()


def measure_audio(src_path, filter_prefix):
    cmd = [
        ffmpeg, "-hide_banner", "-i", src_path,
        "-filter_complex", f"{filter_prefix},volumedetect[am]",
        "-map", "[am]", "-f", "null", "-"
    ]
    res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    m = re.search(r"mean_volume:\s*([-\d.]+)\s*dB", res.stderr)
    x = re.search(r"max_volume:\s*([-\d.]+)\s*dB", res.stderr)
    return (float(m.group(1)) if m else -99.0, float(x.group(1)) if x else -99.0)


def build_clean_audio_filter(prefix, mean_db, max_db, hold_sec, total_dur):
    fade_st = max(0.0, total_dur - 0.35)
    if prefix.startswith("[") and prefix.endswith("]"):
        if max_db < -30.0:
            body = ["volume=0"]
            mode = "MUTED_NOISE_FLOOR"
        else:
            gain_db = min(5.0, max(0.0, -2.0 - max_db))
            body = ["highpass=f=60,lowpass=f=18000"]
            if gain_db > 0.1:
                body.append(f"volume={gain_db:.2f}dB")
            mode = f"CLEAN_GAIN(+{gain_db:.1f}dB)"
        if hold_sec > 0:
            body.append(f"apad=pad_dur={hold_sec:.2f}")
        body.append(f"afade=t=out:st={fade_st:.2f}:d=0.35")
        return prefix + ",".join(body) + "[aout]", mode

    if max_db < -30.0:
        # Recording was muted / noise-floor only -> output pure clean silence
        steps = [prefix, "volume=0"]
        mode = "MUTED_NOISE_FLOOR"
    else:
        gain_db = min(5.0, max(0.0, -2.0 - max_db))
        steps = [prefix, "highpass=f=60,lowpass=f=18000"]
        if gain_db > 0.1:
            steps.append(f"volume={gain_db:.2f}dB")
        mode = f"CLEAN_GAIN(+{gain_db:.1f}dB)"

    if hold_sec > 0:
        steps.append(f"apad=pad_dur={hold_sec:.2f}")
    steps.append(f"afade=t=out:st={fade_st:.2f}:d=0.35")
    return ",".join(steps) + "[aout]", mode


def remux_video(edited_mp4, raw_mp4, audio_filter):
    with tempfile.NamedTemporaryFile(suffix=".mp4", dir=os.path.dirname(edited_mp4), delete=False) as tf:
        tmp_out = tf.name
    try:
        cmd = [
            ffmpeg, "-y",
            "-i", edited_mp4,
            "-i", raw_mp4,
            "-filter_complex", audio_filter,
            "-map", "0:v:0",
            "-map", "[aout]",
            "-c:v", "copy",
            "-c:a", "aac", "-b:a", "192k", "-ar", "48000",
            "-shortest",
            "-movflags", "+faststart",
            tmp_out,
        ]
        res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if res.returncode != 0:
            print(res.stderr)
            raise RuntimeError(f"Audio remux failed for {edited_mp4}")
        os.replace(tmp_out, edited_mp4)
    finally:
        if os.path.exists(tmp_out):
            try:
                os.remove(tmp_out)
            except OSError:
                pass


def main():
    # 1. Fix all 12 Lv1-12 videos
    for spec in LEVEL_SPECS:
        raw_p = os.path.join(IN_DIR, spec["src"])
        edt_p = os.path.join(OUT_DIR, spec["out"])
        st, en, hold = float(spec["start"]), float(spec["end"]), float(spec["hold"])
        total_dur = max(0.5, (en - st) + hold)
        prefix = f"[1:a]atrim=start={st:.2f}:end={en:.2f},asetpts=PTS-STARTPTS"
        mean_db, max_db = measure_audio(raw_p, f"[0:a]atrim=start={st:.2f}:end={en:.2f},asetpts=PTS-STARTPTS")
        af, mode = build_clean_audio_filter(prefix, mean_db, max_db, hold, total_dur)
        remux_video(edt_p, raw_p, af)
        new_mean, new_max = measure_audio(edt_p, "[0:a]anull")
        print(f"[{spec['code']}] {spec['out']:30s} | RAW mean={mean_db:5.1f} max={max_db:5.1f} | {mode:20s} -> NEW mean={new_mean:5.1f} max={new_max:5.1f}")

    # 2. Fix EP01_Lv10_ASO_V2_AnimatedMascot.mp4
    seg_filters = []
    seg_labels = []
    for i, seg in enumerate(EP01_SEGS):
        seg_filters.append(f"[1:a]atrim=start={seg['start']:.2f}:end={seg['end']:.2f},asetpts=PTS-STARTPTS,atempo={seg['speed']:.4f}[as{i}]")
        seg_labels.append(f"[as{i}]")
    concat_str = "".join(seg_labels) + f"concat=n={len(EP01_SEGS)}:v=0:a=1[acon]"
    total_ep01 = sum((s["end"] - s["start"]) / s["speed"] for s in EP01_SEGS) + HOLD_TAIL_SEC

    # Measure raw trimmed audio
    raw_seg_f = [f"[0:a]atrim=start={s['start']:.2f}:end={s['end']:.2f},asetpts=PTS-STARTPTS,atempo={s['speed']:.4f}[rs{i}]" for i, s in enumerate(EP01_SEGS)]
    raw_concat = ";".join(raw_seg_f) + ";" + "".join(f"[rs{i}]" for i in range(len(EP01_SEGS))) + f"concat=n={len(EP01_SEGS)}:v=0:a=1"
    mean_db, max_db = measure_audio(EP01_SRC, raw_concat)

    tail_af, mode = build_clean_audio_filter("[acon]", mean_db, max_db, HOLD_TAIL_SEC, total_ep01)
    full_ep01_af = ";".join(seg_filters + [concat_str, tail_af])
    remux_video(EP01_OUT, EP01_SRC, full_ep01_af)
    new_mean, new_max = measure_audio(EP01_OUT, "[0:a]anull")
    print(f"[EP01] EP01_Lv10_ASO_V2_AnimatedMascot.mp4 | RAW mean={mean_db:5.1f} max={max_db:5.1f} | {mode:20s} -> NEW mean={new_mean:5.1f} max={new_max:5.1f}")


if __name__ == "__main__":
    main()
