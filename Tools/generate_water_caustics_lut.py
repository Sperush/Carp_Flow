import math
import numpy as np
from PIL import Image

NOISE_LUT_PATH = r"D:\ProjectLearn3D\Carp_Flow\Assets\CarpFlow\Shaders\Water2D\Water2D_NoiseLut.png"
ZEN_LUT_PATH = r"D:\ProjectLearn3D\Carp_Flow\Assets\CarpFlow\Shaders\ZenWater_CausticsLut.png"
PREVIEW_PATH = r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792\caustics_preview.png"


def curl_warp_periodic(u, v, period, seed):
    """
    Divergence-free (area-preserving) periodic 2-octave curl warp in [0, period)^2.
    (wx, wy) = (dpsi/dy, -dpsi/dx) using integer harmonics of 2*pi/period so it tiles seamlessly.
    """
    rng = np.random.default_rng(seed)
    two_pi_over_p = 2.0 * math.pi / period

    # Octaves: (kx, ky, amp_in_cell_units)
    harmonics = [
        (1, 0, 0.145),
        (0, 1, 0.145),
        (1, 1, 0.105),
        (1, -1, 0.105),
        (2, 1, 0.042),
        (-1, 2, 0.042),
        (2, -2, 0.030),
        (3, 1, 0.018),
        (-1, 3, 0.018),
    ]

    wx = np.zeros_like(u, dtype=np.float64)
    wy = np.zeros_like(v, dtype=np.float64)

    for kx, ky, amp in harmonics:
        phase = rng.uniform(0.0, 2.0 * math.pi)
        freq = math.hypot(kx, ky) * two_pi_over_p
        # Normalize streamfunction amplitude so displacement peak matches `amp`
        a = amp / max(freq, 1e-6)
        arg = two_pi_over_p * (kx * u + ky * v) + phase
        cos_arg = np.cos(arg)
        wx += a * (ky * two_pi_over_p) * cos_arg
        wy -= a * (kx * two_pi_over_p) * cos_arg

    return (u + wx) % period, (v + wy) % period


def toroidal_voronoi_f1_f2(size, period, seed, warp_seed, jitter=0.38):
    """
    Compute periodic F1 and F2 Euclidean distances on a curl-warped Voronoi grid.
    """
    rng = np.random.default_rng(seed)
    pts = np.zeros((period, period, 2), dtype=np.float64)
    for cy in range(period):
        for cx in range(period):
            pts[cy, cx, 0] = cx + 0.5 + rng.uniform(-jitter, jitter)
            pts[cy, cx, 1] = cy + 0.5 + rng.uniform(-jitter, jitter)

    pts_flat = pts.reshape(-1, 2)  # (period*period, 2)

    coords = (np.arange(size, dtype=np.float64) + 0.5) * (period / size)
    uu, vv = np.meshgrid(coords, coords)
    wu, wv = curl_warp_periodic(uu, vv, period, warp_seed)

    # Vectorized distances to all period*period points (16 points for P=4 -> tiny memory)
    f1 = np.full((size, size), 1e9, dtype=np.float64)
    f2 = np.full((size, size), 1e9, dtype=np.float64)
    half_p = period * 0.5

    for px, py in pts_flat:
        dx = wu - px
        dy = wv - py
        dx = (dx + half_p) % period - half_p
        dy = (dy + half_p) % period - half_p
        d = np.sqrt(dx * dx + dy * dy)

        closer_than_f1 = d < f1
        f2 = np.where(closer_than_f1, f1, np.minimum(f2, d))
        f1 = np.where(closer_than_f1, d, f1)

    return f1, f2


def pct_report(name, arr):
    qs = [5, 15, 50, 85, 95]
    vals = [int(np.percentile(arr, q)) for q in qs]
    print(f"{name}: p5={vals[0]} p15={vals[1]} p50={vals[2]} p85={vals[3]} p95={vals[4]} min={int(arr.min())} max={int(arr.max())}")


def render_water2d_layer(r_channel, scale, shift_x, shift_y, thickness=0.025):
    """Simulate Water2D_Mobile.shader 1-layer caustic line extraction on a 256x256 tile."""
    h, w = r_channel.shape
    ys, xs = np.meshgrid(np.arange(h), np.arange(w), indexing="ij")
    sx = (xs * scale / w + shift_x) % 1.0
    sy = (ys * scale / h + shift_y) % 1.0
    ix = (sx * w).astype(np.int32) % w
    iy = (sy * h).astype(np.int32) % h
    d = (r_channel[iy, ix].astype(np.float64) / 255.0) * 0.25
    th = max(thickness, 1e-4)
    return np.clip((th - d) / (th * 0.8), 0.0, 1.0)


def render_zen_layer(ch, scale, shift_x, shift_y, edge_lo=0.11, thickness=0.64):
    h, w = ch.shape
    ys, xs = np.meshgrid(np.arange(h), np.arange(w), indexing="ij")
    sx = (xs * scale / w + shift_x) % 1.0
    sy = (ys * scale / h + shift_y) % 1.0
    ix = (sx * w).astype(np.int32) % w
    iy = (sy * h).astype(np.int32) % h
    d = ch[iy, ix].astype(np.float64) / 255.0
    return np.clip((d - edge_lo) / max(0.02, thickness - edge_lo), 0.0, 1.0)


def apply_analytic_warp(xs, ys, w, h, scale, dist_strength=0.102, dist_scale=9.3):
    bp_x = xs / w
    bp_y = ys / h
    wx = bp_x * (dist_scale * 0.55)
    wy = bp_y * (dist_scale * 0.55)
    p1x = wx + wy * 0.42
    p1y = wy - wx * 0.38
    p2x = wx * 0.72 - wy * 0.85
    p2y = wy * 0.80 + wx * 0.65
    amt = min(max(dist_strength, 0.0), 0.5) * 0.14
    off1x = (np.sin(p1y) * 0.72 + np.sin(p2x) * 0.42) * amt
    off1y = (np.cos(p1x) * 0.72 + np.sin(p2y) * 0.42) * amt
    off2x = (-np.sin(p2y) * 0.68 + np.cos(p1y) * 0.45) * (amt * 1.25)
    off2y = (np.sin(p2x) * 0.68 - np.cos(p1x) * 0.45) * (amt * 1.25)
    return off1x, off1y, off2x, off2y


def sample_bilinear_wrap(arr, u, v):
    h, w = arr.shape
    fx = (u % 1.0) * w - 0.5
    fy = (v % 1.0) * h - 0.5
    x0 = np.floor(fx).astype(np.int32)
    y0 = np.floor(fy).astype(np.int32)
    tx = fx - x0
    ty = fy - y0
    x1 = (x0 + 1) % w
    y1 = (y0 + 1) % h
    x0 = x0 % w
    y0 = y0 % h
    c00 = arr[y0, x0]
    c10 = arr[y0, x1]
    c01 = arr[y1, x0]
    c11 = arr[y1, x1]
    top = c00 + (c10 - c00) * tx
    bot = c01 + (c11 - c01) * tx
    return top + (bot - top) * ty


def make_water_rgb(caustic_mask):
    deep = np.array([0.16, 0.52, 0.65])
    shallow = np.array([0.36, 0.78, 0.84])
    ccol = np.array([0.92, 1.0, 0.98])
    h, w = caustic_mask.shape
    g = np.linspace(0.75, 0.25, h)[:, None]
    base = deep[None, None, :] * (1.0 - g[:, :, None]) + shallow[None, None, :] * g[:, :, None]
    m = np.clip(caustic_mask * 0.65, 0.0, 1.0)[:, :, None]
    out = base * (1.0 - m) + ccol[None, None, :] * m
    return np.clip(out * 255.0, 0, 255).astype(np.uint8)


def main():
    size = 256
    period = 4

    # --- Load originals before overwriting ---
    noise_orig = np.array(Image.open(NOISE_LUT_PATH).convert("RGBA"))
    zen_orig = np.array(Image.open(ZEN_LUT_PATH).convert("RGBA"))
    assert noise_orig.shape == (size, size, 4), f"Unexpected noise LUT shape: {noise_orig.shape}"
    assert zen_orig.shape == (size, size, 4), f"Unexpected zen LUT shape: {zen_orig.shape}"

    print("=== Original percentiles ===")
    pct_report("Water2D_NoiseLut.R (old)", noise_orig[:, :, 0])
    pct_report("ZenWater_CausticsLut.R (old)", zen_orig[:, :, 0])
    pct_report("ZenWater_CausticsLut.G (old)", zen_orig[:, :, 1])

    # --- 1. Water2D_NoiseLut.png (preserve G, B, A verbatim; replace R) ---
    _, _ = None, None
    f1_a, f2_a = toroidal_voronoi_f1_f2(size, period, seed=42, warp_seed=101, jitter=0.38)
    edge_dist = np.clip((f2_a - f1_a) / 0.40, 0.0, 1.0)
    new_noise_r = np.round(edge_dist * 255.0).astype(np.uint8)

    noise_new = noise_orig.copy()
    noise_new[:, :, 0] = new_noise_r
    Image.fromarray(noise_new, mode="RGBA").save(NOISE_LUT_PATH)

    # --- 2. ZenWater_CausticsLut.png (preserve B, A verbatim; replace R, G) ---
    f1_zr, _ = toroidal_voronoi_f1_f2(size, period, seed=77, warp_seed=202, jitter=0.38)
    f1_zg, _ = toroidal_voronoi_f1_f2(size, period, seed=133, warp_seed=303, jitter=0.38)

    # Match original ZenWater_CausticsLut percentile distribution (p5~6, p50~55, p85~120, p95~165)
    zen_r_f = np.clip(np.power(np.clip(f1_zr * 1.15, 0.0, 1.0), 2.10), 0.0, 1.0)
    zen_g_f = np.clip(np.power(np.clip(f1_zg * 1.15, 0.0, 1.0), 2.10), 0.0, 1.0)
    new_zen_r = np.round(zen_r_f * 255.0).astype(np.uint8)
    new_zen_g = np.round(zen_g_f * 255.0).astype(np.uint8)

    zen_new = zen_orig.copy()
    zen_new[:, :, 0] = new_zen_r
    zen_new[:, :, 1] = new_zen_g
    Image.fromarray(zen_new, mode="RGBA").save(ZEN_LUT_PATH)

    print("=== New percentiles ===")
    pct_report("Water2D_NoiseLut.R (new)", new_noise_r)
    pct_report("ZenWater_CausticsLut.R (new)", new_zen_r)
    pct_report("ZenWater_CausticsLut.G (new)", new_zen_g)

    # Verify G/B/A and B/A preserved identically
    assert np.array_equal(noise_new[:, :, 1:], noise_orig[:, :, 1:]), "Noise LUT G/B/A modified!"
    assert np.array_equal(zen_new[:, :, 2:], zen_orig[:, :, 2:]), "Zen LUT B/A modified!"

    # --- 3. Build 2x2 comparison preview (512x512 panels) ---
    ps = 384
    ys, xs = np.meshgrid(np.arange(ps, dtype=np.float64), np.arange(ps, dtype=np.float64), indexing="ij")
    u_base = xs / ps
    v_base = ys / ps

    # Water2D old (2 layers, no analytic bend)
    w_old_r = noise_orig[:, :, 0].astype(np.float64) / 255.0 * 0.25
    d1_o = sample_bilinear_wrap(w_old_r, u_base * 1.35, v_base * 1.35)
    d2_o = sample_bilinear_wrap(w_old_r, u_base * 1.35 * 1.7 + 0.35, v_base * 1.35 * 1.7 + 0.2)
    th = 0.025
    l1_o = np.clip((th - d1_o) / (th * 0.8), 0.0, 1.0)
    l2_o = np.clip((th * 0.7 - d2_o) / (th * 0.56), 0.0, 1.0) * 0.45
    c_old_w2d = np.clip(np.maximum(l1_o, l2_o), 0.0, 1.0)

    # Water2D new (curved LUT + analytic warp + intersection node boost)
    off1x, off1y, off2x, off2y = apply_analytic_warp(xs, ys, ps, ps, 1.35)
    w_new_r = new_noise_r.astype(np.float64) / 255.0 * 0.25
    d1_n = sample_bilinear_wrap(w_new_r, u_base * 1.35 + off1x, v_base * 1.35 + off1y)
    d2_n = sample_bilinear_wrap(w_new_r, u_base * 1.35 * 1.7 + 0.35 + off2x, v_base * 1.35 * 1.7 + 0.2 + off2y)
    l1_n = np.clip((th - d1_n) / (th * 0.8), 0.0, 1.0)
    l2_n = np.clip((th * 0.7 - d2_n) / (th * 0.56), 0.0, 1.0) * 0.45
    c_new_w2d = np.clip(np.maximum(l1_n, l2_n) + l1_n * l2_n * 0.45, 0.0, 1.0)

    # Zen old vs new (sparkle web blend)
    z_old_r = zen_orig[:, :, 0].astype(np.float64) / 255.0
    z_old_g = zen_orig[:, :, 1].astype(np.float64) / 255.0
    zc1_o = np.clip((sample_bilinear_wrap(z_old_r, u_base * 1.6, v_base * 1.6) - 0.11) / 0.53, 0.0, 1.0)
    zc2_o = np.clip((sample_bilinear_wrap(z_old_g, u_base * 1.81 + 0.2, v_base * 1.81 + 0.4) - 0.11) / 0.53, 0.0, 1.0)
    c_old_zen = np.clip(np.maximum(zc1_o, zc2_o * 0.75) * 0.65 + (zc1_o * zc2_o) * 0.9, 0.0, 1.0)

    z_new_r = new_zen_r.astype(np.float64) / 255.0
    z_new_g = new_zen_g.astype(np.float64) / 255.0
    zc1_n = np.clip((sample_bilinear_wrap(z_new_r, u_base * 1.6 + off1x * 1.3, v_base * 1.6 + off1y * 1.3) - 0.11) / 0.53, 0.0, 1.0)
    zc2_n = np.clip((sample_bilinear_wrap(z_new_g, u_base * 1.81 + 0.2 + off2x * 1.3, v_base * 1.81 + 0.4 + off2y * 1.3) - 0.11) / 0.53, 0.0, 1.0)
    c_new_zen = np.clip(np.maximum(zc1_n, zc2_n * 0.75) * 0.65 + (zc1_n * zc2_n) * 0.9, 0.0, 1.0)

    # Assemble 2x2 grid with thin white divider
    pad = 6
    canvas = np.full((ps * 2 + pad, ps * 2 + pad, 3), 245, dtype=np.uint8)
    canvas[:ps, :ps] = make_water_rgb(c_old_w2d)
    canvas[:ps, ps + pad:] = make_water_rgb(c_new_w2d)
    canvas[ps + pad:, :ps] = make_water_rgb(c_old_zen)
    canvas[ps + pad:, ps + pad:] = make_water_rgb(c_new_zen)
    Image.fromarray(canvas, mode="RGB").save(PREVIEW_PATH)
    print(f"Saved preview to {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
