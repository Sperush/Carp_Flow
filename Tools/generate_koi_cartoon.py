"""
Generate a cute cartoon 3D Kohaku Koi fish model with skeletal rig and 3 animations:
  - idle (60 frames, 30 fps, 2.0s loop)
  - swim (30 frames, 30 fps, 1.0s loop)
  - jumb (45 frames, 30 fps, 1.5s one-shot leap)

Exports:
  - Assets/CarpFlow/Models/KoiCartoon/KoiCartoon_Albedo.png
  - Assets/CarpFlow/Models/KoiCartoon/KoiCartoon.fbx
  - Assets/CarpFlow/Models/KoiCartoon/KoiCartoon.blend
Preview renders:
  - <ARTIFACT_DIR>/koi_turntable.png (2x2 multi-angle sheet)
  - <ARTIFACT_DIR>/koi_animations.png (2x3 animation pose sheet)

Run headless:
  blender --background --python Tools/generate_koi_cartoon.py
"""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler
import numpy as np

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
PROJECT_ROOT = r"D:\ProjectLearn3D\Carp_Flow"
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "CarpFlow", "Models", "KoiCartoon")
ARTIFACT_DIR = r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792"

TEX_PATH = os.path.join(OUT_DIR, "KoiCartoon_Albedo.png")
FBX_PATH = os.path.join(OUT_DIR, "KoiCartoon.fbx")
BLEND_PATH = os.path.join(PROJECT_ROOT, "Tools", "KoiCartoon.blend")
TURNTABLE_PATH = os.path.join(ARTIFACT_DIR, "koi_turntable.png")
ANIM_SHEET_PATH = os.path.join(ARTIFACT_DIR, "koi_animations.png")
TMP_RENDER_DIR = os.path.join(ARTIFACT_DIR, "scratch", "koi_renders")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)
os.makedirs(TMP_RENDER_DIR, exist_ok=True)

# ---------------------------------------------------------------------------
# UV Region Layout (non-overlapping in [0, 1]^2)
# ---------------------------------------------------------------------------
UV_BODY = (0.02, 0.56, 0.18, 0.98)       # U: nose->peduncle, V: belly->+X->dorsal->-X->belly
UV_DORSAL = (0.02, 0.34, 0.02, 0.15)     # U: front->back, V: root->tip
UV_SMALL_FIN = (0.36, 0.56, 0.02, 0.15)  # pelvic + anal fins: U: span, V: root->tip
UV_TAIL = (0.60, 0.98, 0.02, 0.42)       # U: root->tip, V: bottom lobe->top lobe
UV_BARBEL = (0.60, 0.78, 0.46, 0.58)     # U: root->tip, V: around
UV_PEC = (0.80, 0.98, 0.44, 0.60)        # U: root->tip, V: span
UV_EYE = (0.60, 0.98, 0.62, 0.98)        # Eye front hemisphere disc

# ---------------------------------------------------------------------------
# Body Parameterization (nose = -Y, tail = +Y, dorsal = +Z, right = +X)
# ---------------------------------------------------------------------------
Y_NOSE = -0.78
Y_PEDUNCLE = 0.42
BODY_LEN = Y_PEDUNCLE - Y_NOSE  # 1.20 m


def smoothstep(edge0, edge1, x):
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0 + 1e-8)))
    return t * t * (3.0 - 2.0 * t)


def body_profile(u):
    """Return (y, rx, rz_top, rz_bot, z_off) for normalized axial u in [0, 1].
    Adorable chubby dumpling-teardrop koi silhouette with blunt rounded snout
    and smooth continuous taper to a sleek caudal peduncle.
    """
    u = max(0.0, min(1.0, u))
    y = Y_NOSE + BODY_LEN * u

    # Blunt rounded front (u^0.32 gives cute pillowy koi head, never pointy!)
    front = math.pow(max(u, 0.0), 0.32)
    # Smooth continuous graceful taper to the rear tail peduncle
    back = math.pow(max(1.0 - 0.88 * u, 0.0), 1.45)
    base_env = front * back * 1.50

    # Chubby plump shoulders & rounded cheeks peaking around u=0.22..0.34
    belly_bulge = math.exp(-((u - 0.28) / 0.24) ** 2) * 0.068
    cheek_bulge = math.exp(-((u - 0.19) / 0.16) ** 2) * 0.038

    # Smooth peduncle minimum ONLY right at the tail junction (no flat sausage tube!)
    ped_x = 0.026 * smoothstep(0.70, 1.0, u)
    ped_z = 0.068 * smoothstep(0.68, 1.0, u)

    cap = math.sin(min(u / 0.09, 1.0) * math.pi * 0.5) if u < 0.09 else 1.0
    # Gradually flatten laterally toward rear for authentic sleek koi proportions
    rear_slim = 1.0 - 0.42 * smoothstep(0.42, 1.0, u)
    rx = max(0.018, (0.215 * base_env + cheek_bulge + belly_bulge * 0.65) * cap * rear_slim + ped_x)
    rz_top = max(0.020, (0.235 * base_env + belly_bulge * 0.72 + cheek_bulge * 0.45) * cap + ped_z * 0.90)
    rz_bot = max(0.018, (0.210 * base_env + belly_bulge * 0.82 + cheek_bulge * 0.40) * cap + ped_z * 0.82)

    # Gentle cute arching spine: head rounded level, plump back gently arched
    z_off = 0.026 * math.sin(u * math.pi) - 0.018 * (1.0 - smoothstep(0.0, 0.26, u))
    return y, rx, rz_top, rz_bot, z_off


def body_point(u, v_frac):
    """
    Evaluate 3D point on the koi body.
    v_frac in [0, 1]:
      0.00 / 1.00 = belly midline (-Z)
      0.25        = right flank (+X)
      0.50        = dorsal midline (+Z)
      0.75        = left flank (-X)
    """
    y, rx, rz_top, rz_bot, z_off = body_profile(u)
    angle = v_frac * 2.0 * math.pi
    sx = math.sin(angle)
    cz = -math.cos(angle)  # -1 at belly (v=0), +1 at dorsal (v=0.5)

    # Slight soft rounded-box plumpness on cheeks/flanks
    x = rx * math.copysign(math.pow(abs(sx), 0.94), sx)
    rz = rz_top if cz >= 0.0 else rz_bot
    z = z_off + rz * math.copysign(math.pow(abs(cz), 0.92), cz)

    # Subtle cute little smile/pout indentation on lower front snout
    if u < 0.105:
        mouth_u = math.exp(-((u - 0.032) / 0.028) ** 2)
        # Centered around belly-front (v near 0 or 1), curving slightly up at corners
        d_belly = min(v_frac, 1.0 - v_frac)
        corner_lift = 0.018 * (d_belly / 0.16) ** 2 if d_belly < 0.16 else 0.0
        mouth_v = math.exp(-((d_belly) / 0.115) ** 2)
        # Indent mouth seam slightly inward & raise corners into a tiny happy smile
        indent = 0.022 * mouth_u * mouth_v
        y += indent * 1.15
        z += corner_lift * mouth_u - indent * 0.25
        # Soft lower pout lip bulge just below mouth
        lip_u = math.exp(-((u - 0.056) / 0.020) ** 2)
        z -= 0.010 * lip_u * math.exp(-((d_belly) / 0.09) ** 2)

    return Vector((x, y, z))


# Eye anchor parameters (computed from body surface so eyes always seat cleanly)
EYE_U = 0.185
EYE_V_RIGHT = 0.312   # plump upper-right cheek (not too high on top of head)
EYE_V_LEFT = 1.0 - EYE_V_RIGHT  # 0.688 upper-left cheek


# ---------------------------------------------------------------------------
# Tiny 5x7 Bitmap Font for Preview Contact Sheet Labels
# ---------------------------------------------------------------------------
FONT_5X7 = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01110", "10001", "10000", "10000", "10000", "10001", "01110"],
    "D": ["11100", "10010", "10001", "10001", "10001", "10010", "11100"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01110", "10001", "10000", "10111", "10001", "10001", "01110"],
    "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
    "J": ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "Q": ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    "6": ["01110", "10000", "11110", "10001", "10001", "10001", "01110"],
    "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    "9": ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    "/": ["00001", "00010", "00010", "00100", "01000", "01000", "10000"],
    ":": ["00000", "00100", "00100", "00000", "00100", "00100", "00000"],
    "(": ["00010", "00100", "01000", "01000", "01000", "00100", "00010"],
    ")": ["01000", "00100", "00010", "00010", "00010", "00100", "01000"],
    " ": ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
}


def draw_label(img_arr, text, x0, y0, scale=2, color=(0.12, 0.22, 0.30, 1.0), bg=(1.0, 1.0, 1.0, 0.80)):
    """Draw text top-to-bottom on RGBA float numpy array (row 0 = top)."""
    text = text.upper()
    h, w, _ = img_arr.shape
    tw = len(text) * 6 * scale + 12
    th = 7 * scale + 10
    x1, y1 = min(w, x0 + tw), min(h, y0 + th)
    if bg is not None:
        a = bg[3]
        img_arr[y0:y1, x0:x1, :3] = img_arr[y0:y1, x0:x1, :3] * (1 - a) + np.array(bg[:3]) * a
    cx = x0 + 6
    cy = y0 + 5
    col = np.array(color[:3])
    for ch in text:
        glyph = FONT_5X7.get(ch, FONT_5X7[" "])
        for gy, row_s in enumerate(glyph):
            for gx, bit in enumerate(row_s):
                if bit == "1":
                    py0 = cy + gy * scale
                    px0 = cx + gx * scale
                    img_arr[py0:min(h, py0 + scale), px0:min(w, px0 + scale), :3] = col
        cx += 6 * scale


# ---------------------------------------------------------------------------
# Procedural 1024x1024 Cartoon Kohaku Albedo Texture
# ---------------------------------------------------------------------------
def generate_texture(path, size=1024):
    """Create vibrant cartoon Kohaku koi albedo texture with numpy & save PNG."""
    # U, V coordinate grids matching Blender bottom-left image origin (row 0 = V=0)
    us = np.linspace(0.0, 1.0, size, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, size, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    # Start with warm soft pearl cream background
    R = np.full((size, size), 1.00, dtype=np.float32)
    G = np.full((size, size), 0.96, dtype=np.float32)
    B = np.full((size, size), 0.91, dtype=np.float32)

    def blend_rgb(mask, r, g, b):
        nonlocal R, G, B
        m = np.clip(mask, 0.0, 1.0)
        R = R * (1.0 - m) + r * m
        G = G * (1.0 - m) + g * m
        B = B * (1.0 - m) + b * m

    def soft_step(e0, e1, x):
        t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    # ---------------- 1) BODY REGION ----------------
    bu0, bu1, bv0, bv1 = UV_BODY
    in_body = (U >= bu0 - 0.015) & (U <= bu1 + 0.015) & (V >= bv0 - 0.015) & (V <= bv1 + 0.015)
    bu = (U - bu0) / (bu1 - bu0)  # 0 nose -> 1 peduncle
    bv = (V - bv0) / (bv1 - bv0)  # 0 belly -> 0.5 dorsal -> 1 belly

    # Belly warmth: distance from dorsal midline (0 at dorsal, 1 at belly)
    d_dorsal = np.abs(bv - 0.5) * 2.0  # 0 top, 0.5 flank, 1.0 belly
    belly_shade = soft_step(0.42, 0.95, d_dorsal)
    body_r = np.full_like(U, 1.00)
    body_g = 0.975 - 0.075 * belly_shade
    body_b = 0.935 - 0.115 * belly_shade

    # Very subtle soft coral-cream glow on top of head/back for cartoon dimension
    dorsal_warm = (1.0 - soft_step(0.0, 0.55, d_dorsal))
    body_g -= 0.012 * dorsal_warm
    body_b -= 0.025 * dorsal_warm

    # Delicate stylized cartoon scale shimmer on mid/back flanks (barely-there cute texture)
    sc_u = bu * 19.0
    sc_v = bv * 16.0
    row_shift = np.floor(sc_u) * 0.5
    local_v = (sc_v + row_shift) % 1.0 - 0.5
    local_u = (sc_u % 1.0) - 0.5
    arc_d = np.sqrt((local_u * 1.15) ** 2 + (local_v * 1.0) ** 2)
    scale_ring = np.exp(-((arc_d - 0.43) / 0.055) ** 2) * (local_u > -0.05)
    scale_mask = scale_ring * (1.0 - soft_step(0.32, 0.68, d_dorsal)) * soft_step(0.18, 0.30, bu) * (1.0 - soft_step(0.84, 0.96, bu))
    body_r -= 0.04 * scale_mask
    body_g -= 0.055 * scale_mask
    body_b -= 0.065 * scale_mask

    # Classic bold cute Kohaku vermilion-coral calico patches (organic warped ellipses)
    # Slight smooth organic wobble so patches look hand-painted, never robotic ovals
    wob1 = 0.022 * np.sin(bv * 18.0 + bu * 7.0) + 0.012 * np.cos(bu * 23.0 - bv * 11.0)
    wob2 = 0.026 * np.cos(bu * 14.0 + bv * 16.0) + 0.012 * np.sin(bv * 25.0)

    def spot_field(cu, cv, ru, rv, wob=0.0):
        du = (bu - cu) / ru
        dv = (bv - cv) / rv
        return np.sqrt(du * du + dv * dv) + wob

    # 1. Tancho / cute rounded forehead crown patch
    f1 = spot_field(0.115, 0.50, 0.088, 0.145, wob1 * 0.45)
    # 2. Big gorgeous shoulder/mid-back saddle
    f2a = spot_field(0.36, 0.49, 0.140, 0.245, wob2 * 0.55)
    f2b = spot_field(0.49, 0.53, 0.125, 0.215, wob1 * 0.50)
    f2c = spot_field(0.31, 0.63, 0.082, 0.110, wob2 * 0.38)
    # 3. Rear back saddle before tail peduncle
    f3a = spot_field(0.76, 0.48, 0.112, 0.225, wob2 * 0.45)
    f3b = spot_field(0.87, 0.51, 0.095, 0.195, wob1 * 0.35)
    # 4. Cute little charm dot on right flank
    f4 = spot_field(0.61, 0.35, 0.056, 0.080, wob1 * 0.32)

    spot_d = np.minimum.reduce([f1, f2a, f2b, f2c, f3a, f3b, f4])
    # Crisp vibrant cartoon anti-aliased edge with juicy tangerine rim halo
    rim_mask = 1.0 - soft_step(0.95, 1.045, spot_d)
    core_mask = 1.0 - soft_step(0.87, 0.96, spot_d)
    deep_mask = 1.0 - soft_step(0.22, 0.78, spot_d)

    # Bright tangerine rim
    body_r = body_r * (1.0 - rim_mask) + 1.00 * rim_mask
    body_g = body_g * (1.0 - rim_mask) + 0.38 * rim_mask
    body_b = body_b * (1.0 - rim_mask) + 0.05 * rim_mask
    # Rich, juicy classic Kohaku vermilion-red fill (stands out boldly under AgX!)
    cr = 0.95 - 0.14 * deep_mask
    cg = 0.16 - 0.06 * deep_mask
    cb = 0.045 - 0.015 * deep_mask
    body_r = body_r * (1.0 - core_mask) + cr * core_mask
    body_g = body_g * (1.0 - core_mask) + cg * core_mask
    body_b = body_b * (1.0 - core_mask) + cb * core_mask

    # Soft cute nose blush/tip tint
    nose_tint = 1.0 - soft_step(0.0, 0.085, bu)
    # Cute coral mouth smile curve near belly midline
    d_belly = np.minimum(bv, 1.0 - bv)
    smile_curve_u = 0.032 + 0.024 * np.clip(d_belly / 0.11, 0.0, 1.0) ** 2
    smile_line = np.exp(-((bu - smile_curve_u) / 0.012) ** 2) * (1.0 - soft_step(0.085, 0.130, d_belly))
    body_r = body_r * (1.0 - smile_line * 0.82) + 0.78 * smile_line * 0.82
    body_g = body_g * (1.0 - smile_line * 0.82) + 0.22 * smile_line * 0.82
    body_b = body_b * (1.0 - smile_line * 0.82) + 0.26 * smile_line * 0.82

    # Rosy blush cheeks positioned right below and slightly behind each eye!
    for eye_v, sign in ((EYE_V_RIGHT, -1.0), (EYE_V_LEFT, 1.0)):
        blush_u = EYE_U + 0.060
        blush_v = eye_v + sign * 0.072  # move slightly down toward belly
        bd = np.sqrt(((bu - blush_u) / 0.052) ** 2 + ((bv - blush_v) / 0.062) ** 2)
        blush_a = np.clip(1.0 - bd, 0.0, 1.0) ** 1.45 * 0.88
        body_r = body_r * (1.0 - blush_a) + 1.00 * blush_a
        body_g = body_g * (1.0 - blush_a) + 0.36 * blush_a
        body_b = body_b * (1.0 - blush_a) + 0.50 * blush_a

        # Cute soft gill arc right behind the blush cheek
        gu = (bu - (EYE_U + 0.118)) / 0.028
        gv = (bv - (eye_v + sign * 0.045)) / 0.110
        gd = np.sqrt(gu * gu + gv * gv)
        gill = np.exp(-((gd - 0.85) / 0.10) ** 2) * (gu > 0.10) * 0.38
        body_r = body_r * (1.0 - gill) + 0.78 * gill
        body_g = body_g * (1.0 - gill) + 0.32 * gill
        body_b = body_b * (1.0 - gill) + 0.20 * gill

    # Subtle warm highlight along nose top
    nose_soft = nose_tint * (1.0 - soft_step(0.0, 0.55, d_dorsal)) * 0.10
    body_r = body_r * (1.0 - nose_soft) + 1.00 * nose_soft
    body_g = body_g * (1.0 - nose_soft) + 0.76 * nose_soft
    body_b = body_b * (1.0 - nose_soft) + 0.66 * nose_soft

    blend_rgb(in_body.astype(np.float32), body_r, body_g, body_b)

    # ---------------- 2) FIN REGIONS (silky coral-to-cream + rays) ----------------
    def paint_fin(box, root_axis="u", ray_freq=22.0, coral_strength=0.88, tip_coral=0.14):
        u0, u1, v0, v1 = box
        mask = ((U >= u0 - 0.015) & (U <= u1 + 0.015) & (V >= v0 - 0.015) & (V <= v1 + 0.015)).astype(np.float32)
        fu = np.clip((U - u0) / (u1 - u0), 0.0, 1.0)
        fv = np.clip((V - v0) / (v1 - v0), 0.0, 1.0)
        s = fu if root_axis == "u" else fv   # 0 root -> 1 tip
        t = fv if root_axis == "u" else fu   # 0 -> 1 span

        # Rich vibrant vermilion-orange gradient near root fading to luminous pearl-cream tips
        grad = (1.0 - soft_step(0.0, 0.66, s)) * coral_strength
        # Delicate coral blush right along outer veil edge
        edge_blush = soft_step(0.76, 1.0, s) * tip_coral
        # Gentle silky fin ray striations
        rays = (0.5 + 0.5 * np.sin(t * ray_freq * math.pi)) ** 2.2
        ray_a = rays * (0.18 + 0.16 * (1.0 - s))

        fr = 0.99 - 0.06 * grad
        fg = 0.955 - 0.74 * grad - 0.28 * edge_blush - 0.18 * ray_a
        fb = 0.91 - 0.86 * grad - 0.34 * edge_blush - 0.22 * ray_a

        # Extra bright cream border shimmer at very edge
        rim = soft_step(0.91, 0.99, s) * 0.32
        fr = fr * (1.0 - rim) + 1.00 * rim
        fg = fg * (1.0 - rim) + 0.97 * rim
        fb = fb * (1.0 - rim) + 0.93 * rim

        blend_rgb(mask, fr, fg, fb)

    paint_fin(UV_TAIL, root_axis="u", ray_freq=26.0, coral_strength=0.95, tip_coral=0.28)
    paint_fin(UV_PEC, root_axis="u", ray_freq=18.0, coral_strength=0.90, tip_coral=0.24)
    paint_fin(UV_DORSAL, root_axis="v", ray_freq=20.0, coral_strength=0.94, tip_coral=0.24)
    paint_fin(UV_SMALL_FIN, root_axis="v", ray_freq=12.0, coral_strength=0.80, tip_coral=0.18)

    # ---------------- 3) BARBEL REGION ----------------
    bu0, bu1, bv0, bv1 = UV_BARBEL
    bm = ((U >= bu0 - 0.015) & (U <= bu1 + 0.015) & (V >= bv0 - 0.015) & (V <= bv1 + 0.015)).astype(np.float32)
    bs = np.clip((U - bu0) / (bu1 - bu0), 0.0, 1.0)
    br = np.full_like(U, 1.00)
    bg = 0.86 - 0.36 * bs
    bb = 0.78 - 0.44 * bs
    blend_rgb(bm, br, bg, bb)

    # ---------------- 4) EYE REGION (glossy cute cartoon eye + catchlights) ----------------
    eu0, eu1, ev0, ev1 = UV_EYE
    em = ((U >= eu0 - 0.015) & (U <= eu1 + 0.015) & (V >= ev0 - 0.015) & (V <= ev1 + 0.015)).astype(np.float32)
    ecx = 0.5 * (eu0 + eu1)
    ecy = 0.5 * (ev0 + ev1)
    erad = 0.162
    ex = (U - ecx) / erad  # -1..+1
    ey = (V - ecy) / erad  # -1..+1 (up = +ey)
    er = np.sqrt(ex * ex + ey * ey)

    # Subtle dark soft ring around outer eye socket + slim glossy sclera
    eye_r = np.full_like(U, 0.97)
    eye_g = np.full_like(U, 0.95)
    eye_b = np.full_like(U, 0.92)
    rim_out = soft_step(0.88, 0.98, er)
    eye_r = eye_r * (1.0 - rim_out) + 0.18 * rim_out
    eye_g = eye_g * (1.0 - rim_out) + 0.11 * rim_out
    eye_b = eye_b * (1.0 - rim_out) + 0.13 * rim_out

    # Soft dark warm-brown iris border
    iris_m = 1.0 - soft_step(0.80, 0.87, er)
    eye_r = eye_r * (1.0 - iris_m) + 0.15 * iris_m
    eye_g = eye_g * (1.0 - iris_m) + 0.09 * iris_m
    eye_b = eye_b * (1.0 - iris_m) + 0.12 * iris_m

    # Warm amber-gold lower crescent glow inside iris (Pixar/anime liveliness)
    cres_d = np.sqrt((ex - 0.02) ** 2 + ((ey + 0.28) / 0.82) ** 2)
    amber_m = (1.0 - soft_step(0.42, 0.66, cres_d)) * (ey < -0.02) * iris_m
    eye_r = eye_r * (1.0 - amber_m) + 0.68 * amber_m
    eye_g = eye_g * (1.0 - amber_m) + 0.34 * amber_m
    eye_b = eye_b * (1.0 - amber_m) + 0.16 * amber_m

    # Deep glossy espresso-black central pupil
    pupil_m = 1.0 - soft_step(0.56, 0.65, er)
    eye_r = eye_r * (1.0 - pupil_m) + 0.055 * pupil_m
    eye_g = eye_g * (1.0 - pupil_m) + 0.045 * pupil_m
    eye_b = eye_b * (1.0 - pupil_m) + 0.075 * pupil_m

    # Two crisp pure-white cartoon catchlights!
    # Big upper-front oval highlight
    c1 = np.sqrt(((ex + 0.26) / 0.25) ** 2 + ((ey - 0.30) / 0.22) ** 2)
    c1_m = 1.0 - soft_step(0.78, 0.98, c1)
    # Small lower-back sparkle dot
    c2 = np.sqrt(((ex - 0.28) / 0.105) ** 2 + ((ey + 0.24) / 0.105) ** 2)
    c2_m = 1.0 - soft_step(0.75, 0.98, c2)
    # Tiny soft top-rim glint
    c3 = np.sqrt(((ex - 0.14) / 0.13) ** 2 + ((ey - 0.42) / 0.07) ** 2)
    c3_m = (1.0 - soft_step(0.65, 1.0, c3)) * 0.55

    sparkle = np.clip(np.maximum.reduce([c1_m, c2_m, c3_m]), 0.0, 1.0)
    eye_r = eye_r * (1.0 - sparkle) + 1.00 * sparkle
    eye_g = eye_g * (1.0 - sparkle) + 1.00 * sparkle
    eye_b = eye_b * (1.0 - sparkle) + 1.00 * sparkle

    blend_rgb(em, eye_r, eye_g, eye_b)

    # Pack RGBA and save via Blender image API
    rgba = np.ones((size, size, 4), dtype=np.float32)
    rgba[..., 0] = np.clip(R, 0.0, 1.0)
    rgba[..., 1] = np.clip(G, 0.0, 1.0)
    rgba[..., 2] = np.clip(B, 0.0, 1.0)

    img = bpy.data.images.new("KoiCartoon_Albedo", width=size, height=size, alpha=True)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    print(f"[INFO] Saved texture: {path}")
    return img


# ---------------------------------------------------------------------------
# Clean BMesh Construction Helpers
# ---------------------------------------------------------------------------
def tag_verts(verts, part_layer, part_id):
    for v in verts:
        v[part_layer] = part_id


def add_thick_fin(bm, uv_layer, part_layer, part_id, grid_pts, thickness_fn, uv_box, root_axis="u"):
    """
    Build a smooth watertight thickened fin shell from an (ns, nt) grid of Vector positions.
    grid_pts[i][j]: i in [0..ns-1] is root->tip (s), j in [0..nt-1] is span (t).
    """
    ns = len(grid_pts)
    nt = len(grid_pts[0])
    u0, u1, v0, v1 = uv_box

    # Compute smooth vertex normals over centerline grid
    normals = [[Vector((0, 0, 1)) for _ in range(nt)] for _ in range(ns)]
    for i in range(ns):
        for j in range(nt):
            ps_prev = grid_pts[max(0, i - 1)][j]
            ps_next = grid_pts[min(ns - 1, i + 1)][j]
            pt_prev = grid_pts[i][max(0, j - 1)]
            pt_next = grid_pts[i][min(nt - 1, j + 1)]
            ds = ps_next - ps_prev
            dt = pt_next - pt_prev
            n = ds.cross(dt)
            if n.length > 1e-6:
                n.normalize()
            else:
                n = Vector((1, 0, 0))
            normals[i][j] = n

    front_v = [[None] * nt for _ in range(ns)]
    back_v = [[None] * nt for _ in range(ns)]

    for i in range(ns):
        s = i / float(ns - 1)
        for j in range(nt):
            t = j / float(nt - 1)
            th = max(0.003, thickness_fn(s, t))
            p = grid_pts[i][j]
            n = normals[i][j]
            vf = bm.verts.new(p + n * (0.5 * th))
            vb = bm.verts.new(p - n * (0.5 * th))
            vf[part_layer] = part_id
            vb[part_layer] = part_id
            front_v[i][j] = vf
            back_v[i][j] = vb

    def uv_of(s, t):
        if root_axis == "u":
            return (u0 + s * (u1 - u0), v0 + t * (v1 - v0))
        else:
            return (u0 + t * (u1 - u0), v0 + s * (v1 - v0))

    def make_quad(v00, v10, v11, v01, uv00, uv10, uv11, uv01):
        try:
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True
            for loop, uv in zip(f.loops, (uv00, uv10, uv11, uv01)):
                loop[uv_layer].uv = uv
        except ValueError:
            pass

    for i in range(ns - 1):
        s0 = i / float(ns - 1)
        s1 = (i + 1) / float(ns - 1)
        for j in range(nt - 1):
            t0 = j / float(nt - 1)
            t1 = (j + 1) / float(nt - 1)
            uv00, uv10, uv11, uv01 = uv_of(s0, t0), uv_of(s1, t0), uv_of(s1, t1), uv_of(s0, t1)
            # Front sheet
            make_quad(front_v[i][j], front_v[i + 1][j], front_v[i + 1][j + 1], front_v[i][j + 1],
                      uv00, uv10, uv11, uv01)
            # Back sheet (reversed winding)
            make_quad(back_v[i][j], back_v[i][j + 1], back_v[i + 1][j + 1], back_v[i + 1][j],
                      uv00, uv01, uv11, uv10)

    # Close all 4 rim edges for watertight manifold volume
    for j in range(nt - 1):
        t0, t1 = j / float(nt - 1), (j + 1) / float(nt - 1)
        # Root edge (s=0)
        make_quad(front_v[0][j], front_v[0][j + 1], back_v[0][j + 1], back_v[0][j],
                  uv_of(0, t0), uv_of(0, t1), uv_of(0, t1), uv_of(0, t0))
        # Tip edge (s=1)
        make_quad(front_v[ns - 1][j], back_v[ns - 1][j], back_v[ns - 1][j + 1], front_v[ns - 1][j + 1],
                  uv_of(1, t0), uv_of(1, t0), uv_of(1, t1), uv_of(1, t1))
    for i in range(ns - 1):
        s0, s1 = i / float(ns - 1), (i + 1) / float(ns - 1)
        # Bottom/front span edge (t=0)
        make_quad(front_v[i][0], back_v[i][0], back_v[i + 1][0], front_v[i + 1][0],
                  uv_of(s0, 0), uv_of(s0, 0), uv_of(s1, 0), uv_of(s1, 0))
        # Top/back span edge (t=1)
        make_quad(front_v[i][nt - 1], front_v[i + 1][nt - 1], back_v[i + 1][nt - 1], back_v[i][nt - 1],
                  uv_of(s0, 1), uv_of(s1, 1), uv_of(s1, 1), uv_of(s0, 1))


def add_body_mesh(bm, uv_layer, part_layer, part_id):
    """Build smooth chubby koi body with nose & peduncle caps."""
    n_u = 24
    n_v = 24
    u0, u1, v0, v1 = UV_BODY

    rings = []
    u_vals = []
    for i in range(n_u):
        # Slightly denser near nose (rounded cute face) and peduncle
        t = i / float(n_u - 1)
        u = 0.004 + 0.992 * t
        u_vals.append(u)
        ring = []
        for j in range(n_v):
            v_frac = j / float(n_v)
            p = body_point(u, v_frac)
            vert = bm.verts.new(p)
            vert[part_layer] = part_id
            ring.append(vert)
        rings.append(ring)

    # Connect rings with seamless wrap-safe UVs
    for i in range(n_u - 1):
        ua = u0 + u_vals[i] * (u1 - u0)
        ub = u0 + u_vals[i + 1] * (u1 - u0)
        for j in range(n_v):
            j2 = (j + 1) % n_v
            va = v0 + (j / float(n_v)) * (v1 - v0)
            vb = v0 + ((j + 1) / float(n_v)) * (v1 - v0)
            v00, v10, v11, v01 = rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True
            for loop, uv in zip(f.loops, ((ua, va), (ub, va), (ub, vb), (ua, vb))):
                loop[uv_layer].uv = uv

    # Nose cap
    nose_pos = Vector((0.0, Y_NOSE - 0.004, body_profile(0.0)[4]))
    v_nose = bm.verts.new(nose_pos)
    v_nose[part_layer] = part_id
    for j in range(n_v):
        j2 = (j + 1) % n_v
        va = v0 + (j / float(n_v)) * (v1 - v0)
        vb = v0 + ((j + 1) / float(n_v)) * (v1 - v0)
        f = bm.faces.new((v_nose, rings[0][j], rings[0][j2]))
        f.smooth = True
        for loop, uv in zip(f.loops, ((u0, 0.5 * (va + vb)), (u0, va), (u0, vb))):
            loop[uv_layer].uv = uv

    # Peduncle cap
    ped_pos = Vector((0.0, Y_PEDUNCLE + 0.006, body_profile(1.0)[4]))
    v_ped = bm.verts.new(ped_pos)
    v_ped[part_layer] = part_id
    for j in range(n_v):
        j2 = (j + 1) % n_v
        va = v0 + (j / float(n_v)) * (v1 - v0)
        vb = v0 + ((j + 1) / float(n_v)) * (v1 - v0)
        f = bm.faces.new((v_ped, rings[-1][j2], rings[-1][j]))
        f.smooth = True
        for loop, uv in zip(f.loops, ((u1, 0.5 * (va + vb)), (u1, vb), (u1, va))):
            loop[uv_layer].uv = uv


def add_eye(bm, uv_layer, part_layer, part_id, is_right):
    """Build a cute glossy slightly-flattened cartoon eyeball seated onto the cheek."""
    eye_v = EYE_V_RIGHT if is_right else EYE_V_LEFT
    surf = body_point(EYE_U, eye_v)

    # Approximate outward normal via finite difference on body parameterization
    du_p = body_point(EYE_U + 0.01, eye_v) - body_point(EYE_U - 0.01, eye_v)
    dv_p = body_point(EYE_U, eye_v + 0.01) - body_point(EYE_U, eye_v - 0.01)
    surf_n = dv_p.cross(du_p).normalized()
    if (is_right and surf_n.x < 0) or (not is_right and surf_n.x > 0):
        surf_n = -surf_n

    # Aim slightly more forward so BOTH eyes are adorable from front-3/4 & top views
    aim = (surf_n * 0.78 + Vector((0.26 if is_right else -0.26, -0.52, 0.16))).normalized()
    # Seat snugly INSIDE the cheek so eyes never bulge out like frog eyes!
    center = surf - surf_n * 0.015

    # Build orthonormal frame: local +Z = aim, local +Y = projected world up (+Z)
    world_up = Vector((0.0, 0.0, 1.0))
    local_x = world_up.cross(aim).normalized()
    local_y = aim.cross(local_x).normalized()

    rx, ry, rz = 0.068, 0.070, 0.044
    eu0, eu1, ev0, ev1 = UV_EYE
    ecx, ecy = 0.5 * (eu0 + eu1), 0.5 * (ev0 + ev1)
    erad = 0.160

    n_seg = 18
    n_ring = 10
    rings = []
    # Top pole (+Z along aim)
    v_top = bm.verts.new(center + aim * rz)
    v_top[part_layer] = part_id

    for ir in range(1, n_ring):
        theta = (ir / float(n_ring)) * math.pi  # 0 at front pole -> pi at back pole
        st, ct = math.sin(theta), math.cos(theta)
        ring = []
        for isg in range(n_seg):
            phi = (isg / float(n_seg)) * 2.0 * math.pi
            lx = rx * st * math.cos(phi)
            ly = ry * st * math.sin(phi)
            lz = rz * ct
            pos = center + local_x * lx + local_y * ly + aim * lz
            v = bm.verts.new(pos)
            v[part_layer] = part_id
            ring.append((v, st * math.cos(phi), st * math.sin(phi), ct))
        rings.append(ring)

    v_bot = bm.verts.new(center - aim * rz)
    v_bot[part_layer] = part_id

    def eye_uv(nx, ny, nz):
        # Keep highlight oriented upper-front consistently on both sides!
        # Map front hemisphere onto the iris disc; back hemisphere clamps to outer cream edge
        r_proj = math.sqrt(nx * nx + ny * ny)
        scale_r = 1.0 if nz >= 0.0 else (1.0 / max(r_proj, 1e-4))
        ux = nx * scale_r if nz >= 0.0 else nx * 0.99
        uy = ny * scale_r if nz >= 0.0 else ny * 0.99
        # Mirror horizontal coordinate for left eye so catchlight always sits upper-front!
        if not is_right:
            ux = -ux
        return (ecx + ux * erad, ecy + uy * erad)

    # Front pole fan
    for isg in range(n_seg):
        isg2 = (isg + 1) % n_seg
        va, nxa, nya, nza = rings[0][isg]
        vb, nxb, nyb, nzb = rings[0][isg2]
        f = bm.faces.new((v_top, va, vb))
        f.smooth = True
        for loop, uv in zip(f.loops, (eye_uv(0, 0, 1), eye_uv(nxa, nya, nza), eye_uv(nxb, nyb, nzb))):
            loop[uv_layer].uv = uv

    # Middle rings
    for ir in range(len(rings) - 1):
        for isg in range(n_seg):
            isg2 = (isg + 1) % n_seg
            v00, x00, y00, z00 = rings[ir][isg]
            v10, x10, y10, z10 = rings[ir + 1][isg]
            v11, x11, y11, z11 = rings[ir + 1][isg2]
            v01, x01, y01, z01 = rings[ir][isg2]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True
            for loop, uv in zip(f.loops, (eye_uv(x00, y00, z00), eye_uv(x10, y10, z10),
                                          eye_uv(x11, y11, z11), eye_uv(x01, y01, z01))):
                loop[uv_layer].uv = uv

    # Back pole fan
    last = rings[-1]
    for isg in range(n_seg):
        isg2 = (isg + 1) % n_seg
        va, nxa, nya, nza = last[isg]
        vb, nxb, nyb, nzb = last[isg2]
        f = bm.faces.new((v_bot, vb, va))
        f.smooth = True
        for loop, uv in zip(f.loops, (eye_uv(0, 0, -1), eye_uv(nxb, nyb, nzb), eye_uv(nxa, nya, nza))):
            loop[uv_layer].uv = uv


def add_barbel(bm, uv_layer, part_layer, part_id, side, is_outer):
    """Build a cute curved whisker/barbel near the mouth corner."""
    u0, u1, v0, v1 = UV_BARBEL
    n_len = 10
    n_rad = 8
    pts = []
    rads = []
    for i in range(n_len):
        s = i / float(n_len - 1)
        if is_outer:
            x = side * (0.072 + 0.145 * s + 0.025 * math.sin(s * math.pi))
            y = -0.665 + 0.115 * (s ** 1.35)
            z = -0.056 - 0.072 * s + 0.022 * (s ** 2.2)
            r = 0.017 * (1.0 - 0.72 * s) + 0.0025
        else:
            x = side * (0.050 + 0.095 * s)
            y = -0.695 + 0.068 * (s ** 1.3)
            z = -0.060 - 0.055 * s + 0.015 * (s ** 2.0)
            r = 0.013 * (1.0 - 0.74 * s) + 0.002
        pts.append(Vector((x, y, z)))
        rads.append(r)

    rings = []
    for i in range(n_len):
        t_prev = pts[max(0, i - 1)]
        t_next = pts[min(n_len - 1, i + 1)]
        tang = (t_next - t_prev).normalized()
        ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((1, 0, 0))
        b1 = tang.cross(ref).normalized()
        b2 = tang.cross(b1).normalized()
        ring = []
        for j in range(n_rad):
            phi = (j / float(n_rad)) * 2.0 * math.pi
            p = pts[i] + (b1 * math.cos(phi) + b2 * math.sin(phi)) * rads[i]
            v = bm.verts.new(p)
            v[part_layer] = part_id
            ring.append(v)
        rings.append(ring)

    for i in range(n_len - 1):
        ua = u0 + (i / float(n_len - 1)) * (u1 - u0)
        ub = u0 + ((i + 1) / float(n_len - 1)) * (u1 - u0)
        for j in range(n_rad):
            j2 = (j + 1) % n_rad
            va = v0 + (j / float(n_rad)) * (v1 - v0)
            vb = v0 + ((j + 1) / float(n_rad)) * (v1 - v0)
            f = bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][j2], rings[i][j2]))
            f.smooth = True
            for loop, uv in zip(f.loops, ((ua, va), (ub, va), (ub, vb), (ua, vb))):
                loop[uv_layer].uv = uv

    # Tip cap
    vt = bm.verts.new(pts[-1] + (pts[-1] - pts[-2]).normalized() * 0.004)
    vt[part_layer] = part_id
    for j in range(n_rad):
        j2 = (j + 1) % n_rad
        f = bm.faces.new((vt, rings[-1][j], rings[-1][j2]))
        f.smooth = True
        for loop in f.loops:
            loop[uv_layer].uv = (u1, 0.5 * (v0 + v1))


def add_tail_fin(bm, uv_layer, part_layer, part_id):
    """Build graceful wide twin-lobed butterfly cartoon koi caudal fin seamlessly embedded into peduncle."""
    ns, nt = 11, 17
    grid = []
    for i in range(ns):
        s = i / float(ns - 1)  # 0 embedded deep inside peduncle -> 1 flowing tip
        row = []
        for j in range(nt):
            t = j / float(nt - 1)  # 0 lower lobe -> 0.5 fork notch -> 1 upper lobe
            tc = (t - 0.5) * 2.0   # -1..+1
            abs_t = abs(tc)

            # Soft heart/butterfly outline with smooth central notch
            lobe_reach = 0.62 + 0.14 * math.sin(abs_t * math.pi * 0.90) - 0.19 * math.exp(-(abs_t / 0.30) ** 2)
            corner_round = 1.0 - 0.15 * (abs_t ** 4)
            # Start deeply inside peduncle (Y_PEDUNCLE - 0.11) so there is zero seam/gap!
            y = (Y_PEDUNCLE - 0.11) + s * lobe_reach * corner_round

            # Flare nicely vertically from matching peduncle height to graceful butterfly veil
            z_bias = 0.018 * s
            z_span = 0.072 + s * (0.245 + 0.032 * (tc > 0))
            z = z_bias + tc * z_span * (1.0 - 0.05 * s * (abs_t ** 3))

            # Very gentle graceful S-ripple in X so tail feels silky even in rest pose
            x = 0.014 * (s ** 1.6) * math.sin(tc * math.pi * 1.1)
            row.append(Vector((x, y, z)))
        grid.append(row)

    def thickness(s, t):
        # Match thick peduncle base and taper delicately to silky veil tips
        tc = abs(t - 0.5) * 2.0
        return (0.044 * ((1.0 - s) ** 1.35) + 0.0045) * (1.0 - 0.25 * tc * s)

    add_thick_fin(bm, uv_layer, part_layer, part_id, grid, thickness, UV_TAIL, root_axis="u")


def add_pectoral_fin(bm, uv_layer, part_layer, part_id, side):
    """Build adorable rounded fan/petal-shaped koi pectoral fin deeply embedded inside body."""
    ns, nt = 9, 13
    grid = []
    for i in range(ns):
        s = i / float(ns - 1)  # 0 embedded deep inside chest -> 1 petal tip
        row = []
        for j in range(nt):
            t = j / float(nt - 1)  # 0 leading edge -> 1 trailing edge
            petal = math.sin(math.pow(t, 0.78) * math.pi)
            reach = 0.18 + 0.24 * petal

            # Sample real body surface at lower-flank shoulder & pull deeply INWARD so fin NEVER floats!
            u_root = 0.31 + t * 0.12
            v_root = 0.185 if side > 0 else (1.0 - 0.185)
            surf = body_point(u_root, v_root)
            root_x = surf.x * 0.52   # tucked safely deep inside body chest!
            root_y = surf.y
            root_z = surf.z + 0.018

            # Sweep generously outward, softly backward, slightly horizontal with cute cup
            dx = side * s * (reach * 0.96 + 0.04 * (1.0 - t))
            dy = s * (0.03 + 0.23 * t + 0.06 * petal)
            dz = -s * (0.045 + 0.045 * t) + 0.024 * math.sin(s * math.pi) * petal

            row.append(Vector((root_x + dx, root_y + dy, root_z + dz)))
        grid.append(row)

    def thickness(s, t):
        return 0.024 * ((1.0 - s) ** 1.25) + 0.004

    add_thick_fin(bm, uv_layer, part_layer, part_id, grid, thickness, UV_PEC, root_axis="u")


def add_dorsal_fin(bm, uv_layer, part_layer, part_id):
    """Build flowing rounded crest dorsal fin along upper back, deeply embedded."""
    ns, nt = 8, 14
    grid = []
    for i in range(ns):
        s = i / float(ns - 1)  # 0 embedded inside back -> 1 upper crest
        row = []
        for j in range(nt):
            t = j / float(nt - 1)  # 0 front -> 1 rear
            u_back = 0.38 + 0.38 * t
            base = body_point(u_back, 0.50)

            height_env = math.sin(math.pow(t, 0.70) * math.pi) * 0.185 + 0.055 * (1.0 - abs(t - 0.5) * 1.5)
            height = max(0.04, height_env)

            y = base.y + s * (0.05 + 0.08 * t)
            z = (base.z - 0.055) + s * height
            x = 0.008 * (s ** 1.5) * math.sin(t * math.pi * 1.5)
            row.append(Vector((x, y, z)))
        grid.append(row)

    def thickness(s, t):
        return 0.022 * ((1.0 - s) ** 1.25) + 0.004

    add_thick_fin(bm, uv_layer, part_layer, part_id, grid, thickness, UV_DORSAL, root_axis="v")


def add_pelvic_fin(bm, uv_layer, part_layer, part_id, side):
    """Small adorable rounded pelvic fin deeply embedded under the belly."""
    ns, nt = 6, 9
    grid = []
    for i in range(ns):
        s = i / float(ns - 1)
        row = []
        for j in range(nt):
            t = j / float(nt - 1)
            petal = math.sin(math.pow(t, 0.85) * math.pi)
            u_b = 0.56 + 0.09 * t
            v_b = 0.085 if side > 0 else (1.0 - 0.085)
            surf = body_point(u_b, v_b)
            root_x = surf.x * 0.65
            root_y = surf.y
            root_z = surf.z + 0.042

            x = root_x + side * s * (0.055 + 0.042 * petal)
            y = root_y + s * (0.045 + 0.088 * t)
            z = root_z - s * (0.072 + 0.042 * petal)
            row.append(Vector((x, y, z)))
        grid.append(row)

    add_thick_fin(bm, uv_layer, part_layer, part_id, grid,
                  lambda s, t: 0.014 * (1.0 - s) + 0.0035, UV_SMALL_FIN, root_axis="v")


def add_anal_fin(bm, uv_layer, part_layer, part_id):
    """Small cute rounded anal fin near lower rear belly, deeply embedded."""
    ns, nt = 6, 9
    grid = []
    for i in range(ns):
        s = i / float(ns - 1)
        row = []
        for j in range(nt):
            t = j / float(nt - 1)
            petal = math.sin(math.pow(t, 0.80) * math.pi)
            u_b = 0.76 + 0.14 * t
            base = body_point(u_b, 0.0)
            y = base.y + s * (0.04 + 0.052 * t)
            z = (base.z + 0.036) - s * (0.052 + 0.056 * petal)
            row.append(Vector((0.0, y, z)))
        grid.append(row)

    add_thick_fin(bm, uv_layer, part_layer, part_id, grid,
                  lambda s, t: 0.012 * (1.0 - s) + 0.0035, UV_SMALL_FIN, root_axis="v")


# Part IDs for analytical skin weighting
PART_BODY = 0
PART_EYE_L = 1
PART_EYE_R = 2
PART_BARBEL_L = 3
PART_BARBEL_R = 4
PART_PEC_L = 5
PART_PEC_R = 6
PART_DORSAL = 7
PART_PELVIC_L = 8
PART_PELVIC_R = 9
PART_ANAL = 10
PART_TAIL = 11


def build_koi_mesh(mat):
    """Build merged cartoon koi mesh, apply gentle SubSurf(1) for pillowy smoothness."""
    mesh = bpy.data.meshes.new("Koi_MeshData")
    obj = bpy.data.objects.new("Koi_Mesh", mesh)
    bpy.context.collection.objects.link(obj)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    part_layer = bm.verts.layers.int.new("koi_part")

    add_body_mesh(bm, uv_layer, part_layer, PART_BODY)
    add_eye(bm, uv_layer, part_layer, PART_EYE_L, is_right=False)
    add_eye(bm, uv_layer, part_layer, PART_EYE_R, is_right=True)
    add_barbel(bm, uv_layer, part_layer, PART_BARBEL_L, side=-1.0, is_outer=True)
    add_barbel(bm, uv_layer, part_layer, PART_BARBEL_L, side=-1.0, is_outer=False)
    add_barbel(bm, uv_layer, part_layer, PART_BARBEL_R, side=+1.0, is_outer=True)
    add_barbel(bm, uv_layer, part_layer, PART_BARBEL_R, side=+1.0, is_outer=False)
    add_tail_fin(bm, uv_layer, part_layer, PART_TAIL)
    add_pectoral_fin(bm, uv_layer, part_layer, PART_PEC_L, side=-1.0)
    add_pectoral_fin(bm, uv_layer, part_layer, PART_PEC_R, side=+1.0)
    add_dorsal_fin(bm, uv_layer, part_layer, PART_DORSAL)
    add_pelvic_fin(bm, uv_layer, part_layer, PART_PELVIC_L, side=-1.0)
    add_pelvic_fin(bm, uv_layer, part_layer, PART_PELVIC_R, side=+1.0)
    add_anal_fin(bm, uv_layer, part_layer, PART_ANAL)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True

    bm.to_mesh(mesh)
    bm.free()

    # Keep part IDs in a vertex integer attribute so SubSurf preserves them reliably!
    obj.data.materials.append(mat)

    # Apply Subdivision Surface level 1 for silky-smooth cartoon curvature (~10k-14k tris)
    sub = obj.modifiers.new("Subsurf", type='SUBSURF')
    sub.levels = 1
    sub.render_levels = 1
    sub.uv_smooth = 'PRESERVE_BOUNDARIES'
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=sub.name)

    mesh = obj.data
    n_verts = len(mesh.vertices)
    n_tris = sum(max(0, len(p.vertices) - 2) for p in mesh.polygons)
    print(f"[INFO] Koi_Mesh built: {n_verts} verts, {n_tris} tris")
    return obj


# ---------------------------------------------------------------------------
# Armature & Analytical Skinning Weights
# ---------------------------------------------------------------------------
def build_armature():
    arm_data = bpy.data.armatures.new("Koi_ArmatureData")
    arm = bpy.data.objects.new("Koi_Armature", arm_data)
    bpy.context.collection.objects.link(arm)

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = 0.0
        if parent is not None:
            b.parent = eb[parent]
            b.use_connect = connect
        return b

    add_bone("Root",       (0.0, -0.15, 0.0),    (0.0, -0.05, 0.0))
    add_bone("Spine_Head", (0.0, -0.15, 0.0),    (0.0, -0.78, 0.0),   "Root")
    add_bone("Barbel_L",   (-0.07, -0.66, -0.055), (-0.22, -0.56, -0.125), "Spine_Head")
    add_bone("Barbel_R",   (+0.07, -0.66, -0.055), (+0.22, -0.56, -0.125), "Spine_Head")
    add_bone("Fin_Pec_L",  (-0.15, -0.31, -0.098), (-0.42, -0.08, -0.19),  "Spine_Head")
    add_bone("Fin_Pec_R",  (+0.15, -0.31, -0.098), (+0.42, -0.08, -0.19),  "Spine_Head")

    add_bone("Spine_01",   (0.0, -0.15, 0.0),    (0.0, +0.06, 0.0),   "Root")
    add_bone("Fin_Dorsal", (0.0, -0.04, +0.20),  (0.0, +0.16, +0.41), "Spine_01")
    add_bone("Spine_02",   (0.0, +0.06, 0.0),    (0.0, +0.26, 0.0),   "Spine_01", connect=True)
    add_bone("Spine_03",   (0.0, +0.26, 0.0),    (0.0, +0.42, 0.0),   "Spine_02", connect=True)
    add_bone("Tail_Root",  (0.0, +0.42, 0.0),    (0.0, +0.68, 0.0),   "Spine_03", connect=True)
    add_bone("Tail_Tip",   (0.0, +0.68, 0.0),    (0.0, +1.02, 0.0),   "Tail_Root", connect=True)

    bpy.ops.object.mode_set(mode='OBJECT')

    # Use XYZ Euler for predictable clean animation curves
    for pb in arm.pose.bones:
        pb.rotation_mode = 'XYZ'

    return arm


def gaussian(x, center, sigma):
    return math.exp(-((x - center) / sigma) ** 2)


def assign_skin_weights(mesh_obj, arm_obj):
    """Assign smooth, distortion-free analytical skin weights (max 4 influences/vert)."""
    bone_names = [b.name for b in arm_obj.data.bones]
    vgroups = {name: mesh_obj.vertex_groups.new(name=name) for name in bone_names}

    mesh = mesh_obj.data
    part_attr = mesh.attributes.get("koi_part")

    # Spine weight stations along Y
    spine_stations = [
        ("Spine_Head", -0.45, 0.34),
        ("Spine_01",   -0.05, 0.20),
        ("Spine_02",   +0.16, 0.18),
        ("Spine_03",   +0.34, 0.15),
        ("Tail_Root",  +0.55, 0.18),
        ("Tail_Tip",   +0.86, 0.22),
    ]

    def spine_weights(y):
        w = {}
        for name, cy, sig in spine_stations:
            # Clamp ends rigidly so nose stays firmly on Spine_Head and tail tips on Tail_Tip
            val = gaussian(y, cy, sig)
            if name == "Spine_Head" and y <= -0.40:
                val = 1.0
            if name == "Tail_Tip" and y >= 0.85:
                val = 1.0
            if val > 0.004:
                w[name] = val
        return w

    for v in mesh.vertices:
        co = v.co
        part = part_attr.data[v.index].value if part_attr is not None else PART_BODY
        # Round integer attribute if SubSurf interpolated it slightly
        w = {}

        if part in (PART_EYE_L, PART_EYE_R):
            # Rigid eyes: NEVER warp during swimming or jumping!
            w = {"Spine_Head": 1.0}
        elif part == PART_BARBEL_L:
            t = smoothstep(0.08, 0.20, abs(co.x))
            w = {"Spine_Head": 1.0 - t, "Barbel_L": t}
        elif part == PART_BARBEL_R:
            t = smoothstep(0.08, 0.20, abs(co.x))
            w = {"Spine_Head": 1.0 - t, "Barbel_R": t}
        elif part == PART_PEC_L:
            t = smoothstep(0.155, 0.33, abs(co.x))
            w = {"Spine_Head": 1.0 - t, "Fin_Pec_L": t}
        elif part == PART_PEC_R:
            t = smoothstep(0.155, 0.33, abs(co.x))
            w = {"Spine_Head": 1.0 - t, "Fin_Pec_R": t}
        elif part == PART_DORSAL:
            t = smoothstep(0.19, 0.34, co.z)
            base_w = spine_weights(co.y)
            tot_b = sum(base_w.values()) or 1.0
            for k, val in base_w.items():
                w[k] = (val / tot_b) * (1.0 - t)
            w["Fin_Dorsal"] = w.get("Fin_Dorsal", 0.0) + t
        else:
            w = spine_weights(co.y)

        # Keep top 4 influences and normalize to sum to 1.0
        top = sorted(w.items(), key=lambda kv: kv[1], reverse=True)[:4]
        tot = sum(val for _, val in top)
        if tot <= 1e-6:
            top = [("Spine_01", 1.0)]
            tot = 1.0
        for name, val in top:
            nv = val / tot
            if nv > 0.001:
                vgroups[name].add([v.index], nv, 'REPLACE')

    # Parent mesh to armature with Armature modifier
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", type='ARMATURE')
    mod.object = arm_obj
    print(f"[INFO] Assigned analytical skin weights across {len(bone_names)} bones.")


# ---------------------------------------------------------------------------
# Blender 4.4 Slotted-Action Animation Builder
# ---------------------------------------------------------------------------
def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_euler = Euler((0.0, 0.0, 0.0), 'XYZ')
        pb.scale = Vector((1.0, 1.0, 1.0))


def create_action_for_armature(arm, name):
    act = bpy.data.actions.new(name=name)
    act.use_fake_user = True
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
        arm.animation_data.action_slot = act.slots[0]
    return act


def set_bone_rot_deg(arm, name, rx=0.0, ry=0.0, rz=0.0):
    pb = arm.pose.bones[name]
    pb.rotation_euler = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ')


def key_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        if pb.name == "Root":
            pb.keyframe_insert(data_path="location", frame=frame)


def smooth_action_curves(act):
    # Blender 4.4 safe fcurve lookup (supports legacy & layered/slotted actions)
    fcurves = []
    if hasattr(act, "fcurves") and len(act.fcurves) > 0:
        fcurves.extend(act.fcurves)
    elif hasattr(act, "layers"):
        for layer in act.layers:
            for strip in layer.strips:
                if hasattr(strip, "channelbags"):
                    for cb in strip.channelbags:
                        fcurves.extend(cb.fcurves)
    for fc in fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'
            kp.handle_left_type = 'AUTO_CLAMPED'
            kp.handle_right_type = 'AUTO_CLAMPED'


def push_to_nla(arm, act, start_frame=1):
    track = arm.animation_data.nla_tracks.new()
    track.name = act.name
    strip = track.strips.new(act.name, start_frame, act)
    strip.name = act.name
    if hasattr(strip, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
        strip.action_slot = act.slots[0]
    return track


def build_animations(arm):
    """Build idle, swim, and jumb animations at 30 FPS and push each to its own NLA track."""
    bpy.context.scene.render.fps = 30

    # --- 1) IDLE (Frames 1..61 -> 2.0s seamless gentle floating loop) ---
    act_idle = create_action_for_armature(arm, "idle")
    for frame in range(1, 62, 3):
        t = (frame - 1) / 60.0  # 0..1
        w = 2.0 * math.pi * t
        reset_pose(arm)

        # Gentle vertical bob and tiny peaceful pitch breathing
        root = arm.pose.bones["Root"]
        root.location = Vector((0.0, 0.0, 0.038 * math.sin(w)))
        set_bone_rot_deg(arm, "Root", rx=2.6 * math.cos(w), ry=1.4 * math.sin(w), rz=0.0)

        # Soft lazy underwater ripple down the spine (phase lagged)
        set_bone_rot_deg(arm, "Spine_Head", rz=2.5 * math.sin(w + 0.35))
        set_bone_rot_deg(arm, "Spine_01",   rz=4.2 * math.sin(w - 0.30))
        set_bone_rot_deg(arm, "Spine_02",   rz=7.0 * math.sin(w - 0.85))
        set_bone_rot_deg(arm, "Spine_03",   rz=10.0 * math.sin(w - 1.40))
        set_bone_rot_deg(arm, "Tail_Root",  rz=13.5 * math.sin(w - 1.95))
        set_bone_rot_deg(arm, "Tail_Tip",   rz=18.0 * math.sin(w - 2.50))

        # Cute gentle alternating pectoral sculling (2 cycles per 2s loop)
        pw = 2.0 * w
        set_bone_rot_deg(arm, "Fin_Pec_L", rx=10.0 * math.sin(pw), ry=6.0 * math.cos(pw), rz=-13.0 * math.sin(pw))
        set_bone_rot_deg(arm, "Fin_Pec_R", rx=10.0 * math.sin(pw + 0.45), ry=-6.0 * math.cos(pw + 0.45), rz=13.0 * math.sin(pw + 0.45))

        set_bone_rot_deg(arm, "Fin_Dorsal", rz=7.0 * math.sin(w - 1.0))
        set_bone_rot_deg(arm, "Barbel_L",   rx=6.0 * math.sin(w + 0.5), rz=6.0 * math.cos(w))
        set_bone_rot_deg(arm, "Barbel_R",   rx=6.0 * math.sin(w + 0.7), rz=-6.0 * math.cos(w))

        key_all_bones(arm, frame)
    smooth_action_curves(act_idle)

    # --- 2) SWIM (Frames 1..31 -> 1.0s seamless energetic S-curve loop) ---
    act_swim = create_action_for_armature(arm, "swim")
    for frame in range(1, 32, 2):
        t = (frame - 1) / 30.0  # 0..1
        w = 2.0 * math.pi * t
        reset_pose(arm)

        # Tiny rhythmic surge/bob + cute joyful banking roll
        root = arm.pose.bones["Root"]
        root.location = Vector((0.0, 0.0, 0.018 * math.sin(2.0 * w)))
        set_bone_rot_deg(arm, "Root", rx=1.8 * math.sin(2.0 * w), ry=4.5 * math.sin(w), rz=0.0)

        # Expressive fluid S-wave down spine
        set_bone_rot_deg(arm, "Spine_Head", rz=6.5 * math.sin(w + 0.55))
        set_bone_rot_deg(arm, "Spine_01",   rz=10.5 * math.sin(w - 0.15))
        set_bone_rot_deg(arm, "Spine_02",   rz=16.0 * math.sin(w - 0.75))
        set_bone_rot_deg(arm, "Spine_03",   rz=22.0 * math.sin(w - 1.35))
        set_bone_rot_deg(arm, "Tail_Root",  rz=28.0 * math.sin(w - 1.95))
        set_bone_rot_deg(arm, "Tail_Tip",   rz=35.0 * math.sin(w - 2.55))

        # Swept-back fluttering pectorals
        set_bone_rot_deg(arm, "Fin_Pec_L", rx=14.0 * math.sin(w + 0.2), ry=8.0 * math.cos(w), rz=12.0 + 16.0 * math.sin(w))
        set_bone_rot_deg(arm, "Fin_Pec_R", rx=14.0 * math.sin(w + 0.2), ry=-8.0 * math.cos(w), rz=-12.0 - 16.0 * math.sin(w))

        set_bone_rot_deg(arm, "Fin_Dorsal", rz=14.0 * math.sin(w - 1.0))
        set_bone_rot_deg(arm, "Barbel_L",   rx=-5.0 + 9.0 * math.sin(w - 0.3), rz=10.0 * math.sin(w - 0.4))
        set_bone_rot_deg(arm, "Barbel_R",   rx=-5.0 + 9.0 * math.sin(w - 0.3), rz=10.0 * math.sin(w - 0.4))

        key_all_bones(arm, frame)
    smooth_action_curves(act_swim)

    # --- 3) JUMB (Frames 1..46 -> 1.5s expressive playful leap out of water!) ---
    act_jumb = create_action_for_armature(arm, "jumb")

    # Keyframe table: (frame, z_pos, root_pitch, root_roll, spine_yaw_amp, spine_arch_pitch, pec_flare)
    # Note: bone Root points toward +Y; positive X rotation raises nose (-Y) upward in Blender!
    # Wait: verify right-hand rule around +X axis: thumb along +X, fingers curl +Y -> +Z, so -Y -> -Z!
    # Therefore: NEGATIVE rx tilts nose (-Y) UP (+Z); POSITIVE rx tilts nose (-Y) DOWN (-Z)!
    for frame in range(1, 47):
        t = (frame - 1) / 45.0  # 0..1
        reset_pose(arm)

        # Piece-wise smooth jump arc & attitude
        if frame <= 9:
            # Anticipation dip & coil
            k = (frame - 1) / 8.0
            s = math.sin(k * math.pi * 0.5)
            z_pos = -0.20 * s
            pitch = 16.0 * s        # nose dips down slightly (+rx -> -Y dips to -Z)
            roll = 6.0 * s
            coil = math.sin(k * math.pi * 0.85)
            arch = -5.0 * s         # slight upward head lift coil
            pec_flare = -16.0 * s   # tuck back preparing to burst
            yaw_wave = 22.0 * coil
            wig_phase = 0.0
        elif frame <= 37:
            # Parabolic airborne leap (peak z = +1.12 at frame 23!)
            k = (frame - 9) / 28.0  # 0..1
            arc = 4.0 * k * (1.0 - k)  # 0 -> 1.0 -> 0
            z_pos = -0.20 * (1.0 - k) + 1.15 * arc - 0.12 * (k ** 2)
            # Pitch: steep nose-up launch (-46 deg) -> level (0 at apex) -> nose-down dive (+42 deg)
            pitch = -48.0 * math.cos(k * math.pi)
            # Graceful playful twist roll over the top
            roll = 10.0 * math.sin(k * 2.0 * math.pi)
            # Cute dorsal-belly rainbow arch matching the jump parabola!
            arch = 16.0 * arc
            # Joyful flared pectoral wings mid-air!
            pec_flare = 24.0 * arc - 14.0 * (1.0 - arc)
            # Energetic joyful mid-air tail whip-wiggle
            wig_phase = k * 3.2 * math.pi
            yaw_wave = (26.0 * (1.0 - 0.35 * arc)) * math.sin(wig_phase)
        else:
            # Splashdown recovery settle back to rest pose at frame 46
            k = (frame - 37) / 9.0  # 0..1
            rem = (1.0 - k) ** 2
            z_pos = -0.12 * rem
            pitch = 22.0 * rem * math.cos(k * math.pi * 0.8)
            roll = -3.0 * rem
            arch = -3.0 * rem
            pec_flare = -8.0 * rem
            wig_phase = 3.2 * math.pi + k * 1.4 * math.pi
            yaw_wave = 16.0 * rem * math.sin(wig_phase)

        root = arm.pose.bones["Root"]
        root.location = Vector((0.0, 0.0, z_pos))
        set_bone_rot_deg(arm, "Root", rx=pitch, ry=roll, rz=0.0)

        # Follow-through arch down spine (smooth gentle rainbow curve along jump arc!)
        set_bone_rot_deg(arm, "Spine_Head", rx=-0.30 * arch, rz=-0.18 * yaw_wave)
        set_bone_rot_deg(arm, "Spine_01",   rx=0.20 * arch,  rz=0.35 * yaw_wave)
        set_bone_rot_deg(arm, "Spine_02",   rx=0.26 * arch,  rz=0.65 * yaw_wave)
        set_bone_rot_deg(arm, "Spine_03",   rx=0.28 * arch,  rz=0.95 * yaw_wave)
        set_bone_rot_deg(arm, "Tail_Root",  rx=0.26 * arch,  rz=1.22 * yaw_wave)
        set_bone_rot_deg(arm, "Tail_Tip",   rx=0.20 * arch,  rz=1.45 * yaw_wave)

        # Pectorals tuck on launch/dive and flare wide happily at apex
        set_bone_rot_deg(arm, "Fin_Pec_L", rx=10.0 * math.sin(wig_phase), rz=pec_flare)
        set_bone_rot_deg(arm, "Fin_Pec_R", rx=10.0 * math.sin(wig_phase), rz=-pec_flare)

        set_bone_rot_deg(arm, "Fin_Dorsal", rz=0.55 * yaw_wave)
        set_bone_rot_deg(arm, "Barbel_L",   rx=-12.0 * (z_pos > 0.1) + 8.0 * math.sin(wig_phase), rz=8.0 * math.sin(wig_phase))
        set_bone_rot_deg(arm, "Barbel_R",   rx=-12.0 * (z_pos > 0.1) + 8.0 * math.sin(wig_phase), rz=-8.0 * math.sin(wig_phase))

        key_all_bones(arm, frame)
    smooth_action_curves(act_jumb)

    # Push all 3 cleanly onto NLA tracks
    push_to_nla(arm, act_idle, 1)
    push_to_nla(arm, act_swim, 1)
    push_to_nla(arm, act_jumb, 1)

    # Clear active action so FBX exports ALL 3 NLA strips cleanly without duplicate take!
    arm.animation_data.action = None
    reset_pose(arm)
    print("[INFO] Built and pushed 3 NLA actions: idle, swim, jumb")
    return act_idle, act_swim, act_jumb


# ---------------------------------------------------------------------------
# Material Setup (Simple Principled BSDF for clean FBX + Cycles previews)
# ---------------------------------------------------------------------------
def build_material(img):
    mat = bpy.data.materials.new("KoiCartoon")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (420, 0)

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    bsdf.inputs["Roughness"].default_value = 0.34
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.55
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = 0.25
        bsdf.inputs["Coat Roughness"].default_value = 0.18

    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.location = (-240, 0)
    tex.image = img
    tex.extension = 'CLIP'

    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


# ---------------------------------------------------------------------------
# Headless Preview Rendering (Cycles CPU) & Contact Sheet Compositing
# ---------------------------------------------------------------------------
def setup_studio(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_adaptive_sampling = True
    try:
        scene.cycles.use_denoising = False  # Reliable & fast across headless CPU builds
    except Exception:
        pass
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 480
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.exposure = -0.35
    try:
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass

    # Bright soft pastel aqua-sky studio backdrop
    world = bpy.data.worlds.new("PreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.70, 0.88, 0.96, 1.0)
        bg.inputs["Strength"].default_value = 0.82

    # Soft 3-point lighting
    def add_area(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = Vector(loc)
        direction = Vector(target) - lo.location
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        return lo

    objs = [
        add_area("KeyLight",  (2.8, -3.2, 3.0), (0, 0.0, 0.0), 185.0, 3.0, (1.00, 0.97, 0.92)),
        add_area("FillLight", (-3.2, -1.8, 1.4), (0, 0.0, 0.0), 75.0,  3.8, (0.82, 0.93, 1.00)),
        add_area("RimLight",  (0.6, 3.5, 2.2),  (0, 0.1, 0.0), 125.0, 2.6, (1.00, 0.95, 0.90)),
    ]

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 48.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    objs.append(cam_obj)
    return cam_obj, objs


def aim_camera(cam_obj, loc, target, lens=48.0):
    cam_obj.data.lens = lens
    cam_obj.location = Vector(loc)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def load_png_rgba(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    # Flip vertically so row 0 is TOP of image for easy grid layout
    return arr.reshape((h, w, 4))[::-1, :, :].copy()


def save_png_rgba(arr_top_down, path):
    h, w, _ = arr_top_down.shape
    flipped = np.ascontiguousarray(arr_top_down[::-1, :, :])
    img = bpy.data.images.new("SheetTmp", width=w, height=h, alpha=True)
    img.pixels.foreach_set(flipped.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def render_sheet(scene, cam_obj, shots, cols, rows, out_path):
    cell_w, cell_h = scene.render.resolution_x, scene.render.resolution_y
    pad = 8
    sheet_w = cols * cell_w + (cols + 1) * pad
    sheet_h = rows * cell_h + (rows + 1) * pad
    sheet = np.ones((sheet_h, sheet_w, 4), dtype=np.float32)
    sheet[..., 0] = 0.88
    sheet[..., 1] = 0.94
    sheet[..., 2] = 0.97

    for idx, (label, cam_loc, cam_target, lens, pose_fn) in enumerate(shots):
        if pose_fn is not None:
            pose_fn()
        bpy.context.view_layer.update()
        aim_camera(cam_obj, cam_loc, cam_target, lens=lens)
        tmp = os.path.join(TMP_RENDER_DIR, f"shot_{idx}.png")
        scene.render.filepath = tmp
        bpy.ops.render.render(write_still=True)

        tile = load_png_rgba(tmp)
        draw_label(tile, label, 14, 14, scale=2)
        r = idx // cols
        c = idx % cols
        y0 = pad + r * (cell_h + pad)
        x0 = pad + c * (cell_w + pad)
        sheet[y0:y0 + cell_h, x0:x0 + cell_w, :] = tile

    save_png_rgba(sheet, out_path)
    print(f"[INFO] Saved preview sheet: {out_path}")


def main():
    # Clean default scene
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # 1) Generate cartoon Kohaku albedo texture
    tex_img = generate_texture(TEX_PATH, size=1024)
    mat = build_material(tex_img)

    # 2) Build cute cartoon koi mesh
    mesh_obj = build_koi_mesh(mat)

    # 3) Build armature & assign smooth analytical skin weights
    arm_obj = build_armature()
    assign_skin_weights(mesh_obj, arm_obj)

    # 4) Build 3 animations (idle, swim, jumb) and push to NLA
    act_idle, act_swim, act_jumb = build_animations(arm_obj)

    # 5) Save editable Blender source file
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[INFO] Saved Blender file: {BLEND_PATH}")

    # 6) Export clean FBX for Unity (select ONLY armature + mesh)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        use_armature_deform_only=True,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.05,
        path_mode='COPY',
        embed_textures=False,
    )
    print(f"[INFO] Exported FBX: {FBX_PATH}")

    # 7) Render studio turntable & animation pose contact sheets
    cam_obj, _ = setup_studio(scene)

    # Ensure NLA tracks muted when previewing specific actions directly
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = True

    def bind_pose():
        arm_obj.animation_data.action = None
        reset_pose(arm_obj)

    turntable_shots = [
        ("FRONT 3/4 VIEW", (1.90, -2.00, 0.65), (0.0, 0.04, 0.02), 50.0, bind_pose),
        ("SIDE PROFILE",   (2.90, 0.08, 0.10),  (0.0, 0.08, 0.02), 50.0, bind_pose),
        ("TOP-DOWN VIEW",  (0.00, 0.06, 3.10),  (0.0, 0.06, 0.00), 48.0, bind_pose),
        ("REAR 3/4 VIEW",  (-1.95, 2.00, 0.72), (0.0, 0.10, 0.02), 48.0, bind_pose),
    ]
    render_sheet(scene, cam_obj, turntable_shots, cols=2, rows=2, out_path=TURNTABLE_PATH)

    def pose_action(act, frame):
        def _fn():
            create_action_for_armature(arm_obj, act.name) if act is None else None
            arm_obj.animation_data.action = act
            if hasattr(arm_obj.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
                arm_obj.animation_data.action_slot = act.slots[0]
            scene.frame_set(frame)
        return _fn

    anim_shots = [
        ("IDLE (F16)",         (2.15, -1.75, 0.62), (0.0, 0.08, 0.04), 48.0, pose_action(act_idle, 16)),
        ("SWIM LEFT-S (F08)",  (0.00, 0.08, 3.15),  (0.0, 0.08, 0.00), 44.0, pose_action(act_swim, 8)),
        ("SWIM RIGHT-S (F23)", (0.00, 0.08, 3.15),  (0.0, 0.08, 0.00), 44.0, pose_action(act_swim, 23)),
        ("JUMB COIL (F07)",    (2.85, -0.45, 0.45), (0.0, 0.08, 0.02), 40.0, pose_action(act_jumb, 7)),
        ("JUMB APEX (F23)",    (3.65, -0.25, 0.90), (0.0, 0.10, 0.85), 34.0, pose_action(act_jumb, 23)),
        ("JUMB DIVE (F33)",    (3.35, -0.25, 0.55), (0.0, 0.08, 0.35), 36.0, pose_action(act_jumb, 33)),
    ]
    render_sheet(scene, cam_obj, anim_shots, cols=3, rows=2, out_path=ANIM_SHEET_PATH)

    print("[DONE] All KoiCartoon assets and preview renders completed!")


if __name__ == "__main__":
    main()
