"""
Generate a cute cartoon 3D underwater Cave model matching Assets/CarpFlow/Art/Gameplay/cave.png
and the stylized mobile casual aesthetic of KoiCartoon.fbx.

Exports:
  - Assets/CarpFlow/Models/CaveCartoon/CaveCartoon_Albedo.png   (1024x1024)
  - Assets/CarpFlow/Models/CaveCartoon/CaveCartoon_Emission.png (512x512)
  - Assets/CarpFlow/Models/CaveCartoon/CaveCartoon.fbx          (Unity-ready FBX)
  - Tools/CaveCartoon.blend                                     (Editable Blender source)
Preview render:
  - <ARTIFACT_DIR>/cave_turntable.png (2x2 studio sheet)

Run headless:
  "C:/Program Files/Blender Foundation/Blender 4.4/blender.exe" --background --python Tools/generate_cave_cartoon.py
"""

import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler
import numpy as np

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
PROJECT_ROOT = r"D:\ProjectLearn3D\Carp_Flow"
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "CarpFlow", "Models", "CaveCartoon")
ARTIFACT_DIR = r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792"

ALBEDO_PATH = os.path.join(OUT_DIR, "CaveCartoon_Albedo.png")
EMISSION_PATH = os.path.join(OUT_DIR, "CaveCartoon_Emission.png")
FBX_PATH = os.path.join(OUT_DIR, "CaveCartoon.fbx")
BLEND_PATH = os.path.join(PROJECT_ROOT, "Tools", "CaveCartoon.blend")
TURNTABLE_PATH = os.path.join(ARTIFACT_DIR, "cave_turntable.png")
TMP_RENDER_DIR = os.path.join(ARTIFACT_DIR, "scratch", "cave_renders")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)
os.makedirs(TMP_RENDER_DIR, exist_ok=True)

# ---------------------------------------------------------------------------
# UV Regions (u0, u1, v0, v1) - non-overlapping
# ---------------------------------------------------------------------------
UV_ROCK   = (0.02, 0.48, 0.52, 0.98)
UV_MOSS   = (0.52, 0.98, 0.52, 0.98)
UV_TUNNEL = (0.02, 0.48, 0.02, 0.48)
UV_WEED   = (0.52, 0.78, 0.02, 0.48)
UV_BUBBLE = (0.81, 0.98, 0.04, 0.24)

# ---------------------------------------------------------------------------
# Deterministic pseudo-noise helpers
# ---------------------------------------------------------------------------
def hash2(ix, iy, seed=0):
    n = math.sin(ix * 127.1 + iy * 311.7 + seed * 74.7) * 43758.5453123
    return n - math.floor(n)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def value_noise(u, v, freq, seed=0):
    x = u * freq
    y = v * freq
    ix = np.floor(x)
    iy = np.floor(y)
    fx = x - ix
    fy = y - iy
    sx = fx * fx * (3.0 - 2.0 * fx)
    sy = fy * fy * (3.0 - 2.0 * fy)

    def h(a, b):
        s = np.sin(a * 127.1 + b * 311.7 + seed * 74.7) * 43758.5453
        return s - np.floor(s)

    n00 = h(ix, iy)
    n10 = h(ix + 1, iy)
    n01 = h(ix, iy + 1)
    n11 = h(ix + 1, iy + 1)
    nx0 = n00 * (1.0 - sx) + n10 * sx
    nx1 = n01 * (1.0 - sx) + n11 * sx
    return nx0 * (1.0 - sy) + nx1 * sy


def fbm(u, v, seed=0):
    val = 0.50 * value_noise(u, v, 6.0, seed)
    val += 0.28 * value_noise(u, v, 13.0, seed + 11)
    val += 0.14 * value_noise(u, v, 27.0, seed + 29)
    val += 0.08 * value_noise(u, v, 53.0, seed + 47)
    return np.clip(val, 0.0, 1.0)


def save_rgba(arr_bottom_up, path):
    h, w, _ = arr_bottom_up.shape
    img = bpy.data.images.new("TmpTex", width=w, height=h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(arr_bottom_up, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def generate_textures():
    """Paint stylized cartoon Albedo (1024) and Emission (512) atlases."""
    size = 1024
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = xx / (size - 1.0)
    v = yy / (size - 1.0)

    albedo = np.ones((size, size, 4), dtype=np.float32)
    # Fill neutral dark slate background for safe mip padding
    albedo[..., 0] = 0.24
    albedo[..., 1] = 0.34
    albedo[..., 2] = 0.33

    # --- 1) ROCK region: cool slate-green stone matching cave.png ---
    u0, u1, v0, v1 = UV_ROCK
    mask = (u >= u0 - 0.02) & (u <= u1 + 0.02) & (v >= v0 - 0.02) & (v <= v1 + 0.02)
    lu = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
    lv = np.clip((v - v0) / (v1 - v0), 0.0, 1.0)

    n1 = fbm(lu, lv, seed=3)
    n2 = value_noise(lu, lv, 9.0, seed=17)
    # Soft cartoon color bands (crevice -> mid slate -> highlight edge)
    tone = 0.28 + 0.44 * lv + 0.26 * (n1 - 0.5)
    # Subtle painterly chunk facets
    chunk = smoothstep(0.42, 0.58, n2)
    tone = tone + 0.08 * (chunk - 0.5)
    tone = np.clip(tone, 0.0, 1.0)

    r_dark = np.array([0.16, 0.25, 0.26], dtype=np.float32)
    r_mid  = np.array([0.31, 0.45, 0.41], dtype=np.float32)
    r_lite = np.array([0.48, 0.62, 0.53], dtype=np.float32)

    low_w = smoothstep(0.0, 0.55, tone)
    hi_w  = smoothstep(0.50, 0.96, tone)
    rock_col = (
        r_dark[None, None, :] * (1.0 - low_w[..., None])
        + r_mid[None, None, :] * low_w[..., None]
    )
    rock_col = rock_col * (1.0 - hi_w[..., None]) + r_lite[None, None, :] * hi_w[..., None]

    # Cute subtle mossy speckles near upper stone edges
    moss_speck = smoothstep(0.62, 0.85, lv) * smoothstep(0.60, 0.78, fbm(lu, lv, seed=91))
    speck_col = np.array([0.32, 0.58, 0.22], dtype=np.float32)
    rock_col = rock_col * (1.0 - 0.35 * moss_speck[..., None]) + speck_col[None, None, :] * (0.35 * moss_speck[..., None])

    albedo[mask, :3] = rock_col[mask]

    # --- 2) MOSS region: vibrant spring-green cartoon cushions ---
    u0, u1, v0, v1 = UV_MOSS
    mask = (u >= u0 - 0.02) & (u <= u1 + 0.02) & (v >= v0 - 0.02) & (v <= v1 + 0.02)
    lu = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
    lv = np.clip((v - v0) / (v1 - v0), 0.0, 1.0)

    mn = fbm(lu, lv, seed=21)
    mt = np.clip(0.22 + 0.58 * lv + 0.26 * (mn - 0.5), 0.0, 1.0)
    m_dark = np.array([0.14, 0.35, 0.14], dtype=np.float32)
    m_mid  = np.array([0.30, 0.59, 0.18], dtype=np.float32)
    m_lite = np.array([0.55, 0.79, 0.24], dtype=np.float32)

    ml = smoothstep(0.0, 0.52, mt)
    mh = smoothstep(0.55, 0.96, mt)
    moss_col = m_dark[None, None, :] * (1.0 - ml[..., None]) + m_mid[None, None, :] * ml[..., None]
    moss_col = moss_col * (1.0 - mh[..., None]) + m_lite[None, None, :] * mh[..., None]

    # Soft round dappled highlight tufts
    tuft = smoothstep(0.58, 0.80, value_noise(lu, lv, 12.0, seed=55)) * smoothstep(0.35, 0.75, lv)
    moss_col = moss_col + tuft[..., None] * np.array([0.07, 0.09, 0.02], dtype=np.float32)
    albedo[mask, :3] = np.clip(moss_col[mask], 0.0, 1.0)

    # --- 3) TUNNEL region: deep navy -> luminous underwater cyan core ---
    u0, u1, v0, v1 = UV_TUNNEL
    mask = (u >= u0 - 0.02) & (u <= u1 + 0.02) & (v >= v0 - 0.02) & (v <= v1 + 0.02)
    lu = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
    lv = np.clip((v - v0) / (v1 - v0), 0.0, 1.0)

    dist = np.sqrt((lu - 0.5) ** 2 + (lv - 0.52) ** 2) * 2.0
    glow = np.clip(1.0 - smoothstep(0.08, 0.96, dist), 0.0, 1.0)
    glow_pow = glow ** 1.45
    t_edge = np.array([0.03, 0.07, 0.14], dtype=np.float32)
    t_mid  = np.array([0.05, 0.25, 0.44], dtype=np.float32)
    t_core = np.array([0.22, 0.76, 0.94], dtype=np.float32)

    tm = smoothstep(0.0, 0.55, glow)
    tc = smoothstep(0.45, 0.98, glow_pow)
    tun_col = t_edge[None, None, :] * (1.0 - tm[..., None]) + t_mid[None, None, :] * tm[..., None]
    tun_col = tun_col * (1.0 - tc[..., None]) + t_core[None, None, :] * tc[..., None]

    # Subtle caustic ring ripple inside cave glow
    caustic = np.sin(dist * 18.0) * 0.5 + 0.5
    tun_col += (caustic * glow * 0.06)[..., None] * np.array([0.3, 0.8, 1.0], dtype=np.float32)
    albedo[mask, :3] = np.clip(tun_col[mask], 0.0, 1.0)

    # --- 4) WEED region: underwater kelp gradient ---
    u0, u1, v0, v1 = UV_WEED
    mask = (u >= u0 - 0.02) & (u <= u1 + 0.02) & (v >= v0 - 0.02) & (v <= v1 + 0.02)
    lu = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
    lv = np.clip((v - v0) / (v1 - v0), 0.0, 1.0)

    w_base = np.array([0.10, 0.30, 0.18], dtype=np.float32)
    w_mid  = np.array([0.22, 0.54, 0.22], dtype=np.float32)
    w_tip  = np.array([0.46, 0.76, 0.28], dtype=np.float32)
    wl = smoothstep(0.0, 0.55, lv)
    wh = smoothstep(0.58, 1.0, lv)
    weed_col = w_base[None, None, :] * (1.0 - wl[..., None]) + w_mid[None, None, :] * wl[..., None]
    weed_col = weed_col * (1.0 - wh[..., None]) + w_tip[None, None, :] * wh[..., None]
    # Center blade vein highlight
    vein = np.exp(-((lu - 0.5) / 0.14) ** 2) * 0.10
    weed_col += vein[..., None] * np.array([0.4, 0.8, 0.25], dtype=np.float32)
    albedo[mask, :3] = np.clip(weed_col[mask], 0.0, 1.0)

    # --- 5) BUBBLE region: glossy cyan-white bubble ---
    u0, u1, v0, v1 = UV_BUBBLE
    mask = (u >= u0 - 0.02) & (u <= u1 + 0.02) & (v >= v0 - 0.02) & (v <= v1 + 0.02)
    lu = np.clip((u - u0) / (u1 - u0), 0.0, 1.0)
    lv = np.clip((v - v0) / (v1 - v0), 0.0, 1.0)

    bd = np.sqrt((lu - 0.5) ** 2 + (lv - 0.5) ** 2) * 2.0
    rim = smoothstep(0.30, 0.95, bd)
    spec = np.exp(-(((lu - 0.34) / 0.14) ** 2 + ((lv - 0.68) / 0.14) ** 2))
    b_core = np.array([0.42, 0.88, 0.98], dtype=np.float32)
    b_rim  = np.array([0.78, 0.98, 1.00], dtype=np.float32)
    bub_col = b_core[None, None, :] * (1.0 - rim[..., None]) + b_rim[None, None, :] * rim[..., None]
    bub_col = bub_col * (1.0 - spec[..., None]) + np.array([1.0, 1.0, 1.0], dtype=np.float32)[None, None, :] * spec[..., None]
    albedo[mask, :3] = np.clip(bub_col[mask], 0.0, 1.0)

    save_rgba(albedo, ALBEDO_PATH)
    print(f"[INFO] Saved Albedo: {ALBEDO_PATH}")

    # --- Emission atlas (512x512): cyan tunnel glow + bright bubbles ---
    es = 512
    ey, ex = np.mgrid[0:es, 0:es].astype(np.float32)
    eu = ex / (es - 1.0)
    ev = ey / (es - 1.0)
    emis = np.zeros((es, es, 4), dtype=np.float32)
    emis[..., 3] = 1.0

    u0, u1, v0, v1 = UV_TUNNEL
    tmask = (eu >= u0) & (eu <= u1) & (ev >= v0) & (ev <= v1)
    tlu = np.clip((eu - u0) / (u1 - u0), 0.0, 1.0)
    tlv = np.clip((ev - v0) / (v1 - v0), 0.0, 1.0)
    td = np.sqrt((tlu - 0.5) ** 2 + (tlv - 0.52) ** 2) * 2.0
    tg = np.clip(1.0 - smoothstep(0.05, 0.86, td), 0.0, 1.0) ** 1.5
    emis[tmask, 0] = tg[tmask] * 0.16
    emis[tmask, 1] = tg[tmask] * 0.72
    emis[tmask, 2] = tg[tmask] * 0.96

    u0, u1, v0, v1 = UV_BUBBLE
    bmask = (eu >= u0) & (eu <= u1) & (ev >= v0) & (ev <= v1)
    emis[bmask, 0] = 0.25
    emis[bmask, 1] = 0.65
    emis[bmask, 2] = 0.78

    save_rgba(emis, EMISSION_PATH)
    print(f"[INFO] Saved Emission: {EMISSION_PATH}")

    img_albedo = bpy.data.images.load(ALBEDO_PATH)
    img_albedo.colorspace_settings.name = 'sRGB'
    img_emis = bpy.data.images.load(EMISSION_PATH)
    img_emis.colorspace_settings.name = 'sRGB'
    return img_albedo, img_emis


# ---------------------------------------------------------------------------
# Mesh / UV helpers
# ---------------------------------------------------------------------------
def map_verts_uv(bm, faces, uv_layer, region, fn):
    u0, u1, v0, v1 = region
    for f in faces:
        for loop in f.loops:
            lu, lv = fn(loop.vert.co)
            lu = max(0.02, min(0.98, lu))
            lv = max(0.02, min(0.98, lv))
            loop[uv_layer].uv = (u0 + lu * (u1 - u0), v0 + lv * (v1 - v0))


def add_cartoon_rock(bm, uv_layer, center, scale_vec, rot_euler, seed,
                     subdivisions=2, uv_region=UV_ROCK, flat_bottom=True):
    """Add a plump stylized faceted-then-smoothed cartoon boulder."""
    rng = random.Random(seed)
    res = bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
    verts = res["verts"]
    faces = list({f for v in verts for f in v.link_faces})

    # Random smooth harmonic planes for charming chunky rock lobes
    dirs = []
    for _ in range(5):
        vec = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.8, 1.0))).normalized()
        dirs.append((vec, rng.uniform(0.08, 0.16), rng.uniform(0.0, 6.28)))

    rot_mat = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    sx, sy, sz = scale_vec

    for v in verts:
        p = v.co.copy()
        disp = 1.0
        for dvec, amp, ph in dirs:
            dp = p.dot(dvec)
            # Soft rock facet flattening
            if dp > 0.62:
                p -= dvec * (dp - 0.62) * 0.42
            disp += amp * math.sin(dp * 3.1 + ph) * 0.45
        p *= disp
        p.x *= sx
        p.y *= sy
        p.z *= sz
        if flat_bottom and p.z < -sz * 0.42:
            p.z = -sz * 0.42 + (p.z + sz * 0.42) * 0.12
        p = (rot_mat @ p) + Vector(center)
        if flat_bottom and p.z < 0.0:
            p.z = 0.0
        v.co = p

    # Compute local height normalization for nice bottom-dark -> top-bright stone shading
    zs = [v.co.z for v in verts]
    zmin, zmax = min(zs), max(zs)
    zr = max(0.05, zmax - zmin)

    def uv_fn(co):
        ang = (math.atan2(co.y - center[1], co.x - center[0]) / (2.0 * math.pi)) + 0.5
        lv = (co.z - zmin) / zr
        return ang, lv

    map_verts_uv(bm, faces, uv_layer, uv_region, uv_fn)
    for f in faces:
        f.smooth = True
    return verts, faces


def add_moss_cushion(bm, uv_layer, center, rx, ry, rz, rot_euler, seed):
    """Add a plump smoothly-scalloped cartoon moss pillow hugging rock surfaces."""
    rng = random.Random(seed)
    res = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    verts = res["verts"]
    faces = list({f for v in verts for f in v.link_faces})
    rot_mat = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    lobe_n = rng.randint(5, 7)
    lobe_ph = rng.uniform(0.0, 6.28)

    for v in verts:
        p = v.co.copy()
        ang = math.atan2(p.y, p.x)
        # Gentle organic scallop (never pointy pentagonal corners)
        scallop = 1.0 + 0.085 * math.sin(ang * lobe_n + lobe_ph)
        if p.z < 0.0:
            p.z *= 0.45  # sink nicely into stone dome
        else:
            p.z = math.pow(p.z, 0.88) * 1.12
        p.x *= rx * scallop
        p.y *= ry * scallop
        p.z *= rz
        v.co = (rot_mat @ p) + Vector(center)

    zs = [v.co.z for v in verts]
    zmin, zmax = min(zs), max(zs)
    zr = max(0.04, zmax - zmin)

    def uv_fn(co):
        ang = (math.atan2(co.y - center[1], co.x - center[0]) / (2.0 * math.pi)) + 0.5
        lv = (co.z - zmin) / zr
        return ang, lv

    map_verts_uv(bm, faces, uv_layer, UV_MOSS, uv_fn)
    for f in faces:
        f.smooth = True


def add_seaweed_blade(bm, uv_layer, base_pos, yaw, tilt, height, width, sway_amp, phase):
    """Add a smooth S-curved double-sided-thickness cartoon seaweed blade."""
    segs = 7
    rings = []
    rot_z = Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Rotation(tilt, 4, 'X')

    for i in range(segs + 1):
        t = i / segs
        w = width * math.sin(math.pow(1.0 - t, 0.75) * math.pi * 0.5) * (0.45 + 0.55 * (1.0 - t * 0.65))
        if i == 0:
            w = width * 0.58
        if i == segs:
            w = 0.004
        thick = max(0.004, w * 0.36)
        sx = math.sin(t * math.pi * 1.65 + phase) * sway_amp * t
        sy = math.cos(t * math.pi * 0.9 + phase) * sway_amp * 0.32 * t
        z = t * height

        local_pts = [
            Vector((-w, 0.0, 0.0)),
            Vector((0.0, -thick, 0.0)),
            Vector((w, 0.0, 0.0)),
            Vector((0.0, thick, 0.0)),
        ]
        ring = []
        for lp in local_pts:
            wp = Vector(base_pos) + (rot_z @ (lp + Vector((sx, sy, z))))
            ring.append(bm.verts.new(wp))
        rings.append((t, ring))

    faces = []
    for i in range(segs):
        t0, r0 = rings[i]
        t1, r1 = rings[i + 1]
        for j in range(4):
            jn = (j + 1) % 4
            f = bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
            f.smooth = True
            u_a = j / 4.0
            u_b = (j + 1) / 4.0
            u0, u1, v0, v1 = UV_WEED
            f.loops[0][uv_layer].uv = (u0 + u_a * (u1 - u0), v0 + t0 * (v1 - v0))
            f.loops[1][uv_layer].uv = (u0 + u_b * (u1 - u0), v0 + t0 * (v1 - v0))
            f.loops[2][uv_layer].uv = (u0 + u_b * (u1 - u0), v0 + t1 * (v1 - v0))
            f.loops[3][uv_layer].uv = (u0 + u_a * (u1 - u0), v0 + t1 * (v1 - v0))
            faces.append(f)


def add_bubble(bm, uv_layer, center, radius):
    res = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=radius)
    verts = res["verts"]
    faces = list({f for v in verts for f in v.link_faces})
    for v in verts:
        v.co += Vector(center)

    def uv_fn(co):
        rel = (co - Vector(center)) / max(1e-5, radius)
        return rel.x * 0.45 + 0.5, rel.z * 0.45 + 0.5

    map_verts_uv(bm, faces, uv_layer, UV_BUBBLE, uv_fn)
    for f in faces:
        f.smooth = True


def build_cave_mesh(mat):
    """
    Build the full cartoon underwater Cave mesh:
      - Upright (+Z up), base flat at Z = 0, arched entrance facing -Y
      - True hollowed arched interior with glowing cyan back wall
      - Framed by chunky stone voussoirs, perimeter rocks, moss pillows, seaweed & bubbles
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # 1) Main hollowed rock dome (U-shaped shell curving cleanly around the open -Y mouth)
    # Constructed from polar arch bands around the Y tunnel axis so the mouth is 100% open & clean!
    rx_outer, rz_outer = 0.74, 0.90
    depth_back = 0.72
    front_y = -0.44
    n_arc = 28      # smooth rounded cross-section
    n_depth = 14    # smooth rounded front-to-back dome

    outer_rings = []
    inner_rings = []

    for di in range(n_depth + 1):
        td = di / n_depth  # 0 = front arch rim, 1 = rear center pole
        y = front_y + td * (depth_back - front_y)

        # Smooth rounded dome envelope (gentle rounded lip at td=0 too)
        dome_env = math.pow(max(0.0, 1.0 - td * td * 0.94), 0.55)
        front_bulge = 1.0 + 0.10 * math.sin(td * math.pi)
        orx = rx_outer * dome_env * front_bulge
        orz = rz_outer * dome_env * (1.0 + 0.06 * math.sin(td * math.pi))

        # Inner glowing tunnel shrinks gracefully to a closed center
        tun_env = math.pow(max(0.0, 1.0 - td * td * 0.98), 0.65)
        irx = 0.38 * tun_env
        irz = 0.58 * tun_env

        iy = front_y + 0.03 + td * (0.42 - (front_y + 0.03))

        oring = []
        iring = []
        for ai in range(n_arc + 1):
            ta = ai / n_arc
            ang = ta * math.pi
            ca = math.cos(ang)
            sa = math.sin(ang)

            wob = 1.0 + 0.032 * math.sin(ang * 5.0 + td * 4.0) + 0.022 * math.cos(ang * 7.0 - td * 5.0)
            if di == n_depth:
                ov = bm.verts.new(Vector((0.0, depth_back, 0.22)))
                iv = bm.verts.new(Vector((0.0, 0.43, 0.24)))
            else:
                ox = ca * orx * wob
                oz = max(0.0, sa * orz * wob)
                oy = y - (0.04 * math.sin(ang)) * (1.0 - td)
                ov = bm.verts.new(Vector((ox, oy, oz)))

                iwob = 1.0 + 0.022 * math.sin(ang * 6.0 + td * 3.0)
                ix = ca * irx * iwob
                iz = max(0.0, sa * irz * iwob)
                iv = bm.verts.new(Vector((ix, iy, iz)))
            oring.append(ov)
            iring.append(iv)
        outer_rings.append((td, oring))
        inner_rings.append((td, iring))

    # Connect outer rock shell
    u0, u1, v0, v1 = UV_ROCK
    for di in range(n_depth):
        td0, r0 = outer_rings[di]
        td1, r1 = outer_rings[di + 1]
        for ai in range(n_arc):
            try:
                f = bm.faces.new((r0[ai], r0[ai + 1], r1[ai + 1], r1[ai]))
                f.smooth = True
                for loop in f.loops:
                    co = loop.vert.co
                    lu = (co.x / 1.55) + 0.5
                    lv = co.z / 1.02
                    loop[uv_layer].uv = (
                        u0 + max(0.02, min(0.98, lu)) * (u1 - u0),
                        v0 + max(0.02, min(0.98, lv)) * (v1 - v0),
                    )
            except ValueError:
                pass

    # Connect inner glowing tunnel (flipped winding so normals face inward toward viewer!)
    tu0, tu1, tv0, tv1 = UV_TUNNEL
    for di in range(n_depth):
        td0, r0 = inner_rings[di]
        td1, r1 = inner_rings[di + 1]
        for ai in range(n_arc):
            try:
                f = bm.faces.new((r0[ai], r1[ai], r1[ai + 1], r0[ai + 1]))
                f.smooth = True
                for loop in f.loops:
                    co = loop.vert.co
                    # Map back core to center of UV_TUNNEL (bright cyan glow), rim to dark navy
                    lu = 0.5 + (co.x / 0.80) * 0.45
                    lv = 0.52 + ((co.z - 0.24) / 0.65) * 0.42
                    # Brighten deeper inside the tunnel
                    t_back = max(0.0, min(1.0, (co.y - front_y) / 0.90))
                    lu = 0.5 + (lu - 0.5) * (1.0 - 0.72 * t_back)
                    lv = 0.52 + (lv - 0.52) * (1.0 - 0.72 * t_back)
                    loop[uv_layer].uv = (
                        tu0 + max(0.02, min(0.98, lu)) * (tu1 - tu0),
                        tv0 + max(0.02, min(0.98, lv)) * (tv1 - tv0),
                    )
            except ValueError:
                pass

    # Connect thick front arch ring face (outer front rim -> inner front rim)
    _, r_out = outer_rings[0]
    _, r_in = inner_rings[0]
    for ai in range(n_arc):
        try:
            f = bm.faces.new((r_out[ai], r_in[ai], r_in[ai + 1], r_out[ai + 1]))
            f.smooth = True
            for loop in f.loops:
                co = loop.vert.co
                lu = (co.x / 1.50) + 0.5
                lv = co.z / 0.98
                loop[uv_layer].uv = (
                    u0 + max(0.02, min(0.98, lu)) * (u1 - u0),
                    v0 + max(0.02, min(0.98, lv)) * (v1 - v0),
                )
        except ValueError:
            pass

    # Solid glowing backwall disc INSIDE the tunnel (placed at y=0.22 so it cleanly covers the pinch)
    back_center = bm.verts.new(Vector((0.0, 0.22, 0.28)))
    back_ring = []
    n_b = 24
    for bi in range(n_b):
        ang = (bi / n_b) * 2.0 * math.pi
        bx = math.cos(ang) * 0.44
        bz = max(0.0, 0.26 + math.sin(ang) * 0.46)
        back_ring.append(bm.verts.new(Vector((bx, 0.26, bz))))
    back_faces = []
    for bi in range(n_b):
        bn = (bi + 1) % n_b
        bf_glow = bm.faces.new((back_center, back_ring[bi], back_ring[bn]))
        bf_glow.smooth = True
        bf_glow.loops[0][uv_layer].uv = (tu0 + 0.50 * (tu1 - tu0), tv0 + 0.52 * (tv1 - tv0))
        ang0 = (bi / n_b) * 2.0 * math.pi
        ang1 = (bn / n_b) * 2.0 * math.pi
        bf_glow.loops[1][uv_layer].uv = (tu0 + (0.50 + 0.42 * math.cos(ang0)) * (tu1 - tu0), tv0 + (0.52 + 0.42 * math.sin(ang0)) * (tv1 - tv0))
        bf_glow.loops[2][uv_layer].uv = (tu0 + (0.50 + 0.42 * math.cos(ang1)) * (tu1 - tu0), tv0 + (0.52 + 0.42 * math.sin(ang1)) * (tv1 - tv0))
        back_faces.append(bf_glow)

    # Inner cave floor slab (tucked cleanly inside the opening)
    floor_verts = [
        bm.verts.new(Vector((-0.38, front_y + 0.03, 0.008))),
        bm.verts.new(Vector(( 0.38, front_y + 0.03, 0.008))),
        bm.verts.new(Vector(( 0.34, 0.30, 0.008))),
        bm.verts.new(Vector((-0.34, 0.30, 0.008))),
    ]
    ff = bm.faces.new(floor_verts)
    ff.smooth = False
    ff.loops[0][uv_layer].uv = (tu0 + 0.14 * (tu1 - tu0), tv0 + 0.12 * (tv1 - tv0))
    ff.loops[1][uv_layer].uv = (tu0 + 0.86 * (tu1 - tu0), tv0 + 0.12 * (tv1 - tv0))
    ff.loops[2][uv_layer].uv = (tu0 + 0.58 * (tu1 - tu0), tv0 + 0.50 * (tv1 - tv0))
    ff.loops[3][uv_layer].uv = (tu0 + 0.42 * (tu1 - tu0), tv0 + 0.50 * (tv1 - tv0))

    # Outer dark slate stone sill backing under rear dome (Z=0)
    back_outer_ring = [bm.verts.new(Vector((math.cos(t * math.pi) * 0.72, front_y + 0.04 + math.sin(t * math.pi) * 1.12, 0.0))) for t in [i / 9.0 for i in range(10)]]
    try:
        bf = bm.faces.new(back_outer_ring[::-1])
        for loop in bf.loops:
            loop[uv_layer].uv = (u0 + 0.10 * (u1 - u0), v0 + 0.08 * (v1 - v0))
    except ValueError:
        pass

    # 2) Chunky Arch Voussoir & Pillar Boulders framing the entrance mouth clearly!
    #    Positioned around radius >= 0.44 so the dark glowing cave mouth stays wide open.
    voussoirs = [
        # (x, y, z, scale(x,y,z), rot_euler, seed)
        # Crown keystone & upper brow
        ( 0.00, -0.50, 0.65, (0.21, 0.16, 0.15), (0.12,  0.00,  0.04), 101),
        (-0.24, -0.49, 0.60, (0.18, 0.15, 0.14), (0.10, -0.35,  0.12), 102),
        ( 0.24, -0.49, 0.60, (0.18, 0.15, 0.14), (0.10,  0.35, -0.12), 103),
        # Mid-arch stones
        (-0.42, -0.47, 0.42, (0.18, 0.16, 0.17), (0.06, -0.25,  0.22), 104),
        ( 0.42, -0.47, 0.42, (0.18, 0.16, 0.17), (0.06,  0.25, -0.22), 105),
        # Sturdy side pillars framing the opening
        (-0.48, -0.45, 0.20, (0.20, 0.19, 0.24), (0.04, -0.08,  0.18), 106),
        ( 0.48, -0.45, 0.20, (0.20, 0.19, 0.24), (0.04,  0.08, -0.18), 107),
        # Cute front threshold corner stones
        (-0.46, -0.58, 0.08, (0.16, 0.13, 0.11), (0.08,  0.05,  0.30), 108),
        ( 0.46, -0.58, 0.08, (0.16, 0.13, 0.11), (0.08, -0.05, -0.30), 109),
    ]
    for cx, cy, cz, sc, rt, sd in voussoirs:
        add_cartoon_rock(bm, uv_layer, (cx, cy, cz), sc, rt, sd, subdivisions=2, flat_bottom=True)

    # 3) Dome shoulder & flank accent boulders + cute scattered pebbles at base
    flank_rocks = [
        (-0.66, -0.22, 0.22, (0.20, 0.22, 0.24), (0.0,  0.12,  0.35), 201),
        ( 0.66, -0.22, 0.22, (0.20, 0.22, 0.24), (0.0, -0.12, -0.35), 202),
        (-0.68,  0.12, 0.18, (0.22, 0.24, 0.22), (0.1,  0.18,  0.10), 203),
        ( 0.68,  0.12, 0.18, (0.22, 0.24, 0.22), (0.1, -0.18, -0.10), 204),
        (-0.48,  0.48, 0.18, (0.24, 0.20, 0.22), (-0.1, 0.10,  0.55), 205),
        ( 0.48,  0.48, 0.18, (0.24, 0.20, 0.22), (-0.1,-0.10, -0.55), 206),
        ( 0.00,  0.58, 0.20, (0.28, 0.20, 0.24), (-0.15, 0.0,  0.08), 207),
        # Upper chunky dome cap stones for silhouette charm
        (-0.34, -0.12, 0.72, (0.24, 0.24, 0.16), (0.15, -0.22, 0.2),  208),
        ( 0.34, -0.10, 0.72, (0.24, 0.24, 0.16), (0.15,  0.22,-0.2),  209),
        ( 0.00,  0.06, 0.84, (0.30, 0.28, 0.16), (0.05,  0.00, 0.1),  210),
        # Scattered base pebbles (grounded cleanly on Z=0)
        (-0.78, -0.46, 0.06, (0.12, 0.10, 0.09), (0.0, 0.0, 0.4), 301),
        (-0.88, -0.34, 0.04, (0.07, 0.06, 0.05), (0.0, 0.0, 0.9), 302),
        ( 0.78, -0.46, 0.06, (0.12, 0.10, 0.09), (0.0, 0.0,-0.4), 303),
        ( 0.88, -0.30, 0.04, (0.08, 0.06, 0.05), (0.0, 0.0, 1.2), 304),
        (-0.28, -0.66, 0.035,(0.08, 0.06, 0.045),(0.0, 0.0, 0.2), 305),
        ( 0.30, -0.67, 0.035,(0.09, 0.06, 0.045),(0.0, 0.0,-0.3), 306),
    ]
    for cx, cy, cz, sc, rt, sd in flank_rocks:
        add_cartoon_rock(bm, uv_layer, (cx, cy, cz), sc, rt, sd, subdivisions=2, flat_bottom=True)

    # 4) Puffy Cartoon Moss Cushions draped cleanly across crown, brows & rock ledges
    moss_pads = [
        # Crown pillow (sunk snugly into top dome)
        ( 0.00,  0.04, 0.88, 0.36, 0.32, 0.16, ( 0.04,  0.00,  0.10), 401),
        (-0.29, -0.06, 0.78, 0.27, 0.24, 0.13, ( 0.14, -0.36,  0.22), 402),
        ( 0.29, -0.06, 0.78, 0.27, 0.24, 0.13, ( 0.14,  0.36, -0.22), 403),
        # Arch brow cushions (snug & plump right above the opening)
        ( 0.00, -0.44, 0.74, 0.24, 0.17, 0.11, ( 0.48,  0.00,  0.00), 404),
        (-0.29, -0.42, 0.68, 0.19, 0.15, 0.10, ( 0.42, -0.38,  0.12), 405),
        ( 0.29, -0.42, 0.68, 0.19, 0.15, 0.10, ( 0.42,  0.38, -0.12), 406),
        # Side shoulder cushions
        (-0.56, -0.26, 0.48, 0.21, 0.19, 0.11, ( 0.15, -0.68,  0.35), 407),
        ( 0.56, -0.26, 0.48, 0.21, 0.19, 0.11, ( 0.15,  0.68, -0.35), 408),
        (-0.60,  0.12, 0.37, 0.20, 0.22, 0.11, (-0.10, -0.58,  0.25), 409),
        ( 0.60,  0.12, 0.37, 0.20, 0.22, 0.11, (-0.10,  0.58, -0.25), 410),
        # Rear mossy slope
        ( 0.00,  0.36, 0.66, 0.34, 0.28, 0.14, (-0.50,  0.00,  0.00), 411),
        (-0.34,  0.32, 0.54, 0.22, 0.20, 0.11, (-0.42, -0.40,  0.15), 412),
        ( 0.34,  0.32, 0.54, 0.22, 0.20, 0.11, (-0.42,  0.40, -0.15), 413),
        # Front lower moss tufts beside pillars
        (-0.50, -0.49, 0.34, 0.14, 0.12, 0.07, ( 0.35, -0.25,  0.20), 414),
        ( 0.50, -0.49, 0.34, 0.14, 0.12, 0.07, ( 0.35,  0.25, -0.20), 415),
    ]
    for cx, cy, cz, rx, ry, rz, rt, sd in moss_pads:
        add_moss_cushion(bm, uv_layer, (cx, cy, cz), rx, ry, rz, rt, sd)

    # 5) Waving cartoon underwater seaweed tufts
    tufts = [
        # (base_pos, yaw_base, blades_count, height, sway)
        ((-0.72, -0.42, 0.04),  0.40, 3, 0.34, 0.07),
        (( 0.72, -0.42, 0.04), -0.40, 3, 0.34, 0.07),
        ((-0.78, -0.05, 0.08),  0.25, 3, 0.42, 0.08),
        (( 0.78, -0.05, 0.08), -0.25, 3, 0.42, 0.08),
        ((-0.44, -0.02, 0.84),  0.20, 2, 0.22, 0.05),
        (( 0.44, -0.02, 0.84), -0.20, 2, 0.22, 0.05),
        ((-0.14,  0.08, 1.00),  0.10, 3, 0.18, 0.04),
        (( 0.18,  0.06, 0.99), -0.15, 2, 0.16, 0.04),
        (( 0.00,  0.62, 0.14),  0.00, 3, 0.32, 0.06),
    ]
    for tidx, (bp, yb, nblades, h, sw) in enumerate(tufts):
        for bi in range(nblades):
            off = (bi - (nblades - 1) * 0.5)
            yaw = yb + off * 0.65 + tidx * 0.18
            tilt = 0.22 + abs(off) * 0.16
            bpos = (bp[0] + off * 0.045, bp[1] + abs(off) * 0.015, bp[2])
            add_seaweed_blade(
                bm, uv_layer, bpos, yaw, tilt,
                h * (0.82 + 0.28 * (bi % 2)),
                0.040, sw, phase=tidx * 1.3 + bi * 0.9
            )

    # 6) Cute floating cartoon bubbles around the cave arch mouth
    bubbles = [
        ((-0.26, -0.56, 0.50), 0.036),
        ((-0.22, -0.58, 0.59), 0.024),
        (( 0.24, -0.55, 0.46), 0.032),
        (( 0.29, -0.57, 0.55), 0.020),
        (( 0.20, -0.53, 0.37), 0.018),
        ((-0.16, -0.49, 0.30), 0.020),
        (( 0.06, -0.42, 0.48), 0.026),
    ]
    for bc, br in bubbles:
        add_bubble(bm, uv_layer, bc, br)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # Ensure glowing tunnel backwall disc always faces -Y (outward through the arch mouth)
    for bf_glow in back_faces:
        if bf_glow.normal.y > 0.0:
            bf_glow.normal_flip()

    mesh = bpy.data.meshes.new("Cave_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Cave_Mesh", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)

    print(f"[INFO] Cave_Mesh built: verts={len(mesh.vertices)}, faces={len(mesh.polygons)}")
    return obj


def build_material(img_albedo, img_emis):
    mat = bpy.data.materials.new("CaveCartoon_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.68
    bsdf.inputs["Specular IOR Level"].default_value = 0.35
    bsdf.inputs["Emission Strength"].default_value = 1.05

    tex_a = nt.nodes.new("ShaderNodeTexImage")
    tex_a.image = img_albedo
    tex_a.location = (-400, 150)

    tex_e = nt.nodes.new("ShaderNodeTexImage")
    tex_e.image = img_emis
    tex_e.location = (-400, -180)

    nt.links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex_e.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


# ---------------------------------------------------------------------------
# Studio preview renderer (matches generate_koi_cartoon.py turntable sheet)
# ---------------------------------------------------------------------------
def aim_camera(cam_obj, loc, target, lens=46.0):
    cam_obj.location = Vector(loc)
    direction = Vector(target) - Vector(loc)
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    cam_obj.data.lens = lens


def setup_studio(scene):
    scene.render.engine = 'BLENDER_EEVEE_NEXT'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 520
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.view_settings.view_transform = 'Standard'

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.14, 0.28, 0.38, 1.0)
        bg.inputs[1].default_value = 0.85

    # Soft cartoon floor disc underneath
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.8, depth=0.04, location=(0.0, 0.0, -0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("StudioFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes.get("Principled BSDF")
    fbsdf.inputs["Base Color"].default_value = (0.18, 0.42, 0.50, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.85
    floor.data.materials.append(fmat)

    def add_light(name, ltype, loc, rot, energy, color, size=2.0):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == 'AREA':
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        lobj.location = loc
        lobj.rotation_euler = rot
        scene.collection.objects.link(lobj)

    add_light("Key",  'AREA', (2.6, -2.8, 3.2), (0.85, 0.0, 0.72), 260.0, (1.0, 0.97, 0.90), size=2.8)
    add_light("Fill", 'AREA', (-2.8, -1.6, 2.0), (1.05, 0.0, -1.05), 110.0, (0.72, 0.90, 1.0), size=3.2)
    add_light("Rim",  'AREA', (0.0, 3.2, 2.4), (-0.85, 0.0, 0.0), 140.0, (0.65, 0.95, 1.0), size=3.0)

    cdata = bpy.data.cameras.new("PreviewCam")
    cobj = bpy.data.objects.new("PreviewCam", cdata)
    scene.collection.objects.link(cobj)
    scene.camera = cobj
    return cobj


# Simple crisp 5x7 bitmap font for labels
FONT_5X7 = {
    'A': ["01110","10001","10001","11111","10001","10001","10001"],
    'C': ["01110","10001","10000","10000","10000","10001","01110"],
    'D': ["11110","10001","10001","10001","10001","10001","11110"],
    'E': ["11111","10000","10000","11110","10000","10000","11111"],
    'F': ["11111","10000","10000","11110","10000","10000","10000"],
    'H': ["10001","10001","10001","11111","10001","10001","10001"],
    'I': ["01110","00100","00100","00100","00100","00100","01110"],
    'N': ["10001","11001","10101","10011","10001","10001","10001"],
    'O': ["01110","10001","10001","10001","10001","10001","01110"],
    'P': ["11110","10001","10001","11110","10000","10000","10000"],
    'R': ["11110","10001","10001","11110","10100","10010","10001"],
    'S': ["01111","10000","10000","01110","00001","00001","11110"],
    'T': ["11111","00100","00100","00100","00100","00100","00100"],
    'V': ["10001","10001","10001","10001","10001","01010","00100"],
    'W': ["10001","10001","10001","10101","10101","11011","10001"],
    '/': ["00001","00010","00010","00100","01000","01000","10000"],
    '-': ["00000","00000","00000","11111","00000","00000","00000"],
    '3': ["11110","00001","00001","01110","00001","00001","11110"],
    '4': ["10010","10010","10010","11111","00010","00010","00010"],
    ' ': ["00000","00000","00000","00000","00000","00000","00000"],
}


def draw_label(tile, text, x0, y0, scale=2):
    cx = x0
    h, w, _ = tile.shape
    for ch in text.upper():
        glyph = FONT_5X7.get(ch, FONT_5X7[' '])
        for ry, row in enumerate(glyph):
            for rx, bit in enumerate(row):
                if bit == '1':
                    px = cx + rx * scale
                    py = y0 + ry * scale
                    tile[max(0, py - 1):min(h, py + scale + 1), max(0, px - 1):min(w, px + scale + 1), :3] = (0.06, 0.12, 0.18)
                    tile[max(0, py):min(h, py + scale), max(0, px):min(w, px + scale), :3] = (1.0, 1.0, 1.0)
        cx += 6 * scale


def load_png_topdown(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))[::-1, :, :].copy()


def save_png_topdown(arr, path):
    h, w, _ = arr.shape
    flipped = np.ascontiguousarray(arr[::-1, :, :], dtype=np.float32)
    img = bpy.data.images.new("SheetTmp", width=w, height=h, alpha=True)
    img.pixels.foreach_set(flipped.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def render_turntable(scene, cam_obj, out_path):
    shots = [
        ("FRONT 3/4 VIEW", ( 2.05, -2.55, 1.25), (0.0, -0.02, 0.42), 48.0),
        ("FRONT ARCH",     ( 0.00, -3.05, 0.72), (0.0, -0.08, 0.44), 50.0),
        ("TOP-DOWN VIEW",  ( 0.00, -0.25, 3.65), (0.0, -0.02, 0.25), 50.0),
        ("SIDE 3/4 VIEW",  (-2.55, -1.65, 1.15), (0.0,  0.02, 0.42), 48.0),
    ]
    cw, ch = scene.render.resolution_x, scene.render.resolution_y
    pad = 8
    sheet = np.zeros((2 * ch + 3 * pad, 2 * cw + 3 * pad, 4), dtype=np.float32)
    sheet[..., 0] = 0.08
    sheet[..., 1] = 0.16
    sheet[..., 2] = 0.24
    sheet[..., 3] = 1.0

    for idx, (label, loc, target, lens) in enumerate(shots):
        aim_camera(cam_obj, loc, target, lens)
        tmp = os.path.join(TMP_RENDER_DIR, f"cave_{idx}.png")
        scene.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        tile = load_png_topdown(tmp)
        draw_label(tile, label, 16, 16, scale=2)
        r = idx // 2
        c = idx % 2
        y0 = pad + r * (ch + pad)
        x0 = pad + c * (cw + pad)
        sheet[y0:y0 + ch, x0:x0 + cw, :] = tile

    save_png_topdown(sheet, out_path)
    print(f"[INFO] Saved turntable: {out_path}")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    img_albedo, img_emis = generate_textures()
    mat = build_material(img_albedo, img_emis)
    cave_obj = build_cave_mesh(mat)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"[INFO] Saved Blender file: {BLEND_PATH}")

    # Export clean FBX for Unity (ONLY Cave_Mesh!)
    bpy.ops.object.select_all(action='DESELECT')
    cave_obj.select_set(True)
    bpy.context.view_layer.objects.active = cave_obj

    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        bake_anim=False,
        path_mode='COPY',
        embed_textures=False,
    )
    print(f"[INFO] Exported FBX: {FBX_PATH}")

    cam_obj = setup_studio(scene)
    render_turntable(scene, cam_obj, TURNTABLE_PATH)
    print("[DONE] CaveCartoon 3D generation complete!")


if __name__ == "__main__":
    main()
