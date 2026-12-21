"""Draws LOA's placeholder art for the camp screen (U01).

Every image here is a stand-in at its final size, to be replaced by painted art. docs/art-needed.md lists them.
Run: python tools/art/draw_placeholders.py [group ...] [--force]   (needs Pillow).
Groups: camp, ui, purpose, attachment, officer, artifact, event; none means all. It only writes files that don't exist yet, so painted art that has
replaced a placeholder is kept. --force overwrites every file in the groups named.
Images are drawn at twice their size and scaled down, so edges stay smooth. A fixed seed keeps them the same
from run to run.
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "LOA.Core", "_Module", "LoaArt")
CAMP = os.path.join(ROOT, "camp")
UI = os.path.join(ROOT, "ui")
PURPOSE = os.path.join(ROOT, "purpose")
ATTACHMENT = os.path.join(ROOT, "attachment")
OFFICER = os.path.join(ROOT, "officer")
ARTIFACT = os.path.join(ROOT, "artifact")
EVENT = os.path.join(ROOT, "event")
FORCE = False
S = 2  # supersampling

INK = (58, 44, 30, 255)
CANVAS = (226, 214, 180, 255)
CANVAS_DARK = (196, 180, 140, 255)
WOOD = (122, 84, 48, 255)
WOOD_DARK = (84, 56, 32, 255)
RED = (150, 52, 40, 255)
BLUE = (60, 82, 120, 255)
GREEN = (88, 112, 62, 255)
GOLD = (196, 160, 72, 255)


def new(w, h, fill=(0, 0, 0, 0)):
    img = Image.new("RGBA", (w * S, h * S), fill)
    return img, ImageDraw.Draw(img)


def save(img, folder, name):
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, name + ".png")
    if os.path.exists(path) and not FORCE:
        print("kept", os.path.relpath(path, ROOT))
        return
    w, h = img.size
    img.resize((w // S, h // S), Image.LANCZOS).save(path)
    print("wrote", os.path.relpath(path, ROOT))


def p(*xy):
    return [v * S for v in xy]


def poly(d, pts, fill, outline=INK, width=3):
    d.polygon([(x * S, y * S) for x, y in pts], fill=fill, outline=outline)
    if outline is not None:
        d.line([(x * S, y * S) for x, y in pts + [pts[0]]], fill=outline, width=width * S, joint="curve")


def shadow(d, cx, cy, rx, ry):
    d.ellipse(p(cx - rx, cy - ry, cx + rx, cy + ry), fill=(30, 40, 20, 90))


# ---------------------------------------------------------------- pieces

def tent(d, cx, base, w, h, cloth, stripe=None, flag=None):
    shadow(d, cx, base, w * 0.6, h * 0.12)
    left, right, top = cx - w / 2, cx + w / 2, base - h
    poly(d, [(left, base), (cx, top), (right, base)], cloth)
    if stripe:
        for i in range(1, 4):
            t = i / 4.0
            x = left + (right - left) * t
            d.line(p(cx, top, x, base), fill=stripe, width=4 * S)
    poly(d, [(cx - w * 0.1, base), (cx, base - h * 0.45), (cx + w * 0.1, base)], (60, 44, 32, 255))
    d.line(p(cx, top, cx, top - h * 0.18), fill=WOOD_DARK, width=3 * S)
    if flag:
        poly(d, [(cx, top - h * 0.18), (cx + w * 0.18, top - h * 0.13), (cx, top - h * 0.08)], flag, width=2)


def pavilion(d, cx, base, w, h, cloth, trim, flag):
    shadow(d, cx, base, w * 0.6, h * 0.12)
    wall_top = base - h * 0.45
    poly(d, [(cx - w / 2, base), (cx - w / 2, wall_top), (cx + w / 2, wall_top), (cx + w / 2, base)], cloth)
    for i in range(1, 6):
        x = cx - w / 2 + w * i / 6
        d.line(p(x, wall_top, x, base), fill=trim, width=4 * S)
    poly(d, [(cx - w / 2 - 10, wall_top), (cx, base - h), (cx + w / 2 + 10, wall_top)], trim)
    d.line(p(cx - w / 2 - 10, wall_top, cx + w / 2 + 10, wall_top), fill=INK, width=3 * S)
    for i in range(9):
        x = cx - w / 2 - 10 + (w + 20) * i / 8
        d.polygon([(x * S - 7 * S, wall_top * S), (x * S + 7 * S, wall_top * S), (x * S, (wall_top + 12) * S)], fill=cloth, outline=INK)
    poly(d, [(cx - w * 0.12, base), (cx - w * 0.12, base - h * 0.32), (cx + w * 0.12, base - h * 0.32), (cx + w * 0.12, base)], (54, 38, 28, 255))
    d.line(p(cx, base - h, cx, base - h * 1.22), fill=WOOD_DARK, width=4 * S)
    poly(d, [(cx, base - h * 1.22), (cx + w * 0.2, base - h * 1.16), (cx, base - h * 1.09)], flag, width=2)


def wagon(d, x, base, w, cover=True):
    shadow(d, x + w / 2, base, w * 0.55, 10)
    h = w * 0.32
    poly(d, [(x, base - 18), (x + w, base - 18), (x + w - 8, base - 18 - h), (x + 8, base - 18 - h)], WOOD)
    if cover:
        d.chord(p(x + 4, base - 18 - h - w * 0.45, x + w - 4, base - 18 - h + w * 0.35), 180, 360, fill=CANVAS, outline=INK, width=3 * S)
    for wx in (x + w * 0.22, x + w * 0.78):
        d.ellipse(p(wx - 17, base - 34, wx + 17, base), fill=WOOD_DARK, outline=INK, width=3 * S)
        d.ellipse(p(wx - 4, base - 21, wx + 4, base - 13), fill=INK)
    d.line(p(x, base - 26, x - 26, base - 14), fill=WOOD_DARK, width=4 * S)


def crate(d, x, base, s):
    poly(d, [(x, base), (x, base - s), (x + s, base - s), (x + s, base)], (150, 108, 62, 255))
    d.line(p(x, base - s, x + s, base), fill=WOOD_DARK, width=2 * S)
    d.line(p(x + s, base - s, x, base), fill=WOOD_DARK, width=2 * S)


def barrel(d, x, base, w):
    h = w * 1.3
    d.rounded_rectangle(p(x, base - h, x + w, base), radius=6 * S, fill=WOOD, outline=INK, width=3 * S)
    for t in (0.25, 0.75):
        d.line(p(x, base - h * t, x + w, base - h * t), fill=INK, width=2 * S)


def chest(d, cx, base, w):
    h = w * 0.55
    shadow(d, cx, base, w * 0.65, 10)
    poly(d, [(cx - w / 2, base), (cx - w / 2, base - h), (cx + w / 2, base - h), (cx + w / 2, base)], WOOD)
    d.chord(p(cx - w / 2, base - h - h * 0.7, cx + w / 2, base - h + h * 0.7), 180, 360, fill=WOOD_DARK, outline=INK, width=3 * S)
    for x in (cx - w * 0.35, cx + w * 0.35):
        d.line(p(x, base - h - h * 0.62, x, base), fill=GOLD, width=5 * S)
    d.rectangle(p(cx - 8, base - h - 6, cx + 8, base - h + 12), fill=GOLD, outline=INK, width=2 * S)
    for i in range(7):
        gx = cx - w * 0.75 + i * 9
        d.ellipse(p(gx, base - 10, gx + 12, base - 4), fill=GOLD, outline=INK)


def hut(d, cx, base, w, h):
    shadow(d, cx, base, w * 0.6, 12)
    wall = base - h * 0.5
    poly(d, [(cx - w / 2, base), (cx - w / 2, wall), (cx + w / 2, wall), (cx + w / 2, base)], WOOD)
    for i in range(1, 5):
        y = wall + (base - wall) * i / 5
        d.line(p(cx - w / 2, y, cx + w / 2, y), fill=WOOD_DARK, width=2 * S)
    poly(d, [(cx - w / 2 - 14, wall), (cx, base - h), (cx + w / 2 + 14, wall)], (164, 140, 80, 255))
    poly(d, [(cx - 12, base), (cx - 12, base - h * 0.3), (cx + 12, base - h * 0.3), (cx + 12, base)], (50, 36, 24, 255))


def scaffold(d, x0, x1, base, top):
    for x in (x0, x1, (x0 + x1) / 2):
        d.line(p(x, base, x, top), fill=WOOD_DARK, width=5 * S)
    for y in (top + 8, (top + base) / 2):
        d.line(p(x0 - 6, y, x1 + 6, y), fill=WOOD_DARK, width=5 * S)
    d.line(p(x0, base, x1, top + 8), fill=WOOD_DARK, width=3 * S)


def ghost(img, alpha):
    """Fades a drawing so a half-built building looks unfinished."""
    r, g, b, a = img.split()
    a = a.point(lambda v: int(v * alpha))
    return Image.merge("RGBA", (r, g, b, a))


# ---------------------------------------------------------------- buildings

def building(name, w, h, draw_built, draw_frame):
    built, d = new(w, h)
    draw_built(d, w, h)
    save(built, CAMP, name)

    half, d2 = new(w, h)
    draw_built(d2, w, h)
    half = ghost(half, 0.4)
    d3 = ImageDraw.Draw(half)
    draw_frame(d3, w, h)
    save(half, CAMP, name + "_building")


def frame_default(d, w, h):
    scaffold(d, w * 0.3, w * 0.7, h - 22, h * 0.25)
    crate(d, w * 0.08, h - 12, 30)
    crate(d, w * 0.78, h - 12, 26)
    d.line(p(w * 0.12, h - 14, w * 0.3, h - 50), fill=(170, 170, 170, 255), width=4 * S)  # a hammer's handle
    d.rectangle(p(w * 0.27, h - 58, w * 0.35, h - 48), fill=(110, 110, 110, 255), outline=INK)


def command_tent(d, w, h):
    pavilion(d, w / 2, h - 30, w * 0.62, h * 0.66, CANVAS, RED, BLUE)
    tent(d, w * 0.14, h - 24, 70, 80, CANVAS_DARK)
    barrel(d, w * 0.84, h - 16, 26)
    barrel(d, w * 0.9, h - 12, 22)


def wagons(d, w, h):
    wagon(d, 34, h - 20, 120)
    wagon(d, 140, h - 40, 96)
    crate(d, 12, h - 14, 26)
    barrel(d, 226, h - 16, 22)


def barracks(d, w, h):
    for i, (x, b, s) in enumerate([(62, h - 36, 0.9), (196, h - 36, 0.9), (130, h - 18, 1.05)]):
        tent(d, x, b, 110 * s, 100 * s, CANVAS if i != 2 else CANVAS_DARK, stripe=None, flag=RED if i == 2 else None)


def surgeon(d, w, h):
    tent(d, w * 0.45, h - 24, 170, 140, (238, 234, 222, 255), stripe=(200, 196, 186, 255))
    d.rectangle(p(w * 0.78, h - 60, w * 0.94, h - 54), fill=WOOD, outline=INK, width=2 * S)  # a cot
    d.line(p(w * 0.8, h - 54, w * 0.8, h - 30), fill=WOOD_DARK, width=3 * S)
    d.line(p(w * 0.92, h - 54, w * 0.92, h - 30), fill=WOOD_DARK, width=3 * S)
    d.ellipse(p(w * 0.06, h - 40, w * 0.2, h - 24), fill=(170, 170, 176, 255), outline=INK, width=2 * S)  # a basin


def lodge(d, w, h):
    hut(d, w * 0.45, h - 22, 140, 130)
    d.line(p(w * 0.82, h - 20, w * 0.82, h - 150), fill=WOOD_DARK, width=4 * S)  # a lookout pole
    poly(d, [(w * 0.82, h - 150), (w * 0.96, h - 142), (w * 0.82, h - 132)], GREEN, width=2)
    d.ellipse(p(w * 0.05, h - 44, w * 0.17, h - 30), fill=WOOD_DARK)  # a saddle


def war_chest(d, w, h):
    tent(d, w * 0.66, h - 30, 130, 120, CANVAS_DARK, stripe=(170, 150, 110, 255))
    chest(d, w * 0.3, h - 16, 96)


def default_art(d, w, h):
    tent(d, w / 2, h - 24, 150, 130, CANVAS)


# ---------------------------------------------------------------- the clearing

def backdrop(w=1100, h=680):
    rnd = random.Random(7)
    img = Image.new("RGBA", (w, h), (120, 138, 82, 255))
    px = img.load()
    for y in range(h):
        for x in range(w):
            n = rnd.randint(-10, 10)
            shade = int(14 * math.sin(x / 90.0) * math.cos(y / 70.0))
            r, g, b, _ = px[x, y]
            px[x, y] = (r + n + shade, g + n + shade, b + n // 2, 255)
    img = img.filter(ImageFilter.GaussianBlur(1.5))
    d = ImageDraw.Draw(img)
    # Worn paths between the buildings
    path = (164, 146, 100, 255)
    d.line([(0, 600), (300, 470), (550, 440), (800, 470), (1100, 600)], fill=path, width=46, joint="curve")
    d.line([(550, 440), (550, 680)], fill=path, width=40)
    d.line([(550, 440), (560, 0)], fill=path, width=30)
    d.ellipse((380, 330, 720, 520), fill=(150, 136, 92, 255))
    # Trees around the edge
    for _ in range(70):
        side = rnd.choice(["top", "left", "right", "bottom"])
        if side == "top":
            x, y = rnd.randint(0, w), rnd.randint(-20, 70)
        elif side == "bottom":
            x, y = rnd.randint(0, w), rnd.randint(h - 40, h + 20)
        elif side == "left":
            x, y = rnd.randint(-20, 60), rnd.randint(0, h)
        else:
            x, y = rnd.randint(w - 60, w + 20), rnd.randint(0, h)
        r = rnd.randint(26, 46)
        g = rnd.randint(70, 100)
        d.ellipse((x - r + 6, y - r + 10, x + r + 6, y + r + 10), fill=(40, 52, 30, 120))
        d.ellipse((x - r, y - r, x + r, y + r), fill=(52, g, 44, 255), outline=(36, 50, 28, 255), width=2)
        d.ellipse((x - r / 2, y - r / 1.6, x + r / 4, y - r / 6), fill=(80, g + 30, 60, 255))
    # Rocks and tufts
    for _ in range(40):
        x, y = rnd.randint(80, w - 80), rnd.randint(90, h - 60)
        if rnd.random() < 0.3:
            d.ellipse((x, y, x + 18, y + 11), fill=(140, 136, 124, 255), outline=(80, 76, 70, 255))
        else:
            for i in range(4):
                d.line((x + i * 3, y + 8, x + i * 4 - 4, y), fill=(70, 96, 50, 255), width=2)
    # A campfire on the central path
    d.ellipse((520, 600, 580, 630), fill=(60, 50, 40, 255))
    d.polygon([(535, 615), (550, 580), (565, 615)], fill=(230, 140, 40, 255))
    d.polygon([(543, 615), (550, 595), (557, 615)], fill=(250, 210, 90, 255))
    # A vignette, darker at the edges
    vignette = Image.new("L", (w, h), 0)
    vd = ImageDraw.Draw(vignette)
    for i in range(60):
        vd.rectangle((i, i, w - i, h - i), outline=int(150 * (1 - i / 60.0)))
    shade = Image.new("RGBA", (w, h), (30, 24, 16, 255))
    img = Image.composite(shade, img, vignette)
    os.makedirs(CAMP, exist_ok=True)
    img.save(os.path.join(CAMP, "backdrop.png"))


# ---------------------------------------------------------------- UI pieces

def diamond(name, size, fill, border, icon=None):
    img, d = new(size, size)
    c = size / 2
    r = size / 2 - 3
    poly(d, [(c, c - r), (c + r, c), (c, c + r), (c - r, c)], fill, outline=border, width=3)
    r2 = r - 7
    d.line([((c) * S, (c - r2) * S), ((c + r2) * S, c * S), (c * S, (c + r2) * S), ((c - r2) * S, c * S), (c * S, (c - r2) * S)], fill=border, width=1 * S)
    if icon:
        icon(d, c, size)
    save(img, UI, name)


def plus_icon(d, c, size):
    a = size * 0.16
    d.line(p(c - a, c, c + a, c), fill=GOLD, width=5 * S)
    d.line(p(c, c - a, c, c + a), fill=GOLD, width=5 * S)


def lock_icon(d, c, size):
    a = size * 0.13
    d.arc(p(c - a, c - a * 2.1, c + a, c - a * 0.1), 180, 360, fill=(170, 160, 140, 255), width=4 * S)
    d.rectangle(p(c - a * 1.4, c - a * 0.9, c + a * 1.4, c + a * 1.3), fill=(170, 160, 140, 255), outline=INK, width=2 * S)


def tab_icon(name, draw_icon):
    img, d = new(64, 64)
    draw_icon(d)
    save(img, UI, name)


def icon_camp(d):
    poly(d, [(10, 52), (32, 12), (54, 52)], CANVAS, width=3)
    poly(d, [(27, 52), (32, 34), (37, 52)], INK, width=1)


def icon_bands(d):
    for x in (18, 32, 46):
        d.ellipse(p(x - 7, 14, x + 7, 28), fill=CANVAS, outline=INK, width=2 * S)
        poly(d, [(x - 10, 52), (x - 10, 34), (x + 10, 34), (x + 10, 52)], CANVAS, width=2)


def icon_purpose(d):
    d.line(p(18, 54, 18, 10), fill=CANVAS, width=4 * S)
    poly(d, [(18, 10), (52, 18), (18, 32)], RED, width=2)


def icon_intrigue(d):
    # A sealed letter: the envelope, its flap, and a red wax seal.
    poly(d, [(8, 18), (56, 18), (56, 48), (8, 48)], CANVAS, width=3)
    d.line(p(8, 18, 32, 36, 56, 18), fill=INK, width=2 * S)
    d.ellipse(p(25, 29, 39, 43), fill=RED, outline=INK, width=2 * S)


def apple_icon():
    # The provisions icon beside Prestige and gold in the camp header: a red apple with a stem and a leaf, as in CK3.
    img, d = new(64, 64)
    d.ellipse(p(10, 16, 34, 56), fill=(186, 58, 44, 255), outline=INK, width=2 * S)
    d.ellipse(p(30, 16, 54, 56), fill=(186, 58, 44, 255), outline=INK, width=2 * S)
    d.ellipse(p(11, 18, 53, 56), fill=(186, 58, 44, 255))
    d.arc(p(16, 22, 30, 40), 200, 290, fill=(236, 140, 120, 255), width=3 * S)
    d.line(p(32, 20, 33, 8), fill=WOOD_DARK, width=3 * S)
    poly(d, [(34, 12), (48, 6), (52, 14), (40, 18)], GREEN, width=2)
    save(img, UI, "provisions")


def plate(w=300, h=44):
    img, d = new(w, h)
    poly(d, [(14, 4), (w - 6, 4), (w - 6, h - 4), (14, h - 4)], (232, 220, 186, 240), outline=INK, width=2)
    d.line(p(18, 9, w - 10, 9), fill=(150, 130, 90, 255), width=1 * S)
    d.line(p(18, h - 9, w - 10, h - 9), fill=(150, 130, 90, 255), width=1 * S)
    save(img, UI, "plate")


def bar(name, w, h, fill):
    img, d = new(w, h)
    d.rectangle(p(0, 0, w - 1, h - 1), fill=fill, outline=INK, width=1 * S)
    save(img, UI, name)


# ---------------------------------------------------------------- purpose icons (96 x 96 medallions)

def medallion(name, draw_symbol, field=(46, 36, 26, 255)):
    img, d = new(96, 96)
    d.ellipse(p(4, 4, 92, 92), fill=field, outline=GOLD, width=4 * S)
    d.ellipse(p(11, 11, 85, 85), outline=(140, 112, 56, 255), width=1 * S)
    draw_symbol(d)
    save(img, PURPOSE, name)


def sym_mercenary(d):
    # a sword over a coin
    d.ellipse(p(26, 44, 58, 76), fill=GOLD, outline=INK, width=2 * S)
    d.ellipse(p(33, 51, 51, 69), outline=(150, 118, 50, 255), width=2 * S)
    poly(d, [(60, 20), (66, 24), (40, 58), (36, 54)], (210, 210, 200, 255), width=2)
    poly(d, [(36, 50), (48, 62), (44, 66), (32, 54)], WOOD, width=2)


def sym_explorer(d):
    # a compass rose
    d.ellipse(p(22, 22, 74, 74), outline=CANVAS, width=3 * S)
    poly(d, [(48, 16), (55, 48), (48, 80), (41, 48)], CANVAS, width=2)
    poly(d, [(48, 16), (55, 48), (41, 48)], RED, width=2)
    poly(d, [(16, 48), (48, 42), (80, 48), (48, 54)], CANVAS_DARK, width=2)


def sym_freebooter(d):
    # a loot sack
    poly(d, [(30, 78), (24, 58), (36, 40), (60, 40), (72, 58), (66, 78)], CANVAS_DARK, width=3)
    poly(d, [(38, 40), (34, 28), (62, 28), (58, 40)], CANVAS, width=2)
    d.line(p(36, 40, 60, 40), fill=WOOD_DARK, width=3 * S)
    d.ellipse(p(43, 54, 53, 64), fill=GOLD, outline=INK, width=1 * S)


def sym_scholar(d):
    # an open book
    poly(d, [(48, 34), (20, 28), (20, 70), (48, 76)], CANVAS, width=2)
    poly(d, [(48, 34), (76, 28), (76, 70), (48, 76)], CANVAS_DARK, width=2)
    for y in (40, 48, 56):
        d.line(p(26, y, 42, y + 3), fill=INK, width=1 * S)
        d.line(p(54, y + 3, 70, y), fill=INK, width=1 * S)


def sym_legitimist(d):
    # a crown
    poly(d, [(22, 66), (22, 34), (35, 50), (48, 28), (61, 50), (74, 34), (74, 66)], GOLD, width=3)
    d.rectangle(p(22, 64, 74, 72), fill=GOLD, outline=INK, width=2 * S)
    for x in (34, 48, 62):
        d.ellipse(p(x - 3, 65, x + 3, 71), fill=RED)


def sym_brigand(d):
    # a mask with eye holes
    poly(d, [(18, 40), (78, 40), (74, 62), (54, 64), (48, 56), (42, 64), (22, 62)], (40, 40, 44, 255), outline=CANVAS, width=3)
    d.ellipse(p(28, 46, 42, 54), fill=(10, 8, 6, 255))
    d.ellipse(p(54, 46, 68, 54), fill=(10, 8, 6, 255))


def sym_default(d):
    d.line(p(34, 76, 34, 20), fill=CANVAS, width=4 * S)
    poly(d, [(34, 20), (70, 30), (34, 44)], GOLD, width=2)


def draw_camp():
    backdrop()
    building("command_tent", 360, 260, command_tent, frame_default)
    building("quartermasters_wagons", 260, 190, wagons, frame_default)
    building("barracks_tents", 260, 190, barracks, frame_default)
    building("surgeons_tent", 260, 190, surgeon, frame_default)
    building("scouts_lodge", 260, 190, lodge, frame_default)
    building("war_chest", 260, 190, war_chest, frame_default)
    building("default", 260, 190, default_art, frame_default)


def draw_ui():
    diamond("slot_empty", 96, (40, 34, 26, 230), GOLD, plus_icon)
    diamond("slot_locked", 96, (40, 34, 26, 180), (120, 110, 96, 255), lock_icon)
    diamond("tier_on", 64, (54, 46, 30, 255), GOLD)
    diamond("tier_off", 64, (34, 32, 30, 220), (110, 104, 92, 255))
    diamond("tier_next", 64, (34, 32, 30, 220), (220, 220, 200, 255))
    diamond("label_icon", 48, (40, 34, 26, 255), GOLD)
    tab_icon("tab_camp", icon_camp)
    tab_icon("tab_bands", icon_bands)
    tab_icon("tab_purpose", icon_purpose)
    tab_icon("tab_officers", icon_officers)
    tab_icon("tab_artifacts", icon_artifacts)
    tab_icon("tab_intrigue", icon_intrigue)
    apple_icon()
    plate()


def draw_purpose():
    medallion("mercenary", sym_mercenary)
    medallion("explorer", sym_explorer)
    medallion("freebooter", sym_freebooter)
    medallion("scholar", sym_scholar)
    medallion("legitimist", sym_legitimist)
    medallion("brigand", sym_brigand)
    medallion("default", sym_default)


# ---------------------------------------------------------------- attachment tiles (96 x 96, square) and officer medallions

def tile(name, draw_symbol, field=(40, 32, 24, 255)):
    img, d = new(96, 96)
    d.rectangle(p(4, 4, 91, 91), fill=field, outline=GOLD, width=3 * S)
    d.rectangle(p(10, 10, 85, 85), outline=(140, 112, 56, 255), width=1 * S)
    draw_symbol(d)
    save(img, ATTACHMENT, name)


def att_wheel(d):
    d.ellipse(p(22, 22, 74, 74), outline=WOOD, width=6 * S)
    d.ellipse(p(42, 42, 54, 54), fill=WOOD_DARK, outline=INK, width=1 * S)
    for a, b, c, e in ((48, 24, 48, 72), (24, 48, 72, 48), (31, 31, 65, 65), (65, 31, 31, 65)):
        d.line(p(a, b, c, e), fill=WOOD, width=3 * S)


def att_stores(d):
    crate(d, 18, 76, 30)
    crate(d, 48, 76, 30)
    crate(d, 33, 46, 30)


def att_cart(d):
    poly(d, [(18, 58), (18, 40), (70, 40), (70, 58)], WOOD, width=2)
    poly(d, [(22, 40), (30, 22), (60, 22), (68, 40)], CANVAS, width=2)
    d.ellipse(p(24, 52, 42, 70), fill=WOOD_DARK, outline=INK, width=2 * S)
    d.ellipse(p(50, 52, 68, 70), fill=WOOD_DARK, outline=INK, width=2 * S)
    d.line(p(70, 50, 84, 44), fill=WOOD_DARK, width=3 * S)


def att_guard(d):
    d.line(p(30, 80, 30, 26), fill=WOOD, width=4 * S)
    poly(d, [(30, 14), (35, 28), (25, 28)], (210, 210, 200, 255), width=2)
    poly(d, [(54, 80), (54, 44), (70, 44), (70, 80)], WOOD_DARK, width=2)
    poly(d, [(62, 22), (70, 40), (54, 40)], (230, 150, 60, 255), width=1)


def att_drill(d):
    d.line(p(48, 82, 48, 30), fill=WOOD, width=4 * S)
    d.line(p(28, 44, 68, 44), fill=WOOD, width=4 * S)
    d.ellipse(p(38, 14, 58, 34), fill=(200, 178, 110, 255), outline=INK, width=2 * S)
    poly(d, [(38, 46), (58, 46), (56, 70), (40, 70)], (200, 178, 110, 255), width=2)


def att_herbs(d):
    poly(d, [(48, 16), (70, 40), (60, 70), (48, 80), (36, 70), (26, 40)], GREEN, width=2)
    d.line(p(48, 22, 48, 82), fill=INK, width=2 * S)
    for y in (36, 50, 64):
        d.line(p(48, y, 60, y - 8), fill=INK, width=1 * S)
        d.line(p(48, y, 36, y - 8), fill=INK, width=1 * S)


def att_kennels(d):
    d.ellipse(p(32, 44, 64, 76), fill=WOOD_DARK, outline=INK, width=2 * S)
    for x, y in ((24, 30), (38, 20), (58, 20), (72, 30)):
        d.ellipse(p(x - 7, y - 7, x + 7, y + 7), fill=WOOD_DARK, outline=INK, width=2 * S)


def att_climbing(d):
    for r in (26, 19, 12):
        d.ellipse(p(48 - r, 54 - r * 0.8, 48 + r, 54 + r * 0.8), outline=(200, 178, 110, 255), width=3 * S)
    d.line(p(64, 18, 34, 46), fill=WOOD, width=4 * S)
    poly(d, [(56, 14), (76, 22), (70, 28), (60, 22)], (190, 190, 180, 255), width=2)


def att_ledger(d):
    poly(d, [(22, 26), (66, 26), (66, 78), (22, 78)], (120, 52, 40, 255), width=2)
    poly(d, [(28, 30), (62, 30), (62, 74), (28, 74)], CANVAS, width=1)
    for y in (40, 50, 60):
        d.line(p(32, y, 58, y), fill=INK, width=1 * S)
    d.line(p(78, 16, 54, 58), fill=(240, 236, 220, 255), width=4 * S)


def att_cage(d):
    d.rectangle(p(22, 20, 74, 28), fill=WOOD_DARK, outline=INK, width=2 * S)
    d.rectangle(p(22, 72, 74, 80), fill=WOOD_DARK, outline=INK, width=2 * S)
    for x in (28, 38, 48, 58, 68):
        d.line(p(x, 28, x, 72), fill=(150, 150, 150, 255), width=3 * S)


def att_claim(d):
    poly(d, [(22, 24), (70, 24), (70, 70), (22, 70)], CANVAS, width=2)
    d.ellipse(p(18, 18, 30, 30), fill=CANVAS_DARK, outline=INK, width=2 * S)
    d.ellipse(p(18, 64, 30, 76), fill=CANVAS_DARK, outline=INK, width=2 * S)
    for y in (34, 42, 50):
        d.line(p(34, y, 62, y), fill=INK, width=1 * S)
    d.ellipse(p(52, 56, 70, 74), fill=RED, outline=INK, width=2 * S)


def att_default(d):
    d.line(p(30, 74, 62, 34), fill=WOOD, width=5 * S)
    poly(d, [(50, 22), (74, 40), (66, 48), (44, 30)], (170, 170, 164, 255), width=2)


def officer(name, draw_symbol):
    img, d = new(96, 96)
    d.ellipse(p(4, 4, 92, 92), fill=(30, 38, 54, 255), outline=GOLD, width=4 * S)
    d.ellipse(p(11, 11, 85, 85), outline=(140, 112, 56, 255), width=1 * S)
    draw_symbol(d)
    save(img, OFFICER, name)


def off_guard(d):
    poly(d, [(26, 24), (70, 24), (70, 50), (48, 76), (26, 50)], BLUE, outline=CANVAS, width=3)
    d.line(p(48, 30, 48, 66), fill=GOLD, width=3 * S)
    d.line(p(32, 42, 64, 42), fill=GOLD, width=3 * S)


def off_arms(d):
    d.line(p(24, 22, 72, 70), fill=(210, 210, 200, 255), width=4 * S)
    d.line(p(72, 22, 24, 70), fill=(210, 210, 200, 255), width=4 * S)
    d.line(p(30, 62, 40, 72), fill=WOOD, width=4 * S)
    d.line(p(66, 62, 56, 72), fill=WOOD, width=4 * S)


def off_forager(d):
    for x in (36, 48, 60):
        d.line(p(x, 78, x, 34), fill=GOLD, width=2 * S)
        for y in (24, 34, 44):
            d.ellipse(p(x - 4, y, x + 4, y + 10), fill=GOLD, outline=INK, width=1 * S)


def off_physician(d):
    d.chord(p(24, 30, 72, 78), 0, 180, fill=CANVAS_DARK, outline=INK, width=2 * S)
    d.line(p(22, 54, 74, 54), fill=INK, width=2 * S)
    d.line(p(48, 18, 48, 44), fill=RED, width=5 * S)
    d.line(p(36, 30, 60, 30), fill=RED, width=5 * S)


def off_huntsman(d):
    d.arc(p(26, 18, 66, 78), 270, 90, fill=WOOD, width=5 * S)
    d.line(p(46, 20, 46, 76), fill=CANVAS, width=1 * S)
    d.line(p(22, 48, 72, 48), fill=(210, 210, 200, 255), width=2 * S)
    poly(d, [(72, 48), (64, 43), (64, 53)], (210, 210, 200, 255), width=1)


def off_paymaster(d):
    for i, y in enumerate((66, 56, 46, 36)):
        d.ellipse(p(28 + i * 2, y, 64 + i * 2, y + 14), fill=GOLD, outline=INK, width=2 * S)


def off_haggler(d):
    for x, y in ((32, 34), (48, 48), (64, 62)):
        d.ellipse(p(x - 12, y - 8, x + 12, y + 8), outline=(170, 170, 164, 255), width=4 * S)


def off_chronicler(d):
    poly(d, [(22, 30), (66, 30), (66, 74), (22, 74)], CANVAS, width=2)
    for y in (42, 52, 62):
        d.line(p(28, y, 54, y), fill=INK, width=1 * S)
    poly(d, [(76, 14), (82, 20), (56, 60), (52, 56)], (240, 236, 220, 255), width=1)
    d.line(p(54, 58, 48, 66), fill=INK, width=2 * S)


def off_spymaster(d):
    # An eye inside a hooded half-mask: the company's eyes and ears.
    poly(d, [(18, 48), (34, 34), (62, 34), (78, 48), (62, 62), (34, 62)], INK, outline=GOLD, width=2)
    d.ellipse(p(38, 38, 58, 58), fill=CANVAS, outline=GOLD, width=2 * S)
    d.ellipse(p(44, 44, 52, 52), fill=RED, outline=INK, width=1 * S)


def off_default(d):
    d.ellipse(p(36, 20, 60, 44), fill=CANVAS, outline=INK, width=2 * S)
    poly(d, [(24, 76), (28, 54), (48, 46), (68, 54), (72, 76)], CANVAS, width=2)


def icon_officers(d):
    d.ellipse(p(22, 8, 42, 28), fill=CANVAS, outline=INK, width=2 * S)
    poly(d, [(12, 56), (16, 36), (32, 30), (48, 36), (52, 56)], CANVAS, width=2)
    d.arc(p(20, 28, 44, 50), 0, 180, fill=GOLD, width=3 * S)
    d.ellipse(p(28, 44, 36, 52), fill=GOLD, outline=INK, width=1 * S)
    poly(d, [(46, 14), (56, 10), (60, 20), (50, 24)], GOLD, width=1)



def icon_artifacts(d):
    # A chalice with a gem.
    poly(d, [(16, 12), (48, 12), (44, 30), (20, 30)], GOLD, width=2)
    d.line(p(32, 30, 32, 46), fill=GOLD, width=4 * S)
    poly(d, [(20, 52), (44, 52), (40, 46), (24, 46)], GOLD, width=2)
    d.ellipse(p(27, 15, 37, 25), fill=RED, outline=INK, width=1 * S)


def star(d, cx, cy, r, fill):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    poly(d, pts, fill, width=1)


# Each rarity's look: the ring (matching the rarity's text colour), the field, the metal of the object,
# and how many stars sit around the ring.
RARITIES = {
    "common": {"ring": (190, 190, 182, 255), "field": (44, 40, 36, 255), "metal": (150, 146, 136, 255), "stars": 0},
    "masterwork": {"ring": (127, 178, 229, 255), "field": (30, 38, 52, 255), "metal": (178, 190, 204, 255), "stars": 0},
    "famed": {"ring": (199, 140, 230, 255), "field": (44, 30, 54, 255), "metal": (214, 214, 224, 255), "stars": 3},
    "illustrious": {"ring": (242, 193, 78, 255), "field": (58, 40, 22, 255), "metal": (230, 190, 90, 255), "stars": 5},
}


def artifact_medal(folder, name, rarity, draw_symbol):
    look = RARITIES[rarity]
    img, d = new(96, 96)
    d.ellipse(p(4, 4, 92, 92), fill=look["field"], outline=look["ring"], width=4 * S)
    d.ellipse(p(11, 11, 85, 85), outline=INK, width=1 * S)
    if rarity == "illustrious":
        # Rays behind the object.
        for k in range(12):
            a = k * math.pi / 6
            d.line(p(48 + 18 * math.cos(a), 48 + 18 * math.sin(a), 48 + 36 * math.cos(a), 48 + 36 * math.sin(a)), fill=(120, 90, 40, 255), width=2 * S)
    if rarity in ("masterwork", "famed", "illustrious"):
        d.ellipse(p(8, 8, 88, 88), outline=look["ring"], width=1 * S)
    draw_symbol(d, look["metal"])
    for k in range(look["stars"]):
        # Stars along the top of the ring.
        a = -math.pi / 2 + (k - (look["stars"] - 1) / 2) * 0.42
        star(d, 48 + 40 * math.cos(a), 48 + 40 * math.sin(a), 5, look["ring"])
    save(img, folder, name)


def art_helm(d, metal):
    poly(d, [(28, 62), (28, 40), (34, 28), (48, 22), (62, 28), (68, 40), (68, 62), (56, 62), (56, 48), (40, 48), (40, 62)], metal)
    d.line(p(48, 22, 48, 46), fill=INK, width=2 * S)
    d.line(p(40, 48, 56, 48), fill=INK, width=2 * S)


def art_armour(d, metal):
    poly(d, [(34, 22), (42, 26), (54, 26), (62, 22), (72, 34), (64, 40), (64, 72), (32, 72), (32, 40), (24, 34)], metal)
    for y in (40, 50, 60):
        d.line(p(34, y, 62, y), fill=INK, width=1 * S)
    d.line(p(42, 26, 48, 34, 54, 26), fill=INK, width=2 * S)


def art_blade(d, metal):
    poly(d, [(46, 16), (50, 16), (52, 58), (44, 58)], metal, width=2)
    d.line(p(48, 20, 48, 56), fill=INK, width=1 * S)
    poly(d, [(34, 58), (62, 58), (62, 63), (34, 63)], WOOD, width=2)
    poly(d, [(45, 63), (51, 63), (51, 76), (45, 76)], WOOD_DARK, width=1)
    d.ellipse(p(43, 75, 53, 83), fill=metal, outline=INK, width=1 * S)


def art_circlet(d, metal):
    d.ellipse(p(24, 40, 72, 66), outline=INK, width=8 * S)
    d.ellipse(p(24, 40, 72, 66), outline=metal, width=5 * S)
    poly(d, [(40, 42), (44, 30), (48, 40), (52, 30), (56, 42)], metal, width=2)
    d.ellipse(p(44, 34, 52, 42), fill=RED, outline=INK, width=1 * S)


def art_charm(d, metal):
    d.arc(p(32, 16, 64, 48), 200, 340, fill=INK, width=3 * S)
    d.ellipse(p(32, 38, 64, 70), fill=metal, outline=INK, width=2 * S)
    d.ellipse(p(40, 46, 56, 62), fill=GREEN, outline=INK, width=1 * S)


def art_standard(d, metal):
    d.line(p(34, 16, 34, 80), fill=WOOD_DARK, width=4 * S)
    d.ellipse(p(30, 12, 38, 20), fill=metal, outline=INK, width=1 * S)
    poly(d, [(36, 22), (68, 22), (60, 36), (68, 50), (36, 50)], RED, width=2)
    d.ellipse(p(44, 28, 56, 44), fill=metal, outline=INK, width=1 * S)


def art_war_table(d, metal):
    poly(d, [(20, 44), (76, 44), (70, 58), (26, 58)], WOOD, width=2)
    d.line(p(30, 58, 28, 76), fill=WOOD_DARK, width=3 * S)
    d.line(p(66, 58, 68, 76), fill=WOOD_DARK, width=3 * S)
    poly(d, [(30, 30), (66, 30), (62, 46), (34, 46)], CANVAS, width=2)
    d.line(p(38, 36, 46, 40, 54, 34, 60, 40), fill=RED, width=1 * S)
    d.ellipse(p(44, 32, 50, 38), fill=metal, outline=INK, width=1 * S)


def art_reliquary(d, metal):
    poly(d, [(26, 46), (70, 46), (70, 72), (26, 72)], WOOD, width=2)
    poly(d, [(24, 46), (48, 28), (72, 46)], metal, width=2)
    d.line(p(48, 50, 48, 68), fill=metal, width=3 * S)
    d.line(p(40, 56, 56, 56), fill=metal, width=3 * S)


def art_trophy_rack(d, metal):
    d.line(p(24, 76, 70, 20), fill=WOOD_DARK, width=3 * S)
    d.line(p(72, 76, 26, 20), fill=WOOD_DARK, width=3 * S)
    poly(d, [(66, 16), (76, 14), (72, 24)], metal, width=1)
    poly(d, [(30, 16), (20, 14), (24, 24)], metal, width=1)
    poly(d, [(36, 38), (60, 38), (60, 56), (48, 68), (36, 56)], BLUE, width=2)
    d.line(p(48, 40, 48, 64), fill=metal, width=2 * S)


def art_gem(d, metal):
    poly(d, [(48, 20), (70, 40), (48, 78), (26, 40)], (120, 60, 140, 255), outline=metal, width=3)
    d.line(p(26, 40, 70, 40), fill=metal, width=2 * S)
    d.line(p(38, 40, 48, 20, 58, 40, 48, 78, 38, 40), fill=(200, 170, 220, 255), width=1 * S)


ARTIFACT_TYPES = {
    "helm": art_helm, "armour": art_armour, "blade": art_blade, "circlet": art_circlet, "charm": art_charm,
    "standard": art_standard, "war_table": art_war_table, "reliquary": art_reliquary, "trophy_rack": art_trophy_rack,
}


def draw_artifact():
    # One image per type and rarity (helm_common ... trophy_rack_illustrious), and the default (a gem) for
    # types with no art, also per rarity. The plain <type>.png and default.png are the common ones.
    for kind, draw_symbol in list(ARTIFACT_TYPES.items()) + [("default", art_gem)]:
        for rarity in RARITIES:
            artifact_medal(ARTIFACT, kind + "_" + rarity, rarity, draw_symbol)
        artifact_medal(ARTIFACT, kind, "common", draw_symbol)


def draw_attachment():
    tile("spare_axles", att_wheel)
    tile("reserve_stores", att_stores)
    tile("sutlers_cart", att_cart)
    tile("guard_posts", att_guard)
    tile("drill_posts", att_drill)
    tile("herb_carts", att_herbs)
    tile("kennels", att_kennels)
    tile("climbing_gear", att_climbing)
    tile("ledger_clerks", att_ledger)
    tile("ransom_cages", att_cage)
    tile("letters_of_claim", att_claim)
    tile("default", att_default)


def draw_officer():
    officer("captain_of_the_guard", off_guard)
    officer("master_at_arms", off_arms)
    officer("chief_forager", off_forager)
    officer("physician", off_physician)
    officer("huntsman", off_huntsman)
    officer("paymaster", off_paymaster)
    officer("man_haggler", off_haggler)
    officer("chronicler", off_chronicler)
    officer("spymaster", off_spymaster)
    officer("default", off_default)


def draw_event():
    """The event window's backdrop (C15): 760x760, a road at dusk with a fire. The two characters stand over its
    lower half, so the detail sits in the sky and the far hills."""
    w = h = 760
    img, d = new(w, h, (0, 0, 0, 255))
    top, bottom = (46, 40, 62), (196, 120, 70)
    for y in range(h * S):
        t = min(1.0, y / (h * S * 0.62))
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        d.line([(0, y), (w * S, y)], fill=c)
    d.ellipse(p(470, 300, 590, 420), fill=(240, 196, 120, 255))
    rnd = random.Random(15)
    for layer, (base, colour) in enumerate([(430, (92, 70, 82, 255)), (480, (66, 52, 60, 255)), (540, (44, 36, 40, 255))]):
        pts = [(0, h)]
        x = 0
        while x <= w:
            pts.append((x, base - rnd.randint(10, 60) + layer * 6))
            x += rnd.randint(50, 110)
        pts += [(w, base - 20), (w, h)]
        d.polygon([(px * S, py * S) for px, py in pts], fill=colour)
    d.rectangle(p(0, 560, w, h), fill=(34, 28, 26, 255))
    d.polygon([(330 * S, 560 * S), (430 * S, 560 * S), (620 * S, h * S), (140 * S, h * S)], fill=(70, 56, 44, 255))
    for i in range(6):
        cx = 120 + i * 105 + rnd.randint(-20, 20)
        d.line(p(cx, 470 - rnd.randint(0, 30), cx, 560), fill=(30, 26, 26, 255), width=5 * S)
        d.ellipse(p(cx - 26, 420 - rnd.randint(0, 30), cx + 26, 490), fill=(30, 34, 30, 255))
    d.ellipse(p(355, 640, 405, 660), fill=(30, 22, 18, 255))
    poly(d, [(362, 650), (380, 600), (398, 650)], (236, 150, 60, 255), outline=None)
    poly(d, [(370, 650), (380, 618), (390, 650)], (250, 214, 120, 255), outline=None)
    glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse(p(300, 570, 460, 720), fill=(250, 160, 60, 70))
    img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(30 * S)))
    save(img, EVENT, "default")


GROUPS = {"camp": draw_camp, "ui": draw_ui, "purpose": draw_purpose, "attachment": draw_attachment, "officer": draw_officer, "artifact": draw_artifact, "event": draw_event}

if __name__ == "__main__":
    args = sys.argv[1:]
    FORCE = "--force" in args
    names = [a for a in args if a != "--force"] or list(GROUPS)
    for group in names:
        if group not in GROUPS:
            sys.exit("Unknown group %s; use %s" % (group, ", ".join(GROUPS)))
        GROUPS[group]()
    print("Placeholder art is in", os.path.normpath(ROOT))
