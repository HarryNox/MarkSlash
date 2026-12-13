#!/usr/bin/env python3
"""Draws every picture of MarkSlash's neon look from code.

    python3 tools/art/make_art.py                # all files into Assets/MarkSlash/Art
    python3 tools/art/make_art.py logo icon      # only these (names from --list)
    python3 tools/art/make_art.py --list
    python3 tools/art/make_art.py --sheet /tmp/sheet.png   # also a contact sheet to look at

Shapes are signed distance fields, so edges are anti-aliased without
supersampling and glows are exact falloffs of the distance. Bodies, rings,
particles and most UI pieces are white and get their color at runtime (from
the enemy kind, the button role and so on). The logo, the app icons and the
splash logo are drawn in color.

The logo uses Orbitron Black from Assets/MarkSlash/Fonts (SIL Open Font
License). Nothing else comes from outside this file.

Needs Python 3, numpy, scipy and Pillow.
"""

import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "MarkSlash" / "Art"
FONTS = ROOT / "Assets" / "MarkSlash" / "Fonts"

# The palette the runtime uses too (NeonPalette.cs). Linear 0..1 sRGB values.
CYAN = (0.22, 0.95, 1.00)
MAGENTA = (1.00, 0.24, 0.62)
VIOLET = (0.68, 0.36, 1.00)
DEEP = (0.027, 0.024, 0.102)
NIGHT = (0.071, 0.039, 0.208)


# ---------------------------------------------------------------- fields

def grid(w, h, extent_x, extent_y=None):
    """Pixel centers in shape units, y up. extent is the half size of the canvas."""
    extent_y = extent_x * h / w if extent_y is None else extent_y
    xs = (np.arange(w) + 0.5) / w * 2.0 - 1.0
    ys = 1.0 - (np.arange(h) + 0.5) / h * 2.0
    x, y = np.meshgrid(xs * extent_x, ys * extent_y)
    return x, y, (2.0 * extent_x) / w  # last: units per pixel


def sd_circle(x, y, r):
    return np.hypot(x, y) - r


def sd_polygon(x, y, pts):
    """Signed distance to a closed polygon (negative inside)."""
    pts = np.asarray(pts, dtype=np.float64)
    d = np.full(x.shape, np.inf)
    inside = np.zeros(x.shape, dtype=bool)
    n = len(pts)
    for i in range(n):
        ax, ay = pts[i]
        bx, by = pts[(i + 1) % n]
        ex, ey = bx - ax, by - ay
        wx, wy = x - ax, y - ay
        t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey), 0.0, 1.0)
        dx, dy = wx - ex * t, wy - ey * t
        d = np.minimum(d, dx * dx + dy * dy)
        c1 = y >= ay
        c2 = y < by
        c3 = ex * wy > ey * wx
        flip = (c1 & c2 & c3) | (~c1 & ~c2 & ~c3)
        inside ^= flip
    return np.sqrt(d) * np.where(inside, -1.0, 1.0)


def sd_segment(x, y, a, b):
    ax, ay = a
    bx, by = b
    ex, ey = bx - ax, by - ay
    wx, wy = x - ax, y - ay
    t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey), 0.0, 1.0)
    return np.hypot(wx - ex * t, wy - ey * t)


def regular(n, r, rotation=0.0, cx=0.0, cy=0.0):
    a = rotation + np.arange(n) * 2.0 * np.pi / n
    return np.stack([cx + r * np.sin(a), cy + r * np.cos(a)], axis=1)


def star(points, outer, inner, rotation=0.0):
    a = rotation + np.arange(points * 2) * np.pi / points
    r = np.where(np.arange(points * 2) % 2 == 0, outer, inner)
    return np.stack([r * np.sin(a), r * np.cos(a)], axis=1)


def chamfer_rect(hw, hh, cut):
    return [(-hw + cut, hh), (hw - cut, hh), (hw, hh - cut), (hw, -hh + cut),
            (hw - cut, -hh), (-hw + cut, -hh), (-hw, -hh + cut), (-hw, hh - cut)]


def fill(d, px):
    """Coverage of the inside, anti-aliased over one pixel."""
    return np.clip(0.5 - d / px, 0.0, 1.0)


def band(d, half, px):
    """Coverage of a line of the given half width along d = 0."""
    return np.clip((half - np.abs(d)) / px + 0.5, 0.0, 1.0)


def glow(d, reach, strength=1.0):
    """Soft light that falls off with the distance from the shape's edge."""
    return strength * np.exp(-np.maximum(d, 0.0) / reach)


def over(dst, src_rgb, src_a):
    """Straight-alpha 'over' compositing on float RGBA arrays."""
    a = src_a[..., None]
    out_a = a + dst[..., 3:4] * (1.0 - a)
    rgb = np.where(out_a > 1e-6, (np.asarray(src_rgb) * a + dst[..., :3] * dst[..., 3:4] * (1.0 - a)) / np.maximum(out_a, 1e-6), 0.0)
    return np.concatenate([rgb, out_a], axis=-1)


def blank(h, w):
    return np.zeros((h, w, 4), dtype=np.float64)


def white_alpha(alpha):
    out = np.ones(alpha.shape + (4,))
    out[..., 3] = np.clip(alpha, 0.0, 1.0)
    return out


def save(rgba, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    data = np.clip(np.round(np.asarray(rgba) * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(data).save(path, optimize=True)
    return path


# ---------------------------------------------------------------- world bodies

BODY_PX = 256  # one unit across, Pixels Per Unit 256
RIM = 0.034    # rim half width, in units
BODY_FILL = 0.11


def body_sprite(shape_d, px):
    """A dark core with a bright rim and a faint inner line, white so it can be tinted."""
    out = blank(*shape_d.shape)
    core = fill(shape_d, px)
    out = over(out, (BODY_FILL,) * 3, core * 0.94)
    inner = band(shape_d + 0.085, 0.009, px) * core
    out = over(out, (0.55,) * 3, inner * 0.8)
    out = over(out, (1.0,) * 3, band(shape_d, RIM, px))
    return out


def glow_sprite(shape_d, px, reach=0.075, inner=0.3):
    """Additive halo: white, with the light in the alpha channel. Strong at the rim, fading
    outward fast and inward slowly (the body's dark core covers most of the inside)."""
    edge = shape_d - RIM
    outside = glow(edge, reach, 0.85) * (shape_d > -RIM)
    inside = inner * np.exp(np.minimum(shape_d + RIM, 0.0) / 0.09) * (shape_d <= -RIM)
    return white_alpha(np.maximum(outside, inside))


R = 0.43  # body radius inside the 1-unit square, leaves room for the rim


def body_shapes():
    return {
        "normal": lambda x, y: sd_circle(x, y, R),
        "multi": lambda x, y: sd_polygon(x, y, regular(6, R * 1.06, np.pi / 6)),
        "rush": lambda x, y: sd_polygon(x, y, regular(3, R * 1.16, 0.0, 0.0, -0.04)),
        "swoop": lambda x, y: sd_polygon(x, y, [(0, R * 1.14), (R * 0.82, 0), (0, -R * 1.14), (-R * 0.82, 0)]),
        "armored": lambda x, y: sd_polygon(x, y, regular(8, R * 0.98, np.pi / 8)),
        "boss": lambda x, y: np.maximum(sd_polygon(x, y, star(8, R * 1.04, R * 0.80)), -sd_circle(x, y, R * 0.10) - 1),
        "hero": lambda x, y: sd_circle(x, y, R),
    }


def make_bodies(out):
    files = []
    for name, shape in body_shapes().items():
        x, y, px = grid(BODY_PX, BODY_PX, 0.5)
        files.append(save(body_sprite(shape(x, y), px), out / "Neon" / "World" / f"body_{name}.png"))
        # The halo canvas is twice as wide (same Pixels Per Unit), so it reaches past the body.
        x, y, px = grid(BODY_PX * 2, BODY_PX * 2, 1.0)
        files.append(save(glow_sprite(shape(x, y), px), out / "Neon" / "World" / f"glow_{name}.png"))
    return files


def make_hero_parts(out):
    files = []
    # A diamond that turns inside the hero's ring, and a thin orbit ring.
    x, y, px = grid(BODY_PX, BODY_PX, 0.5)
    d = sd_polygon(x, y, [(0, 0.26), (0.19, 0), (0, -0.26), (-0.19, 0)])
    core = blank(BODY_PX, BODY_PX)
    core = over(core, (1.0,) * 3, fill(d, px) * 0.35)
    core = over(core, (1.0,) * 3, band(d, 0.022, px))
    core = over(core, (1.0,) * 3, fill(sd_circle(x, y, 0.05), px))
    files.append(save(core, out / "Neon" / "World" / "hero_inner.png"))
    d = sd_circle(x, y, 0.47)
    ring = white_alpha(np.maximum(band(d, 0.006, px), glow(np.abs(d) - 0.006, 0.02, 0.5)))
    # Gaps in the orbit ring every quarter turn.
    ang = np.arctan2(y, x)
    gaps = np.abs(((ang + np.pi / 4) % (np.pi / 2)) - np.pi / 4) < 0.12
    ring[..., 3] *= np.where(gaps, 0.0, 1.0)
    files.append(save(ring, out / "Neon" / "World" / "hero_orbit.png"))
    return files


def make_plates(out):
    """Octagon rings for the armored enemy's three plates, innermost first.
    Same canvas as the glow (2 units across at PPU 256) so they line up with the body."""
    files = []
    x, y, px = grid(BODY_PX * 2, BODY_PX * 2, 1.0)
    # Radii in body units (the body is scaled by 1.24 in the prefab, so 0.6 here is 0.74 in the world).
    for i, r in enumerate([0.60, 0.72, 0.84]):
        d = sd_polygon(x, y, regular(8, r, np.pi / 8))
        a = np.maximum(band(d, 0.028, px), glow(np.abs(d) - 0.028, 0.045, 0.7))
        # Rivets on the corners.
        for k in range(8):
            ang = np.pi / 8 + k * np.pi / 4
            cx, cy = r * np.sin(ang), r * np.cos(ang)
            a = np.maximum(a, fill(sd_circle(x - cx, y - cy, 0.03), px))
        files.append(save(white_alpha(a), out / "Neon" / "World" / f"plate_{i + 1}.png"))
    return files


# ---------------------------------------------------------------- effects

def make_effects(out):
    files = []
    fx = out / "Neon" / "Fx"
    # Soft dot: sparks, orbs, HP pips in the world.
    x, y, px = grid(64, 64, 1.0)
    r = np.hypot(x, y)
    files.append(save(white_alpha(np.exp(-(r / 0.42) ** 2) * (r < 1.0)), fx / "dot.png"))
    # A bright dot with a hard core.
    files.append(save(white_alpha(np.maximum(fill(r - 0.22, px), np.exp(-(r / 0.5) ** 2) * 0.8) * (r < 1.0)), fx / "orb.png"))
    # Spark: a long thin diamond, drawn along x (Stretched Billboard stretches along the velocity).
    x, y, px = grid(128, 32, 1.0, 0.25)
    d = sd_polygon(x, y, [(-1.0, 0), (0, 0.08), (1.0, 0), (0, -0.08)])
    files.append(save(white_alpha(np.maximum(fill(d, px), glow(d, 0.05, 0.6))), fx / "spark.png"))
    # Shard: a broken triangle of light.
    x, y, px = grid(64, 64, 1.0)
    d = sd_polygon(x, y, [(-0.55, -0.45), (0.7, -0.15), (-0.1, 0.65)])
    files.append(save(white_alpha(np.maximum(fill(d, px) * 0.85, glow(d, 0.12, 0.7))), fx / "shard.png"))
    # Ring: an expanding shockwave.
    # Large (it grows to most of the screen), and its light fades out before the edge of the picture.
    x, y, px = grid(512, 512, 1.0)
    r = np.hypot(x, y)
    d = r - 0.88
    edge_fade = np.clip((1.0 - r) / 0.07, 0.0, 1.0) ** 2
    files.append(save(white_alpha(np.maximum(band(d, 0.018, px), glow(np.abs(d) - 0.018, 0.04, 0.6)) * edge_fade), fx / "ring.png"))
    # Plate segment: one side of an octagon flying off.
    x, y, px = grid(128, 32, 1.0, 0.25)
    d = sd_segment(x, y, (-0.8, 0), (0.8, 0)) - 0.06
    files.append(save(white_alpha(np.maximum(fill(d, px), glow(d, 0.06, 0.6))), fx / "segment.png"))
    # Line glow, across the width (Line Renderer v): a white core and soft sides.
    v = (np.arange(64) + 0.5) / 64 * 2.0 - 1.0
    a = np.maximum(np.clip((0.2 - np.abs(v)) / 0.06 + 0.5, 0, 1), np.exp(-(np.abs(v) / 0.38) ** 2) * 0.75)
    a = np.where(np.abs(v) > 0.98, 0.0, a)
    files.append(save(white_alpha(np.tile(a[:, None], (1, 8))), fx / "line_glow.png"))
    # Line core only (sharp), for crisp symbols.
    a = np.clip((0.55 - np.abs(v)) / 0.12 + 0.5, 0, 1)
    files.append(save(white_alpha(np.tile(a[:, None], (1, 8))), fx / "line_core.png"))
    # Dashes for the charge warning, repeating along u.
    u = (np.arange(64) + 0.5) / 64
    dash = np.clip((0.3 - np.abs(u - 0.5)) / 0.04 + 0.5, 0, 1)
    a = dash[None, :] * np.maximum(np.clip((0.35 - np.abs(v)) / 0.08 + 0.5, 0, 1), np.exp(-(np.abs(v) / 0.5) ** 2) * 0.5)[:, None]
    files.append(save(white_alpha(a), fx / "line_dash.png"))
    # Screen edge light: clear in the middle, bright at the edges (damage, warnings).
    x, y, px = grid(256, 256, 1.0)
    e = np.maximum(np.abs(x), np.abs(y))
    rr = np.hypot(x * 0.9, y * 0.9)
    a = np.clip((np.maximum(e, rr * 0.8) - 0.74) / 0.26, 0.0, 1.0) ** 2.0
    files.append(save(white_alpha(a), fx / "edge.png"))
    return files


# ---------------------------------------------------------------- UI

def ui_frame(w, h, cut, rim, glow_reach, fill_value, inset_line=False, glow_strength=0.75):
    """A chamfered frame: opaque dark inside, white rim, soft outer light. 9-sliced in Unity."""
    margin = glow_reach * 3.2
    x, y, px = grid(w, h, w / 2.0, h / 2.0)
    hw, hh = w / 2.0 - margin, h / 2.0 - margin
    d = sd_polygon(x, y, chamfer_rect(hw, hh, cut))
    out = blank(h, w)
    # The light fades out completely before the edge of the picture, so no box shows when it is sliced.
    taper = np.clip(1.0 - d / (margin - 1.0), 0.0, 1.0) ** 2
    out = over(out, (1.0,) * 3, glow(d - rim, glow_reach, glow_strength) * (d > 0) * taper)
    out = over(out, (fill_value,) * 3, fill(d, px))
    if inset_line:
        d2 = sd_polygon(x, y, chamfer_rect(hw - rim * 3.5, hh - rim * 3.5, max(cut - rim * 2.0, 2.0)))
        out = over(out, (0.45,) * 3, band(d2, 0.6, px) * 0.6)
    out = over(out, (1.0,) * 3, band(d, rim, px))
    return out, int(round(margin + cut + rim + 2))


def make_ui(out):
    files = []
    ui = out / "Neon" / "UI"
    borders = {}
    img, b = ui_frame(160, 160, 20, 2.2, 6.0, 0.07)
    files.append(save(img, ui / "button.png")); borders["button"] = b
    # Primary: the inside carries a little of the color too (a lit panel of glass).
    img, b = ui_frame(160, 160, 20, 2.6, 7.0, 0.16)
    files.append(save(img, ui / "button_primary.png")); borders["button_primary"] = b
    img, b = ui_frame(256, 256, 34, 2.4, 9.0, 0.055, inset_line=True, glow_strength=0.6)
    files.append(save(img, ui / "panel.png")); borders["panel"] = b
    img, b = ui_frame(128, 128, 16, 2.0, 5.0, 0.07)
    files.append(save(img, ui / "cell.png")); borders["cell"] = b

    # Slider pieces.
    x, y, px = grid(96, 48, 48.0, 24.0)
    d = sd_polygon(x, y, chamfer_rect(40, 7, 5))
    track = over(over(blank(48, 96), (0.12,) * 3, fill(d, px)), (0.55,) * 3, band(d, 1.0, px))
    files.append(save(track, ui / "slider_track.png")); borders["slider_track"] = 14
    fill_img = over(blank(48, 96), (1.0,) * 3, glow(d, 4.0, 0.7) * (d > 0))
    fill_img = over(fill_img, (1.0,) * 3, fill(d, px))
    files.append(save(fill_img, ui / "slider_fill.png")); borders["slider_fill"] = 14
    x, y, px = grid(96, 96, 48.0)
    d = sd_polygon(x, y, regular(4, 22, 0.0))
    handle = over(blank(96, 96), (1.0,) * 3, glow(d, 6.0, 0.8) * (d > 0))
    handle = over(handle, (0.1,) * 3, fill(d, px))
    handle = over(handle, (1.0,) * 3, band(d, 3.0, px))
    handle = over(handle, (1.0,) * 3, fill(sd_polygon(x, y, regular(4, 8, 0.0)), px))
    files.append(save(handle, ui / "slider_handle.png"))

    # Check box and its mark.
    x, y, px = grid(64, 64, 32.0)
    d = sd_polygon(x, y, chamfer_rect(22, 22, 6))
    box = over(over(blank(64, 64), (1.0,) * 3, glow(d, 3.5, 0.6) * (d > 0)), (0.07,) * 3, fill(d, px))
    box = over(box, (1.0,) * 3, band(d, 1.6, px))
    files.append(save(box, ui / "toggle_box.png"))
    d = np.minimum(sd_segment(x, y, (-11, 0), (-3, -9)), sd_segment(x, y, (-3, -9), (13, 10))) - 3.2
    files.append(save(white_alpha(np.maximum(fill(d, px), glow(d, 3.0, 0.6))), ui / "check.png"))

    # Stars: filled with light, and an empty outline.
    x, y, px = grid(128, 128, 1.0)
    d = sd_polygon(x, y, star(5, 0.78, 0.34))
    full = white_alpha(np.maximum(fill(d, px), glow(d, 0.09, 0.85)))
    files.append(save(full, ui / "star_filled.png"))
    empty = white_alpha(np.maximum(band(d, 0.03, px) * 0.9, fill(d, px) * 0.12))
    files.append(save(empty, ui / "star_empty.png"))

    # Lock for stages not reached yet.
    x, y, px = grid(64, 64, 32.0)
    body = sd_polygon(x, y, chamfer_rect(14, 10, 3))
    shackle = np.abs(np.hypot(x, np.maximum(y - 9, 0)) - 9) - 2.2
    shackle = np.where(y < 9, np.abs(np.abs(x) - 9) - 2.2, shackle)
    shackle = np.where(y < 1, 99.0, shackle)
    keyhole = sd_circle(x, y + 3, 3.2)
    lock = np.maximum(band(body, 2.0, px), np.maximum(fill(shackle, px), fill(keyhole, px)))
    files.append(save(white_alpha(lock), ui / "lock.png"))

    # HP pips: a diamond, full and empty.
    x, y, px = grid(64, 64, 1.0)
    d = sd_polygon(x, y, [(0, 0.7), (0.5, 0), (0, -0.7), (-0.5, 0)])
    files.append(save(white_alpha(np.maximum(fill(d, px), glow(d, 0.1, 0.8))), ui / "pip.png"))
    files.append(save(white_alpha(band(d, 0.05, px) * 0.75), ui / "pip_empty.png"))

    # Thin horizontal light, used under headings and in the screen wipe.
    x, y, px = grid(256, 32, 1.0, 0.125)
    a = np.exp(-(np.abs(y) / 0.02) ** 2) * (1.0 - np.abs(x) ** 2.2)
    a = np.maximum(a, np.exp(-(np.abs(y) / 0.05) ** 2) * 0.4 * (1.0 - np.abs(x) ** 2))
    files.append(save(white_alpha(a), ui / "rule.png"))

    # Diagonal warning stripes for the boss banner (tiles).
    s = 64
    yy, xx = np.mgrid[0:s, 0:s]
    stripes = ((xx + yy) % 32) < 14
    files.append(save(white_alpha(stripes.astype(float)), ui / "stripes.png"))

    # Pause icon (two bars).
    x, y, px = grid(64, 64, 32.0)
    bars = np.minimum(sd_polygon(x - 8, y, chamfer_rect(4, 14, 1)), sd_polygon(x + 8, y, chamfer_rect(4, 14, 1)))
    files.append(save(white_alpha(np.maximum(fill(bars, px), glow(bars, 3.0, 0.5))), ui / "pause.png"))

    (ui / "borders.txt").write_text("".join(f"{k} {v}\n" for k, v in sorted(borders.items())))
    return files


# ---------------------------------------------------------------- logo and icons

def text_mask(text, font_path, size, pad):
    font = ImageFont.truetype(str(font_path), size)
    l, t, r, b = font.getbbox(text)
    w, h = r - l + pad * 2, b - t + pad * 2
    img = Image.new("L", (w, h), 0)
    ImageDraw.Draw(img).text((pad - l, pad - t), text, font=font, fill=255)
    return np.asarray(img, dtype=np.float64) / 255.0


def signed_distance(mask):
    """Signed distance in pixels from a coverage mask (negative inside)."""
    inside = mask > 0.5
    return ndimage.distance_transform_edt(~inside) - ndimage.distance_transform_edt(inside) + (0.5 - mask)


def neon_text(mask, color, tube=3.2, reach=14.0, core=(1.0, 0.98, 0.95)):
    """Letters drawn as glass tubes of light: colored body, white-hot center, colored glow."""
    d = signed_distance(mask)
    h, w = mask.shape
    out = blank(h, w)
    out = over(out, color, glow(d, reach, 0.85) * (d > 0))
    out = over(out, color, glow(d, reach * 0.3, 0.9) * (d > 0))
    body = np.clip(0.5 - d, 0.0, 1.0)
    out = over(out, tuple(c * 0.22 for c in color), body)
    rim = np.clip(tube - np.abs(d + tube * 0.6) + 0.5, 0.0, 1.0)
    out = over(out, color, rim)
    hot = np.clip(tube * 0.45 - np.abs(d + tube * 0.6) + 0.5, 0.0, 1.0)
    out = over(out, core, hot)
    return out


def slash_cut(img, angle_deg, offset, gap):
    """Cuts the image along a line through its middle and slides the halves apart."""
    h, w = img.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    a = np.radians(angle_deg)
    nx, ny = -np.sin(a), np.cos(a)
    side = (xx - w / 2) * nx + (yy - h / 2) * ny
    tx, ty = np.cos(a), np.sin(a)
    out = np.zeros_like(img)
    for sign in (-1, 1):
        shift_x = sign * offset * tx
        shift_y = sign * offset * ty
        moved = np.stack([ndimage.shift(img[..., c], (shift_y, shift_x), order=1) for c in range(4)], axis=-1)
        keep = (side * sign > gap)[..., None]
        out = np.where(keep, moved, out)
    return out


def slash_light(h, w, angle_deg, length, color):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    a = np.radians(angle_deg)
    tx, ty = np.cos(a), np.sin(a)
    along = (xx - w / 2) * tx + (yy - h / 2) * ty
    across = -(xx - w / 2) * ty + (yy - h / 2) * tx
    taper = np.clip(1.0 - np.abs(along) / (length / 2), 0.0, 1.0) ** 0.6
    core = np.clip(2.2 * taper - np.abs(across) + 0.5, 0.0, 1.0)
    halo = np.exp(-np.abs(across) / (9.0 * taper + 1e-3)) * taper * 0.9
    out = blank(h, w)
    out = over(out, color, np.clip(halo, 0, 1))
    out = over(out, (1.0, 1.0, 1.0), core)
    return out


def make_logo(out):
    font = FONTS / "Orbitron-Black.ttf"
    pad = 70
    mark = text_mask("Mark", font, 220, pad)
    slash = text_mask("Slash", font, 220, pad)
    h = max(mark.shape[0], slash.shape[0])
    tight = 36  # the words share their glow margin
    w = mark.shape[1] + slash.shape[1] - pad * 2 + tight
    canvas_mark = np.zeros((h, w))
    canvas_slash = np.zeros((h, w))
    canvas_mark[:mark.shape[0], :mark.shape[1]] = mark
    x0 = mark.shape[1] - pad * 2 + tight
    canvas_slash[:slash.shape[0], x0:x0 + slash.shape[1]] = np.maximum(canvas_slash[:slash.shape[0], x0:x0 + slash.shape[1]], slash)
    img = neon_text(canvas_mark, CYAN)
    s = neon_text(canvas_slash, MAGENTA)
    img = over(img, s[..., :3], s[..., 3])
    img = slash_cut(img, -11.0, 7.0, 2.5)
    light = slash_light(h, w, -11.0, w * 0.86, MAGENTA)
    img = over(img, light[..., :3], light[..., 3])
    files = [save(img, out / "Neon" / "UI" / "logo.png")]
    # Splash: the same logo on a transparent canvas; the launch screen's color is behind it.
    files.append(save(img, out / "Icons" / "Splash.png"))
    return files


def icon_background(size):
    x, y, px = grid(size, size, 1.0)
    r = np.hypot(x, y + 0.15)
    t = np.clip(r / 1.3, 0.0, 1.0)
    rgb = np.zeros((size, size, 3))
    for c in range(3):
        rgb[..., c] = NIGHT[c] * (1 - t) + DEEP[c] * t
    # A floor of faint grid lines, like the game's background.
    gx = np.abs(((x * 5.0) % 1.0) - 0.5)
    gy = np.abs(((y * 5.0) % 1.0) - 0.5)
    lines = np.clip((0.04 - np.minimum(0.5 - gx, 0.5 - gy)) / 0.02, 0.0, 1.0) * (1 - t) * 0.35
    rgb = rgb * (1 - lines[..., None]) + np.asarray(VIOLET) * 0.5 * lines[..., None]
    return np.concatenate([rgb, np.ones((size, size, 1))], axis=-1)


def icon_mark(size, scale):
    """The 'M' of the logo, slashed, centered in a size x size canvas."""
    font = FONTS / "Orbitron-Black.ttf"
    pad = int(size * 0.12)
    m = text_mask("M", font, int(size * 0.5 * scale), pad)
    img = neon_text(m, CYAN, tube=size / 300.0 * 3.4, reach=size / 70.0)
    h, w = img.shape[:2]
    canvas = blank(size, size)
    oy, ox = (size - h) // 2, (size - w) // 2
    canvas[max(oy, 0):max(oy, 0) + h, max(ox, 0):max(ox, 0) + w] = img[:size, :size]
    canvas = slash_cut(canvas, -28.0, size * 0.012, size * 0.004)
    light = slash_light(size, size, -28.0, size * 0.92 * scale, MAGENTA)
    return over(canvas, light[..., :3], light[..., 3])


def make_icons(out):
    files = []
    icons = out / "Icons"
    bg = icon_background(1024)
    mark = icon_mark(1024, 1.0)
    files.append(save(over(bg, mark[..., :3], mark[..., 3])[..., :3], icons / "Icon.png"))
    # Android adaptive: the mark stays inside the middle 264 px circle of 432.
    files.append(save(icon_background(432)[..., :3], icons / "IconBackground.png"))
    files.append(save(icon_mark(432, 0.62), icons / "IconForeground.png"))
    return files


# ---------------------------------------------------------------- driver

TASKS = {
    "bodies": make_bodies,
    "hero": make_hero_parts,
    "plates": make_plates,
    "effects": make_effects,
    "ui": make_ui,
    "logo": make_logo,
    "icon": make_icons,
}


def contact_sheet(files, path):
    thumbs = []
    for f in files:
        im = Image.open(f).convert("RGBA")
        im.thumbnail((160, 160))
        cell = Image.new("RGBA", (170, 186), (18, 12, 40, 255))
        cell.alpha_composite(im, ((170 - im.width) // 2, (170 - im.height) // 2))
        ImageDraw.Draw(cell).text((4, 172), f.stem[:26], fill=(200, 200, 220, 255))
        thumbs.append(cell)
    cols = 8
    rows = (len(thumbs) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * 170, rows * 186), (0, 0, 0, 255))
    for i, t in enumerate(thumbs):
        sheet.paste(t, ((i % cols) * 170, (i // cols) * 186))
    sheet.save(path)


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*")
    parser.add_argument("--out", type=Path, default=ART)
    parser.add_argument("--list", action="store_true")
    parser.add_argument("--sheet", type=Path)
    args = parser.parse_args(argv)
    if args.list:
        print("\n".join(TASKS))
        return 0
    names = args.names or list(TASKS)
    unknown = [n for n in names if n not in TASKS]
    if unknown:
        parser.error(f"unknown: {', '.join(unknown)}")
    files = []
    for name in names:
        made = TASKS[name](args.out)
        files.extend(made)
        print(f"{name}: {len(made)} files")
    if args.sheet:
        contact_sheet([f for f in files if f.suffix == ".png"], args.sheet)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
