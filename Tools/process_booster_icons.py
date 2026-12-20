import math
from collections import deque
import numpy as np
from PIL import Image

OUT_V4_DIR = r"D:\ProjectLearn3D\Carp_Flow\Assets\CarpFlow\Art\UI_V4\Boosters"
OUT_LEGACY_DIR = r"D:\ProjectLearn3D\Carp_Flow\Assets\CarpFlow\Art\UI"
PREVIEW_PATH = r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792\boosters_cartoon_preview.png"

# Configure raw generated file paths here
ITEMS = [
    (
        "ascend",
        r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792\raw_ascend_1797760016246.jpg",
        OUT_V4_DIR + r"\v4_booster_art_ascend.png",
        OUT_LEGACY_DIR + r"\booster_1.png",
        OUT_V4_DIR + r"\v4_booster_face_blue.png",
    ),
    (
        "rainbow",
        r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792\raw_rainbow_1797760065314.jpg",
        OUT_V4_DIR + r"\v4_booster_art_rainbow.png",
        OUT_LEGACY_DIR + r"\booster_2.png",
        OUT_V4_DIR + r"\v4_booster_face_purple.png",
    ),
    (
        "shuffle",
        r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792\raw_shuffle_v2_1797759959136.jpg",
        OUT_V4_DIR + r"\v4_booster_art_shuffle.png",
        OUT_LEGACY_DIR + r"\booster_3.png",
        OUT_V4_DIR + r"\v4_booster_face_green.png",
    ),
]


def remove_connected_white_bg(img_rgb, bg_min_val=234, bg_max_chroma=26, soft_min_val=190):
    """
    Border-connected flood-fill background removal from pure white background:
    - Preserves interior white eye highlights / glossy shines enclosed inside dark outlines.
    - Feathers 1-2px AA boundary and decontaminates white fringing (zero halo on dark/colored buttons).
    - Also fills small enclosed white pockets BETWEEN disconnected objects? Wait: NO, we only want outer bg
      plus any pure-white holes enclosed between fish/arrows/ribbon ONLY if flagged carefully.
    """
    arr = np.asarray(img_rgb, dtype=np.float32)
    h, w, _ = arr.shape
    cmax = arr.max(axis=2)
    cmin = arr.min(axis=2)
    chroma = cmax - cmin

    # Candidate background pixels (near pure white, low saturation)
    is_bg_cand = (cmin >= bg_min_val) & (chroma <= bg_max_chroma)

    # Flood-fill from all 4 image borders
    bg = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_bg_cand[0, x]:
            bg[0, x] = True
            q.append((0, x))
        if is_bg_cand[h - 1, x]:
            bg[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(1, h - 1):
        if is_bg_cand[y, 0]:
            bg[y, 0] = True
            q.append((y, 0))
        if is_bg_cand[y, w - 1]:
            bg[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and not bg[cy - 1, cx] and is_bg_cand[cy - 1, cx]:
            bg[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and not bg[cy + 1, cx] and is_bg_cand[cy + 1, cx]:
            bg[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and not bg[cy, cx - 1] and is_bg_cand[cy, cx - 1]:
            bg[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and not bg[cy, cx + 1] and is_bg_cand[cy, cx + 1]:
            bg[cy, cx + 1] = True
            q.append((cy, cx + 1))

    return bg, arr


def cut_out_clean(img_rgb, remove_enclosed_bg_holes=False):
    bg, arr = remove_connected_white_bg(img_rgb)
    h, w, _ = arr.shape

    if remove_enclosed_bg_holes:
        # Remove large neutral white holes enclosed by loops (e.g. inside Shuffle arrow loop / Ascend ribbon loop)
        # that are NOT small eye highlights. Heuristic: neutral near-white connected component with area > 0.35% of image
        # and surrounded tightly by dark outline? We pass explicit seed or inspect carefully in preview!
        cmax = arr.max(axis=2)
        cmin = arr.min(axis=2)
        chroma = cmax - cmin
        white_cand = (cmin >= 242) & (chroma <= 14) & (~bg)
        visited = np.zeros((h, w), dtype=bool)
        min_hole_area = int(h * w * 0.0045)  # eye specular dots are way smaller than 0.45%
        for y in range(h):
            for x in range(w):
                if white_cand[y, x] and not visited[y, x]:
                    comp = []
                    q = deque([(y, x)])
                    visited[y, x] = True
                    while q:
                        cy, cx = q.popleft()
                        comp.append((cy, cx))
                        if cy > 0 and white_cand[cy - 1, cx] and not visited[cy - 1, cx]:
                            visited[cy - 1, cx] = True
                            q.append((cy - 1, cx))
                        if cy + 1 < h and white_cand[cy + 1, cx] and not visited[cy + 1, cx]:
                            visited[cy + 1, cx] = True
                            q.append((cy + 1, cx))
                        if cx > 0 and white_cand[cy, cx - 1] and not visited[cy, cx - 1]:
                            visited[cy, cx - 1] = True
                            q.append((cy, cx - 1))
                        if cx + 1 < w and white_cand[cy, cx + 1] and not visited[cy, cx + 1]:
                            visited[cy, cx + 1] = True
                            q.append((cy, cx + 1))
                    if len(comp) >= min_hole_area:
                        for cy, cx in comp:
                            bg[cy, cx] = True

    alpha = (~bg).astype(np.float32)

    # Dilate bg mask by 2 px to detect AA fringe pixels touching background
    bg_d1 = bg.copy()
    bg_d1[1:, :] |= bg[:-1, :]
    bg_d1[:-1, :] |= bg[1:, :]
    bg_d1[:, 1:] |= bg[:, :-1]
    bg_d1[:, :-1] |= bg[:, 1:]

    bg_d2 = bg_d1.copy()
    bg_d2[1:, :] |= bg_d1[:-1, :]
    bg_d2[:-1, :] |= bg_d1[1:, :]
    bg_d2[:, 1:] |= bg_d1[:, :-1]
    bg_d2[:, :-1] |= bg_d1[:, 1:]

    fringe = bg_d2 & (~bg)
    # Estimate soft alpha on fringe pixels using luminance + chroma distance from white
    lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
    chroma = arr.max(axis=2) - arr.min(axis=2)
    dist_from_white = np.maximum(255.0 - lum, chroma * 0.9)
    # Map distance from white [12..105] -> alpha [0..1]
    soft_a = np.clip((dist_from_white - 14.0) / 92.0, 0.0, 1.0)
    alpha[fringe] = np.minimum(alpha[fringe], soft_a[fringe])

    # Unpremultiply RGB against white background on semi-transparent fringe pixels (removes white halo!)
    out_rgb = arr.copy()
    semi = fringe & (alpha > 0.02) & (alpha < 0.995)
    for c in range(3):
        ch = out_rgb[:, :, c]
        ch[semi] = np.clip((ch[semi] - (1.0 - alpha[semi]) * 255.0) / np.maximum(alpha[semi], 0.12), 0.0, 255.0)
        out_rgb[:, :, c] = ch

    # Clear RGB of fully transparent pixels
    zero = alpha <= 0.01
    alpha[zero] = 0.0
    out_rgb[zero] = 0.0

    # Remove tiny stray specks (< 0.10% of image area)
    fg = alpha > 0.25
    visited = np.zeros((h, w), dtype=bool)
    min_speck = int(h * w * 0.0006)
    for y in range(h):
        for x in range(w):
            if fg[y, x] and not visited[y, x]:
                comp = []
                q = deque([(y, x)])
                visited[y, x] = True
                while q:
                    cy, cx = q.popleft()
                    comp.append((cy, cx))
                    for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                        if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                if len(comp) < min_speck:
                    for cy, cx in comp:
                        alpha[cy, cx] = 0.0
                        out_rgb[cy, cx] = 0.0

    rgba = np.dstack([
        np.round(out_rgb).astype(np.uint8),
        np.round(np.clip(alpha, 0.0, 1.0) * 255.0).astype(np.uint8),
    ])
    return Image.fromarray(rgba, mode="RGBA")


def crop_and_resize(img_rgba, max_dim=512, pad_ratio=0.04):
    a = np.asarray(img_rgba)[:, :, 3]
    ys, xs = np.where(a > 12)
    if len(xs) == 0:
        raise RuntimeError("Empty cutout after background removal!")
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    cw = x1 - x0
    ch = y1 - y0
    pad = int(round(max(cw, ch) * pad_ratio))
    crop = img_rgba.crop((x0, y0, x1, y1))

    padded = Image.new("RGBA", (cw + pad * 2, ch + pad * 2), (0, 0, 0, 0))
    padded.paste(crop, (pad, pad))

    pw, ph = padded.size
    scale = max_dim / max(pw, ph)
    nw = max(1, int(round(pw * scale)))
    nh = max(1, int(round(ph * scale)))
    return padded.resize((nw, nh), Image.Resampling.LANCZOS)


def main():
    shell = Image.open(OUT_V4_DIR + r"\v4_booster_shell.png").convert("RGBA")
    processed = []

    for name, src_path, v4_out, legacy_out, face_path in ITEMS:
        raw = Image.open(src_path).convert("RGB")
        # Enable enclosed white hole cleanup for looped icons (ascend ribbon loop, shuffle arrow loop)
        clean_holes = name in ("ascend", "shuffle")
        cutout = cut_out_clean(raw, remove_enclosed_bg_holes=clean_holes)
        final = crop_and_resize(cutout, max_dim=512, pad_ratio=0.04)
        final.save(v4_out, optimize=True)
        final.save(legacy_out, optimize=True)
        print(f"[{name}] saved {final.size} -> {v4_out} & {legacy_out}")
        processed.append((name, final, Image.open(face_path).convert("RGBA")))

    # Build verification composite on real V4 booster button shells & faces
    btn_w, btn_h = 260, 270
    gap = 40
    margin = 40
    cw = margin * 2 + btn_w * 3 + gap * 2
    ch = margin * 2 + btn_h + 70
    canvas = Image.new("RGBA", (cw, ch), (20, 42, 68, 255))

    # Draw subtle light/dark check bands at bottom for halo inspection
    for i, (name, icon_img, face_img) in enumerate(processed):
        bx = margin + i * (btn_w + gap)
        by = margin

        # Shell scaled like HUD (178 x 182.4)
        s_img = shell.resize((248, 254), Image.Resampling.LANCZOS)
        canvas.alpha_composite(s_img, (bx + (btn_w - s_img.width) // 2, by + 10))

        # Face scaled like HUD (147.6 x 145.4, offset +12 upward)
        f_img = face_img.resize((206, 203), Image.Resampling.LANCZOS)
        fx = bx + (btn_w - f_img.width) // 2
        fy = by + 18
        canvas.alpha_composite(f_img, (fx, fy))

        # Art fitted with preserveAspect into 176x170 box centered on face
        iw, ih = icon_img.size
        box_w, box_h = 178, 172
        sc = min(box_w / iw, box_h / ih)
        nw, nh = int(round(iw * sc)), int(round(ih * sc))
        a_img = icon_img.resize((nw, nh), Image.Resampling.LANCZOS)
        ax = fx + (f_img.width - nw) // 2
        ay = fy + (f_img.height - nh) // 2 - 2
        canvas.alpha_composite(a_img, (ax, ay))

    canvas.convert("RGB").save(PREVIEW_PATH)
    print(f"Saved preview -> {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
