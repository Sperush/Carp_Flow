"""
Render crisp transparent-background 3D cartoon Koi UI sprites from Tools/KoiCartoon.blend:
  - Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/Frames/frame_001.png .. frame_030.png (512x288, nose RIGHT)
  - Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/KoiCartoon_Icon.png (512x256, nose RIGHT)
  - Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/KoiCartoon_Shard.png (512x512, 3/4 leaping pose)
  - Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/KoiCartoon_Rainbow.png (512x512, 3/4 iridescent rainbow)
  - Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI/KoiCartoon_LockedSilhouette.png (256x320, navy silhouette UP)
  - <ARTIFACT_DIR>/koi_ui_sprites_preview.png (visual verification sheet)

Run headless:
  blender --background --python Tools/render_koi_ui_sprites.py
"""

import math
import os
import bpy
import numpy as np
from mathutils import Vector, Euler

PROJECT_ROOT = r"D:\ProjectLearn3D\Carp_Flow"
BLEND_PATH = os.path.join(PROJECT_ROOT, "Tools", "KoiCartoon.blend")
TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "CarpFlow", "Models", "KoiCartoon", "KoiCartoon_Albedo.png")
UI_OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "CarpFlow", "Art", "Gameplay", "KoiCartoon3D_UI")
FRAMES_DIR = os.path.join(UI_OUT_DIR, "Frames")
ARTIFACT_DIR = r"C:\Users\Admin\.gemini\antigravity\brain\d44aea44-7d6d-4850-a5af-7c5ee2051792"
PREVIEW_PATH = os.path.join(ARTIFACT_DIR, "koi_ui_sprites_preview.png")

os.makedirs(FRAMES_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)

# Exact UV regions from generate_koi_cartoon.py
UV_BODY = (0.02, 0.56, 0.18, 0.98)
UV_EYE = (0.60, 0.98, 0.62, 0.98)


def load_rgba(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4)).copy()  # row 0 = V=0 (bottom)


def save_rgba(arr_bottom_up, path):
    h, w, _ = arr_bottom_up.shape
    flat = np.ascontiguousarray(np.clip(arr_bottom_up, 0.0, 1.0)).ravel()
    img = bpy.data.images.new("TmpSave", width=w, height=h, alpha=True)
    img.pixels.foreach_set(flat)
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def make_image_from_array(name, arr_bottom_up):
    h, w, _ = arr_bottom_up.shape
    img = bpy.data.images.new(name, width=w, height=h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(np.clip(arr_bottom_up, 0.0, 1.0)).ravel())
    img.pack()
    return img


def make_eye_tagged_albedo(src_rgba):
    """
    Create an in-memory albedo copy where eye UV pixels carry a subtle cool-white tag
    (B - R >= 0.04 on bright eye sclera/catchlights) and all non-eye pixels keep B <= R.
    This lets KoiTint / KoiTintUI shaders preserve crisp sparkling eyes 100% accurately.
    """
    h, w, _ = src_rgba.shape
    out = src_rgba.copy()
    us = np.linspace(0.0, 1.0, w, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, h, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    eu0, eu1, ev0, ev1 = UV_EYE
    is_eye = (U >= eu0 - 0.01) & (U <= eu1 + 0.01) & (V >= ev0 - 0.01) & (V <= ev1 + 0.01)

    r = out[..., 0]
    g = out[..., 1]
    b = out[..., 2]

    # Non-eye pixels: clamp B slightly <= R so no white/cream body pixel triggers eye detection
    b_non_eye = np.minimum(b, r * 0.992)
    b = np.where(is_eye, b, b_non_eye)

    # Eye pixels: slight invisible cool shift so B - R > 0.04 on white sclera & catchlights
    r = np.where(is_eye, r * 0.88, r)
    g = np.where(is_eye, g * 0.95, g)
    b = np.where(is_eye, np.minimum(1.0, b * 1.04), b)

    out[..., 0] = r
    out[..., 1] = g
    out[..., 2] = b
    return out


def make_rainbow_albedo(src_rgba):
    """Create a magical pastel-rainbow iridescent koi texture (keeping glossy eyes pure)."""
    h, w, _ = src_rgba.shape
    out = src_rgba.copy()
    us = np.linspace(0.0, 1.0, w, dtype=np.float32)
    vs = np.linspace(0.0, 1.0, h, dtype=np.float32)
    U, V = np.meshgrid(us, vs)

    eu0, eu1, ev0, ev1 = UV_EYE
    is_eye = (U >= eu0 - 0.01) & (U <= eu1 + 0.01) & (V >= ev0 - 0.01) & (V <= ev1 + 0.01)

    def hue2rgb(hv):
        kr = np.clip(np.abs(((hv + 0.0) % 1.0) * 6.0 - 3.0) - 1.0, 0.0, 1.0)
        kg = np.clip(np.abs(((hv + 2.0 / 3.0) % 1.0) * 6.0 - 3.0) - 1.0, 0.0, 1.0)
        kb = np.clip(np.abs(((hv + 1.0 / 3.0) % 1.0) * 6.0 - 3.0) - 1.0, 0.0, 1.0)
        return kr, kg, kb

    bu0, bu1, bv0, bv1 = UV_BODY
    in_body = (U >= bu0 - 0.015) & (U <= bu1 + 0.015) & (V >= bv0 - 0.015) & (V <= bv1 + 0.015)
    bu = np.clip((U - bu0) / (bu1 - bu0), 0.0, 1.0)
    bv = np.clip((V - bv0) / (bv1 - bv0), 0.0, 1.0)
    d_dorsal = np.abs(bv - 0.5) * 2.0

    # Shimmering warm-gold -> coral -> magenta -> violet -> cyan -> mint rainbow flow!
    hue = (0.04 + bu * 0.88 + 0.14 * np.sin(bv * math.pi * 2.0)) % 1.0
    rr, rg, rb = hue2rgb(hue)
    # Soft pearl-cream blend for cute cartoon pastel sheen (bright golden-white belly)
    belly = np.clip((d_dorsal - 0.45) / 0.50, 0.0, 1.0) ** 1.3
    pr = rr * 0.88 + 0.12
    pg = rg * 0.88 + 0.12
    pb = rb * 0.88 + 0.12
    # Enhance Kohaku spots slightly richer saturated rainbow
    warm = np.clip((out[..., 0] - out[..., 2] - 0.15) / 0.30, 0.0, 1.0)
    pr = pr * (1.0 - belly * 0.65) + 1.00 * (belly * 0.65)
    pg = pg * (1.0 - belly * 0.65) + 0.96 * (belly * 0.65)
    pb = pb * (1.0 - belly * 0.65) + 0.86 * (belly * 0.65)
    pr = pr * (1.0 - warm * 0.25) + rr * (warm * 0.25)
    pg = pg * (1.0 - warm * 0.25) + rg * (warm * 0.25)
    pb = pb * (1.0 - warm * 0.25) + rb * (warm * 0.25)

    # Fins: glowing golden-peach roots fading into rainbow-opalescent cream tips
    fin_hue = (0.12 + U * 0.72 + V * 0.45) % 1.0
    fr, fg, fb = hue2rgb(fin_hue)
    fin_tint = np.clip(0.28 + warm * 0.60, 0.0, 0.88)
    f_out_r = 1.00 * (1.0 - fin_tint) + (fr * 0.72 + 0.28) * fin_tint
    f_out_g = 0.96 * (1.0 - fin_tint) + (fg * 0.72 + 0.28) * fin_tint
    f_out_b = 0.90 * (1.0 - fin_tint) + (fb * 0.72 + 0.28) * fin_tint

    new_r = np.where(in_body, pr, f_out_r)
    new_g = np.where(in_body, pg, f_out_g)
    new_b = np.where(in_body, pb, f_out_b)

    out[..., 0] = np.where(is_eye, out[..., 0], new_r)
    out[..., 1] = np.where(is_eye, out[..., 1], new_g)
    out[..., 2] = np.where(is_eye, out[..., 2], new_b)
    return out


def set_material_image(mat, img):
    for node in mat.node_tree.nodes:
        if node.type == 'TEX_IMAGE':
            node.image = img
            return
    raise RuntimeError("No Image Texture node found in material!")


def setup_render_studio(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_adaptive_sampling = True
    try:
        scene.cycles.use_denoising = False
    except Exception:
        pass

    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.exposure = -0.25
    try:
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass

    # Clean neutral white ambient world (invisible due to film_transparent=True)
    if scene.world is None:
        scene.world = bpy.data.worlds.new("UIWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
        bg.inputs["Strength"].default_value = 0.72

    def add_area(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(target) - lo.location).to_track_quat('-Z', 'Y').to_euler()
        return lo

    add_area("KeyLight",  (2.4, -2.6, 3.8), (0, 0.05, 0.0), 175.0, 3.6, (1.00, 0.99, 0.96))
    add_area("FillLight", (-2.6, 1.8, 3.2), (0, 0.05, 0.0), 95.0,  4.2, (0.95, 0.98, 1.00))
    add_area("RimLight",  (0.0, 3.2, 1.8),  (0, 0.05, 0.0), 95.0,  2.8, (1.00, 0.97, 0.92))

    cam_data = bpy.data.cameras.new("UICam")
    cam_data.type = 'ORTHO'
    cam_data.clip_start = 0.05
    cam_data.clip_end = 25.0
    cam_obj = bpy.data.objects.new("UICam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def activate_action(scene, arm, action_name, frame):
    act = bpy.data.actions.get(action_name)
    if act is None:
        raise RuntimeError(f"Action '{action_name}' not found! Available: {list(bpy.data.actions.keys())}")
    if arm.animation_data is None:
        arm.animation_data_create()
    for tr in arm.animation_data.nla_tracks:
        tr.mute = True
    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
        arm.animation_data.action_slot = act.slots[0]
    scene.frame_set(frame)
    bpy.context.view_layer.update()


def composite_over_bg(tile_top_down, bg_rgb):
    a = tile_top_down[..., 3:4]
    bg = np.array(bg_rgb, dtype=np.float32)[None, None, :]
    rgb = tile_top_down[..., :3] * a + bg * (1.0 - a)
    out = np.ones_like(tile_top_down)
    out[..., :3] = np.clip(rgb, 0.0, 1.0)
    return out


def build_preview_sheet(paths_and_sizes, out_path):
    """Build a crisp light-aqua contact sheet showing every rendered UI sprite asset."""
    sheet_w, sheet_h = 1560, 820
    sheet = np.ones((sheet_h, sheet_w, 4), dtype=np.float32)
    # Soft pastel checker background so transparent alpha edges are unmistakable!
    yy, xx = np.mgrid[0:sheet_h, 0:sheet_w]
    chk = (((xx // 20) + (yy // 20)) % 2).astype(np.float32)
    sheet[..., 0] = 0.86 + 0.06 * chk
    sheet[..., 1] = 0.93 + 0.04 * chk
    sheet[..., 2] = 0.96 + 0.03 * chk

    def paste_fit(png_path, x0, y0, box_w, box_h):
        raw_bu = load_rgba(png_path)
        raw = raw_bu[::-1, :, :]  # top-down
        sh, sw, _ = raw.shape
        scale = min(box_w / float(sw), box_h / float(sh))
        nw = max(1, int(sw * scale))
        nh = max(1, int(sh * scale))
        # Nearest/bilinear quick downsample via numpy index grid
        iy = np.clip((np.linspace(0, sh - 1, nh)).astype(np.int32), 0, sh - 1)
        ix = np.clip((np.linspace(0, sw - 1, nw)).astype(np.int32), 0, sw - 1)
        resized = raw[iy[:, None], ix[None, :], :]
        px = x0 + (box_w - nw) // 2
        py = y0 + (box_h - nh) // 2
        dst = sheet[py:py + nh, px:px + nw, :]
        a = resized[..., 3:4]
        dst[..., :3] = resized[..., :3] * a + dst[..., :3] * (1.0 - a)
        dst[..., 3] = 1.0

    for path, x0, y0, bw, bh in paths_and_sizes:
        # Subtle card border
        sheet[y0:y0 + bh, x0:x0 + bw, :3] *= 0.96
        paste_fit(path, x0 + 6, y0 + 6, bw - 12, bh - 12)

    save_rgba(sheet[::-1, :, :], out_path)
    print(f"[INFO] Saved preview sheet: {out_path}")


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    scene = bpy.context.scene
    arm = bpy.data.objects["Koi_Armature"]
    mat = bpy.data.materials["KoiCartoon"]

    # Prepare in-memory eye-tagged albedo & rainbow albedo (leaves source PNG/.blend untouched)
    src_rgba = load_rgba(TEX_PATH)
    tagged_rgba = make_eye_tagged_albedo(src_rgba)
    tagged_img = make_image_from_array("KoiUI_Tagged", tagged_rgba)
    rainbow_rgba = make_rainbow_albedo(src_rgba)
    rainbow_img = make_image_from_array("KoiUI_Rainbow", rainbow_rgba)

    set_material_image(mat, tagged_img)
    cam = setup_render_studio(scene)

    # 1) 30-frame seamless swim sequence (512x288, top-down, nose RIGHT +X)
    scene.render.resolution_x = 512
    scene.render.resolution_y = 288
    cam.data.ortho_scale = 2.65
    cam.location = Vector((0.0, 0.08, 4.0))
    # Rotate camera -90 deg around Z so image-right (+X_cam) points along Blender -Y (Nose!)
    cam.rotation_euler = Euler((0.0, 0.0, math.radians(-90.0)), 'XYZ')

    for f in range(1, 31):
        activate_action(scene, arm, "swim", f)
        out_f = os.path.join(FRAMES_DIR, f"frame_{f:03d}.png")
        scene.render.filepath = out_f
        bpy.ops.render.render(write_still=True)
    print(f"[INFO] Rendered 30 swim UI frames -> {FRAMES_DIR}")

    # 2) Static top-down TaskSlot / GameConfig icon (512x256, nose RIGHT +X)
    icon_path = os.path.join(UI_OUT_DIR, "KoiCartoon_Icon.png")
    scene.render.resolution_x = 512
    scene.render.resolution_y = 256
    cam.data.ortho_scale = 1.98
    cam.location = Vector((0.0, 0.08, 4.0))
    cam.rotation_euler = Euler((0.0, 0.0, math.radians(-90.0)), 'XYZ')
    activate_action(scene, arm, "swim", 3)
    scene.render.filepath = icon_path
    bpy.ops.render.render(write_still=True)
    print(f"[INFO] Rendered static icon -> {icon_path}")

    # 3) Locked Navy Silhouette (256x320, symmetrical top-down rest pose, nose UP +Y)
    sil_tmp = os.path.join(UI_OUT_DIR, "_sil_tmp.png")
    sil_path = os.path.join(UI_OUT_DIR, "KoiCartoon_LockedSilhouette.png")
    scene.render.resolution_x = 256
    scene.render.resolution_y = 320
    cam.data.ortho_scale = 2.02
    cam.location = Vector((0.0, 0.06, 4.0))
    # Rotate camera 180 deg around Z so image-up (+Y_cam) points along Blender -Y (Nose UP!)
    cam.rotation_euler = Euler((0.0, 0.0, math.radians(180.0)), 'XYZ')
    for tr in arm.animation_data.nla_tracks:
        tr.mute = True
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_euler = Euler((0.0, 0.0, 0.0), 'XYZ')
    bpy.context.view_layer.update()
    scene.render.filepath = sil_tmp
    bpy.ops.render.render(write_still=True)

    sil_raw = load_rgba(sil_tmp)
    sil_out = np.zeros_like(sil_raw)
    sil_out[..., 0] = 0.114  # #1D3552 dark sanctuary navy
    sil_out[..., 1] = 0.208
    sil_out[..., 2] = 0.322
    sil_out[..., 3] = sil_raw[..., 3]
    save_rgba(sil_out, sil_path)
    try:
        os.remove(sil_tmp)
    except OSError:
        pass
    print(f"[INFO] Rendered locked silhouette -> {sil_path}")

    # 4) Hero 3/4 Leaping Shard Koi (512x512, bold tight framing, tagged albedo so KoiTintUI colors Mono/Bi/Rainbow!)
    shard_path = os.path.join(UI_OUT_DIR, "KoiCartoon_Shard.png")
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    cam.data.ortho_scale = 1.62
    activate_action(scene, arm, "jumb", 19)
    # Focus tightly on the leaping fish center at frame 19
    target = Vector((0.0, 0.02, 0.90))
    cam.location = target + Vector((2.65, -2.05, 1.15))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = shard_path
    bpy.ops.render.render(write_still=True)
    print(f"[INFO] Rendered shard koi -> {shard_path}")

    # 5) Hero 3/4 Rainbow Koi (512x512, direct gorgeous pastel rainbow texture!)
    rainbow_path = os.path.join(UI_OUT_DIR, "KoiCartoon_Rainbow.png")
    set_material_image(mat, rainbow_img)
    scene.render.filepath = rainbow_path
    bpy.ops.render.render(write_still=True)
    print(f"[INFO] Rendered rainbow koi -> {rainbow_path}")

    # 6) Visual verification sheet
    build_preview_sheet([
        (icon_path,                                20,  20, 480, 260),
        (os.path.join(FRAMES_DIR, "frame_001.png"), 520,  20, 480, 260),
        (os.path.join(FRAMES_DIR, "frame_008.png"), 1020, 20, 520, 260),
        (os.path.join(FRAMES_DIR, "frame_023.png"), 20,  310, 480, 260),
        (shard_path,                               520,  310, 340, 480),
        (rainbow_path,                             880,  310, 340, 480),
        (sil_path,                                 1240, 310, 300, 480),
    ], PREVIEW_PATH)

    print("[DONE] All 3D Koi UI sprites rendered!")


if __name__ == "__main__":
    main()
