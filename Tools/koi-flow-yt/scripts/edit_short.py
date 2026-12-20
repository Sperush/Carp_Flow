import argparse
import json
import os
import re
import subprocess
import tempfile
import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont
from audio_utils import build_clean_audio_filters, measure_audio_db

FONT_BOLD_PATH = r"C:\Windows\Fonts\seguibl.ttf"
FONT_SUB_PATH = r"C:\Windows\Fonts\arialbd.ttf"


def probe_video_size(ffmpeg, path):
    p = subprocess.run([ffmpeg, "-hide_banner", "-i", path], capture_output=True, text=True, encoding="utf-8", errors="replace")
    m = re.search(r"Video:.*?,\s*(\d{2,5})x(\d{2,5})\b", p.stderr)
    if m:
        return int(m.group(1)), int(m.group(2))
    return 840, 1792


def hex_to_rgb(hex_str, fallback=(255, 107, 53)):
    s = str(hex_str or "").strip().lstrip("#")
    if len(s) != 6:
        return fallback
    return tuple(int(s[i : i + 2], 16) for i in (0, 2, 4))


def render_caption_png(cap, out_path, width=840, height=1792):
    img = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    line1 = str(cap.get("line1", "")).strip()
    highlight = str(cap.get("highlight", "")).strip()
    line2 = str(cap.get("line2", "")).strip()
    accent_rgb = hex_to_rgb(cap.get("accent_color", "#ff6b35"))
    scale = width / 1080.0
    y_center = int(int(cap.get("y_center_px", 235)) * (height / 1920.0))

    max_text_w = int(820 * scale)
    font_size = max(24, int(46 * scale))
    font1 = ImageFont.truetype(FONT_BOLD_PATH, font_size)
    while font_size > 22:
        font1 = ImageFont.truetype(FONT_BOLD_PATH, font_size)
        bbox = draw.textbbox((0, 0), line1, font=font1)
        if (bbox[2] - bbox[0]) <= max_text_w:
            break
        font_size -= 2

    font2 = ImageFont.truetype(FONT_SUB_PATH, max(16, int(26 * scale)))

    b1 = draw.textbbox((0, 0), line1, font=font1)
    w1 = b1[2] - b1[0]
    h1 = b1[3] - b1[1]

    w2, h2 = 0, 0
    if line2:
        b2 = draw.textbbox((0, 0), line2, font=font2)
        w2 = b2[2] - b2[0]
        h2 = b2[3] - b2[1]

    pad_x = max(18, int(34 * scale))
    pad_y = max(12, int(18 * scale))
    gap = max(6, int(10 * scale)) if line2 else 0
    pill_w = min(int(920 * scale), max(w1, w2) + pad_x * 2)
    pill_h = h1 + h2 + gap + pad_y * 2

    x0 = (width - pill_w) // 2
    y0 = max(int(145 * height / 1920.0), y_center - pill_h // 2)
    x1 = x0 + pill_w
    y1 = y0 + pill_h

    # Subtle outer drop shadow
    draw.rounded_rectangle(
        [(x0 + 3, y0 + 5), (x1 + 3, y1 + 5)],
        radius=22,
        fill=(0, 0, 0, 125),
    )
    # Main dark glass pill + colored accent border
    draw.rounded_rectangle(
        [(x0, y0), (x1, y1)],
        radius=22,
        fill=(10, 16, 26, 214),
        outline=accent_rgb + (240,),
        width=3,
    )

    # Render line1 with optional colored highlight substring
    cur_x = (width - w1) // 2 - b1[0]
    text_y1 = y0 + pad_y - b1[1]
    if highlight and highlight in line1:
        idx = line1.index(highlight)
        parts = [
            (line1[:idx], (255, 255, 255, 255)),
            (highlight, accent_rgb + (255,)),
            (line1[idx + len(highlight) :], (255, 255, 255, 255)),
        ]
        # Measure cumulative advance cleanly using substring widths
        prefix_len = 0
        for part_text, color in parts:
            if not part_text:
                continue
            prefix_str = line1[:prefix_len]
            if prefix_str:
                adv = draw.textlength(prefix_str, font=font1)
            else:
                adv = 0.0
            px = cur_x + adv
            draw.text((px + 2, text_y1 + 2), part_text, font=font1, fill=(0, 0, 0, 180))
            draw.text((px, text_y1), part_text, font=font1, fill=color)
            prefix_len += len(part_text)
    else:
        draw.text((cur_x + 2, text_y1 + 2), line1, font=font1, fill=(0, 0, 0, 180))
        draw.text((cur_x, text_y1), line1, font=font1, fill=(255, 255, 255, 255))

    if line2:
        b2 = draw.textbbox((0, 0), line2, font=font2)
        text_x2 = (width - (b2[2] - b2[0])) // 2 - b2[0]
        text_y2 = y0 + pad_y + h1 + gap - b2[1]
        draw.text((text_x2, text_y2), line2, font=font2, fill=(219, 231, 243, 245))

    img.save(out_path, "PNG")


def run_edit(config_path):
    with open(config_path, "r", encoding="utf-8") as f:
        cfg = json.load(f)

    input_path = cfg["input_path"]
    output_path = cfg["output_path"]
    segments = cfg["segments"]
    captions = cfg.get("captions", [])

    os.makedirs(os.path.dirname(os.path.abspath(output_path)), exist_ok=True)
    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()

    src_w, src_h = probe_video_size(ffmpeg, input_path)

    with tempfile.TemporaryDirectory() as tmpdir:
        inputs = ["-i", input_path]
        cap_files = []
        for idx, cap in enumerate(captions):
            p = os.path.join(tmpdir, f"cap_{idx:02d}.png")
            render_caption_png(cap, p, width=src_w, height=src_h)
            cap_files.append(p)
            inputs.extend(["-loop", "1", "-i", p])

        filters = []
        v_labels = []
        a_labels = []
        for i, seg in enumerate(segments):
            start = float(seg["start"])
            end = float(seg["end"])
            speed = float(seg.get("speed", 1.0))
            v_lbl = f"vs{i}"
            a_lbl = f"as{i}"
            filters.append(
                f"[0:v]trim=start={start}:end={end},setpts=(PTS-STARTPTS)/{speed:.4f},fps=60[{v_lbl}]"
            )
            filters.append(
                f"[0:a]atrim=start={start}:end={end},asetpts=PTS-STARTPTS,atempo={speed:.4f}[{a_lbl}]"
            )
            v_labels.append(f"[{v_lbl}]")
            a_labels.append(f"[{a_lbl}]")

        n_seg = len(segments)
        concat_inputs = "".join(f"{v_labels[i]}{a_labels[i]}" for i in range(n_seg))
        filters.append(f"{concat_inputs}concat=n={n_seg}:v=1:a=1[vcat][acat]")

        # Keep exact native video size with crisp color/contrast polish (no 9:16 sidebars)
        filters.append(
            "[vcat]eq=contrast=1.04:saturation=1.10:brightness=0.01,"
            "unsharp=3:3:0.35[vcomp]"
        )

        curr_v = "vcomp"
        for idx, cap in enumerate(captions):
            in_idx = idx + 1
            next_v = f"vc{idx}"
            c_start = float(cap["start"])
            c_end = float(cap["end"])
            filters.append(
                f"[{curr_v}][{in_idx}:v]overlay=0:0:shortest=1:enable='between(t,{c_start:.2f},{c_end:.2f})'[{next_v}]"
            )
            curr_v = next_v

        filters.append(f"[{curr_v}]format=yuv420p[vout]")
        _, raw_max_db = measure_audio_db(ffmpeg, input_path)
        total_out_dur = sum((float(s["end"]) - float(s["start"])) / float(s.get("speed", 1.0)) for s in segments)
        clean_af = build_clean_audio_filters(raw_max_db, hold_sec=0.0, total_dur=total_out_dur)
        filters.append(f"[acat]{clean_af}[aout]")

        filter_complex = ";".join(filters)

        cmd = [
            ffmpeg,
            "-y",
            *inputs,
            "-filter_complex",
            filter_complex,
            "-map",
            "[vout]",
            "-map",
            "[aout]",
            "-c:v",
            "libx264",
            "-preset",
            "medium",
            "-crf",
            "18",
            "-pix_fmt",
            "yuv420p",
            "-r",
            "60",
            "-c:a",
            "aac",
            "-b:a",
            "192k",
            "-ar",
            "48000",
            "-movflags",
            "+faststart",
            output_path,
        ]
        print("Running FFmpeg encode ->", output_path)
        res = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if res.returncode != 0:
            print(res.stderr)
            raise RuntimeError(f"FFmpeg exited with code {res.returncode}")

        # Verify output stream
        chk = subprocess.run([ffmpeg, "-hide_banner", "-i", output_path], capture_output=True, text=True, encoding="utf-8", errors="replace")
        for line in chk.stderr.splitlines():
            if any(k in line for k in ("Duration:", "Stream #")):
                print("OUT:", line.strip())


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("config", help="Path to edit JSON config")
    args = parser.parse_args()
    run_edit(args.config)
