"""Restore untouched EDIT PROFILE & KOI FLOW frames from v2_base_no_text.mp4
(verified offset: base_fi = fi - 1) and remove '_VN' from 'Sperush_VN' in BOTH
locations (header & PLAYER NAME input box) using float64 zero-mean NCC tracking
with variance guard, then splice y=0..1500 into all 4 Tier1_4Worlds_Female.mp4
videos (US, JP, KR, TW). Audio is stream-copied bit-for-bit (-c:a copy).
Nothing is uploaded.
"""

from __future__ import annotations

import os
import shutil
import subprocess
import time

import imageio_ffmpeg
import numpy as np
from PIL import Image
from scipy import signal

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
ROOT = r"d:\ProjectLearn3D\Carp_Flow\Tools\koi-flow-yt"
VOICED_ROOT = os.path.join(ROOT, "outputs", "Voiced")
UPLOAD_COPY = os.path.join(ROOT, "uploads", "1797685407332_US04_Tier1_4Worlds_Female.mp4")
BASE_SRC = r"C:\Users\Admin\.gemini\antigravity\brain\fdd8d84b-197b-4107-8906-f382da68a418\scratch\v2_base_no_text.mp4"

TARGETS = [
    ("US", os.path.join(VOICED_ROOT, "US", "US04_Tier1_4Worlds_Female.mp4")),
    ("JP", os.path.join(VOICED_ROOT, "JP", "JP04_Tier1_4Worlds_Female.mp4")),
    ("KR", os.path.join(VOICED_ROOT, "KR", "KR04_Tier1_4Worlds_Female.mp4")),
    ("TW", os.path.join(VOICED_ROOT, "TW", "TW04_Tier1_4Worlds_Female.mp4")),
]

W, H = 1080, 1920
FPS = 30
FRAME_BYTES = W * H * 3

SPLICE_START = 654   # 21.80s
SPLICE_END = 796     # 26.53s (exclusive)
ERASE_START = 657    # 21.90s
ERASE_END = 786      # 26.20s (exclusive) — never touch KOI FLOW logo frames!
SCALES = (0.92, 0.94, 0.96, 0.98, 1.00, 1.02, 1.04, 1.06, 1.08)
NCC_THRESHOLD = 0.68
DIAG_FRAMES = {659, 661, 666, 720, 784}


def rgb_to_gray64(rgb: np.ndarray) -> np.ndarray:
    return (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]).astype(np.float64)


def prepare_scaled_templates(tpl_gray: np.ndarray):
    prepared = []
    th0, tw0 = tpl_gray.shape
    for s in SCALES:
        nh = max(8, int(round(th0 * s)))
        nw = max(8, int(round(tw0 * s)))
        pil_t = Image.fromarray(np.clip(tpl_gray, 0, 255).astype(np.uint8), mode="L")
        arr = np.asarray(pil_t.resize((nw, nh), Image.Resampling.BILINEAR), dtype=np.float64)
        zm = arr - float(arr.mean())
        energy = float(np.sum(zm * zm))
        if energy < 1.0:
            continue
        prepared.append((s, nh, nw, np.ascontiguousarray(zm[::-1, ::-1]), energy))
    return prepared


def find_best_match(band_gray: np.ndarray, scaled_templates):
    """Exact float64 zero-mean NCC with variance guard against flat white/cream patches."""
    bh, bw = band_gray.shape
    best_ncc = -1.0
    best_x = 0
    best_y = 0
    best_s = 1.0
    band_sq = band_gray * band_gray

    for s, th, tw, zm_flip, tpl_energy in scaled_templates:
        if th > bh or tw > bw:
            continue
        num = signal.fftconvolve(band_gray, zm_flip, mode="valid")
        ones = np.ones((th, tw), dtype=np.float64)
        sum_b = signal.fftconvolve(band_gray, ones, mode="valid")
        sum_b2 = signal.fftconvolve(band_sq, ones, mode="valid")
        var_b = sum_b2 - (sum_b * sum_b) / float(th * tw)
        valid = var_b >= (0.15 * tpl_energy)
        denom = np.sqrt(np.maximum(var_b, 1e-9) * tpl_energy)
        ncc = np.where(valid, num / denom, -1.0)
        flat_idx = int(np.argmax(ncc))
        score = float(ncc.flat[flat_idx])
        if score > best_ncc:
            best_ncc = score
            by, bx = divmod(flat_idx, ncc.shape[1])
            best_x = bx
            best_y = by
            best_s = s
    return best_ncc, best_x, best_y, best_s


def erase_box_seamless(frame_rgb: np.ndarray, x0: int, y0: int, x1: int, y1: int) -> bool:
    x0 = max(0, min(W, int(x0)))
    x1 = max(0, min(W, int(x1)))
    y0 = max(0, min(H, int(y0)))
    y1 = max(0, min(H, int(y1)))
    if x1 <= x0 + 2 or y1 <= y0 + 2:
        return False

    samples = []
    ay0, ay1 = max(0, y0 - 10), max(0, y0 - 2)
    if ay1 > ay0:
        samples.append(frame_rgb[ay0:ay1, x0:x1].reshape(-1, 3))
    by0, by1 = min(H, y1 + 2), min(H, y1 + 8)
    if by1 > by0:
        samples.append(frame_rgb[by0:by1, x0:x1].reshape(-1, 3))
    if x1 + 12 < W:
        rx0, rx1 = min(W, x1 + 4), min(W, x1 + 28)
        if rx1 > rx0:
            samples.append(frame_rgb[y0:y1, rx0:rx1].reshape(-1, 3))

    if not samples:
        return False
    border_px = np.concatenate(samples, axis=0)
    fill_rgb = np.median(border_px, axis=0).astype(np.float32)

    bh = y1 - y0
    bw = x1 - x0
    wy = np.ones(bh, dtype=np.float32)
    wx = np.ones(bw, dtype=np.float32)
    if bh >= 4:
        wy[0], wy[1], wy[-2], wy[-1] = 0.33, 0.67, 0.67, 0.33
    if bw >= 4:
        wx[0], wx[1], wx[-2], wx[-1] = 0.33, 0.67, 0.67, 0.33
    mask = (wy[:, None] * wx[None, :])[..., None]

    roi = frame_rgb[y0:y1, x0:x1].astype(np.float32)
    frame_rgb[y0:y1, x0:x1] = np.clip(roi * (1.0 - mask) + fill_rgb[None, None, :] * mask, 0, 255).astype(np.uint8)
    return True


def build_clean_base_frames():
    """Decode base_fi = fi - 1 for fi in [SPLICE_START..SPLICE_END-1] and erase '_VN' once."""
    t0 = time.time()
    base_start = SPLICE_START - 1  # 653
    base_end = SPLICE_END - 1      # 795 (exclusive)
    print(f"Decoding untouched base master frames {base_start}..{base_end - 1} from {BASE_SRC} ...", flush=True)

    dec_cmd = [
        FFMPEG, "-hide_banner", "-loglevel", "error",
        "-i", BASE_SRC, "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
    ]
    dec = subprocess.Popen(dec_cmd, stdout=subprocess.PIPE)
    assert dec.stdout is not None
    clean_base = {}
    bfi = 0
    try:
        while bfi < base_end:
            raw = dec.stdout.read(FRAME_BYTES)
            if len(raw) < FRAME_BYTES:
                break
            if bfi >= base_start:
                fi = bfi + 1  # exact aligned target video frame index
                clean_base[fi] = np.frombuffer(raw, dtype=np.uint8).reshape((H, W, 3)).copy()
            bfi += 1
    finally:
        dec.stdout.close()
        dec.kill()
        dec.wait()

    if 720 not in clean_base:
        raise RuntimeError(f"Failed to decode frame 720 (got {len(clean_base)} base frames)")

    # Extract anchor 'Sperush' templates from clean frame 720 (t=24.00s)
    g720 = rgb_to_gray64(clean_base[720])
    top_tpls = prepare_scaled_templates(g720[368:422, 345:523].copy())   # 178x54
    bot_tpls = prepare_scaled_templates(g720[693:740, 125:284].copy())   # 159x47
    print(f"Decoded {len(clean_base)} base frames in {time.time()-t0:.1f}s | Running float64 NCC tracking ...", flush=True)

    t1 = time.time()
    top_hits = []
    bot_hits = []
    for fi in range(ERASE_START, ERASE_END):
        frame = clean_base[fi]
        gray = rgb_to_gray64(frame)

        ncc_t, bx_t, by_t, s_t = find_best_match(gray[310:470, :], top_tpls)
        ax_t, ay_t = bx_t, by_t + 310
        if ncc_t >= NCC_THRESHOLD:
            if erase_box_seamless(
                frame,
                round(ax_t + 178 * s_t),
                round(ay_t - 4 * s_t),
                round(ax_t + 282 * s_t),
                round(ay_t + 55 * s_t),
            ):
                top_hits.append((fi, ncc_t, s_t))

        ncc_b, bx_b, by_b, s_b = find_best_match(gray[635:795, :], bot_tpls)
        ax_b, ay_b = bx_b, by_b + 635
        if ncc_b >= NCC_THRESHOLD:
            if erase_box_seamless(
                frame,
                round(ax_b + 159 * s_b),
                round(ay_b - 5 * s_b),
                round(ax_b + 252 * s_b),
                round(ay_b + 49 * s_b),
            ):
                bot_hits.append((fi, ncc_b, s_b))

        if fi in DIAG_FRAMES:
            print(
                f"  [DIAG fi={fi} t={fi/FPS:.2f}s] TOP=(ax={ax_t}, ay={ay_t}, s={s_t:.2f}, ncc={ncc_t:.3f}) | "
                f"BOT=(ax={ax_b}, ay={ay_b}, s={s_b:.2f}, ncc={ncc_b:.3f})",
                flush=True,
            )

    def fmt_hits(hits):
        if not hits:
            return "0 hits"
        fis = [h[0] for h in hits]
        min_ncc = min(h[1] for h in hits)
        return f"{len(hits)} frames ({fis[0]}..{fis[-1]} / {fis[0]/FPS:.2f}s..{fis[-1]/FPS:.2f}s, minNCC={min_ncc:.3f})"

    print(
        f"Tracking & erasing done in {time.time()-t1:.1f}s | TOP: {fmt_hits(top_hits)} | BOT: {fmt_hits(bot_hits)}",
        flush=True,
    )
    return clean_base


def splice_video(market: str, src_path: str, clean_base: dict):
    t0 = time.time()
    tmp_path = src_path + ".tmp_clean.mp4"
    print(f"\n[{market}] Splicing clean y=0..1500 into {src_path} ...", flush=True)

    dec_cmd = [
        FFMPEG, "-hide_banner", "-loglevel", "error",
        "-i", src_path, "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
    ]
    enc_cmd = [
        FFMPEG, "-y", "-hide_banner", "-loglevel", "warning",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
        "-i", src_path,
        "-map", "0:v:0", "-map", "1:a:0",
        "-c:v", "libx264", "-crf", "17", "-preset", "medium", "-pix_fmt", "yuv420p",
        "-c:a", "copy",
        "-movflags", "+faststart",
        tmp_path,
    ]

    dec = subprocess.Popen(dec_cmd, stdout=subprocess.PIPE)
    enc = subprocess.Popen(enc_cmd, stdin=subprocess.PIPE)
    assert dec.stdout is not None and enc.stdin is not None

    fi = 0
    spliced = 0
    try:
        while True:
            raw = dec.stdout.read(FRAME_BYTES)
            if len(raw) < FRAME_BYTES:
                break
            if fi in clean_base:
                frame = np.frombuffer(raw, dtype=np.uint8).reshape((H, W, 3)).copy()
                frame[:1500, :] = clean_base[fi][:1500, :]
                enc.stdin.write(frame.tobytes())
                spliced += 1
            else:
                enc.stdin.write(raw)
            fi += 1
    finally:
        dec.stdout.close()
        enc.stdin.close()
        d_ret = dec.wait()
        e_ret = enc.wait()

    if d_ret != 0 or e_ret != 0:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)
        raise RuntimeError(f"[{market}] FFmpeg error dec={d_ret} enc={e_ret}")

    new_size = os.path.getsize(tmp_path)
    if new_size < 10_000_000:
        os.remove(tmp_path)
        raise RuntimeError(f"[{market}] Suspiciously small output: {new_size} bytes")

    os.replace(tmp_path, src_path)
    print(f"[{market}] DONE {fi} frames ({spliced} spliced) in {time.time()-t0:.1f}s | {new_size/(1024*1024):.2f} MB", flush=True)


def erase_box_horiz_lerp(frame_rgb: np.ndarray, x0: int = 523, x1: int = 625, y0: int = 390, y1: int = 433) -> None:
    """Per-row horizontal linear interpolation between clean 6px left/right strips with 2px feather."""
    left = np.median(frame_rgb[y0:y1, x0 - 6:x0].astype(np.float32), axis=1, keepdims=True)   # (bh, 1, 3)
    right = np.median(frame_rgb[y0:y1, x1:x1 + 6].astype(np.float32), axis=1, keepdims=True)  # (bh, 1, 3)
    bw = x1 - x0
    bh = y1 - y0
    t = np.linspace(0.0, 1.0, bw, dtype=np.float32)[None, :, None]
    fill = left * (1.0 - t) + right * t

    wy = np.ones(bh, dtype=np.float32)
    wx = np.ones(bw, dtype=np.float32)
    if bh >= 4:
        wy[0], wy[1], wy[-2], wy[-1] = 0.33, 0.67, 0.67, 0.33
    if bw >= 4:
        wx[0], wx[1], wx[-2], wx[-1] = 0.33, 0.67, 0.67, 0.33
    mask = (wy[:, None] * wx[None, :])[..., None]

    roi = frame_rgb[y0:y1, x0:x1].astype(np.float32)
    frame_rgb[y0:y1, x0:x1] = np.clip(roi * (1.0 - mask) + fill * mask, 0, 255).astype(np.uint8)


def main():
    import sys
    only_786 = "--only-786" in sys.argv
    if only_786:
        for market, path in TARGETS:
            t0 = time.time()
            tmp_path = path + ".tmp_786.mp4"
            dec = subprocess.Popen(
                [FFMPEG, "-hide_banner", "-loglevel", "error", "-i", path, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                stdout=subprocess.PIPE,
            )
            enc = subprocess.Popen(
                [
                    FFMPEG, "-y", "-hide_banner", "-loglevel", "warning",
                    "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                    "-i", path, "-map", "0:v:0", "-map", "1:a:0",
                    "-c:v", "libx264", "-crf", "17", "-preset", "medium", "-pix_fmt", "yuv420p",
                    "-c:a", "copy", "-movflags", "+faststart", tmp_path,
                ],
                stdin=subprocess.PIPE,
            )
            assert dec.stdout is not None and enc.stdin is not None
            fi = 0
            try:
                while True:
                    raw = dec.stdout.read(FRAME_BYTES)
                    if len(raw) < FRAME_BYTES:
                        break
                    if fi == 786:
                        frame = np.frombuffer(raw, dtype=np.uint8).reshape((H, W, 3)).copy()
                        erase_box_horiz_lerp(frame, 523, 625, 390, 433)
                        enc.stdin.write(frame.tobytes())
                    else:
                        enc.stdin.write(raw)
                    fi += 1
            finally:
                dec.stdout.close()
                enc.stdin.close()
                d_ret = dec.wait()
                e_ret = enc.wait()
            if d_ret != 0 or e_ret != 0 or os.path.getsize(tmp_path) < 10_000_000:
                if os.path.exists(tmp_path):
                    os.remove(tmp_path)
                raise RuntimeError(f"[{market}] fi=786 patch failed dec={d_ret} enc={e_ret}")
            os.replace(tmp_path, path)
            print(f"[{market}] Patched fi=786 in {time.time()-t0:.1f}s | {os.path.getsize(path)/(1024*1024):.2f} MB", flush=True)
        us_path = TARGETS[0][1]
        if os.path.exists(UPLOAD_COPY):
            shutil.copy2(us_path, UPLOAD_COPY)
            print(f"[copy] Updated upload copy: {UPLOAD_COPY} ({os.path.getsize(UPLOAD_COPY)/(1024*1024):.2f} MB)", flush=True)
        print("ALL_786_PATCHED", flush=True)
        return

    if not os.path.exists(BASE_SRC):
        raise FileNotFoundError(BASE_SRC)
    clean_base = build_clean_base_frames()
    if 786 in clean_base:
        erase_box_horiz_lerp(clean_base[786], 523, 625, 390, 433)

    for market, path in TARGETS:
        if not os.path.exists(path):
            raise FileNotFoundError(path)
        splice_video(market, path, clean_base)

    us_path = TARGETS[0][1]
    if os.path.exists(UPLOAD_COPY):
        shutil.copy2(us_path, UPLOAD_COPY)
        print(f"[copy] Updated upload copy: {UPLOAD_COPY} ({os.path.getsize(UPLOAD_COPY)/(1024*1024):.2f} MB)", flush=True)

    print("ALL_TIER1_VN_FIXED", flush=True)


if __name__ == "__main__":
    main()
