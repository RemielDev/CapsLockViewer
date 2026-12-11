"""Mac App Store screenshots (2880 x 1800) from the app's own renders in store/ui.

Regenerate the renders first:  "build/Caps Lock Viewer.app/Contents/MacOS/CapsLockViewer" --render store/ui
Then:  uv run --with pillow python store/make_shots.py
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
UI = os.path.join(HERE, "ui")
OUT = os.path.join(HERE, "screenshots")
os.makedirs(OUT, exist_ok=True)
W, H = 2880, 1800
CYAN = (0, 168, 255)


def font(size, bold=False):
    for path in ["/System/Library/Fonts/SFNS.ttf", "/System/Library/Fonts/Helvetica.ttc"]:
        try:
            f = ImageFont.truetype(path, size)
            if bold:
                try:
                    f.set_variation_by_name("Bold")
                except Exception:
                    pass
            return f
        except OSError:
            continue
    return ImageFont.load_default()


def ui(name):
    return Image.open(os.path.join(UI, name)).convert("RGBA")


def wallpaper(light=False):
    if light:
        top, bottom, glow = (214, 228, 248), (236, 242, 252), (160, 205, 250)
    else:
        top, bottom, glow = (18, 30, 66), (8, 12, 30), (30, 110, 210)
    bg = Image.new("RGB", (W, H))
    px = bg.load()
    for y in range(H):
        t = y / H
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        for x in range(W):
            px[x, y] = c
    bloom = Image.new("L", (W, H), 0)
    ImageDraw.Draw(bloom).ellipse([W * 0.3, -H * 0.5, W * 1.1, H * 0.8], fill=140)
    bloom = bloom.filter(ImageFilter.GaussianBlur(300))
    return Image.composite(Image.new("RGB", (W, H), glow), bg, bloom).convert("RGBA")


def glyph(size, on=True, ink=(255, 255, 255, 255)):
    """The menu bar glyph: cyan rounded square with a white A, or an outline."""
    s = size * 4
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pad = int(s * 0.06)
    r = int(s * 0.22)
    if on:
        d.rounded_rectangle([pad, pad, s - pad, s - pad], radius=r, fill=CYAN + (255,))
    else:
        w = int(s * 0.08)
        d.rounded_rectangle([pad + w // 2, pad + w // 2, s - pad - w // 2, s - pad - w // 2], radius=r, outline=ink, width=w)
    f = font(int(s * 0.72), bold=True)
    d.text((s / 2, s / 2 + s * 0.02), "A", font=f, fill=(255, 255, 255, 255) if on else ink, anchor="mm")
    return img.resize((size, size), Image.LANCZOS)


def menu_bar(base, light=False, highlight=True):
    """A plain macOS-style menu bar with status icons on the right and the Caps Lock icon among them."""
    h = 74
    bar = Image.new("RGBA", (W, h), (255, 255, 255, 120) if light else (20, 24, 36, 150))
    base.alpha_composite(bar, (0, 0))
    d = ImageDraw.Draw(base)
    ink = (20, 20, 24, 255) if light else (245, 245, 248, 255)
    d.text((2600, h // 2), "Thu 11 Dec  9:41", font=font(30), fill=ink, anchor="mm")
    x = 2400
    # battery
    d.rounded_rectangle([x - 22, h // 2 - 12, x + 22, h // 2 + 12], radius=6, outline=ink, width=3)
    d.rectangle([x - 16, h // 2 - 6, x + 10, h // 2 + 6], fill=ink)
    # wifi
    wx = x - 90
    for rr in (22, 14, 6):
        d.arc([wx - rr, h // 2 - rr + 8, wx + rr, h // 2 + rr + 8], 220, 320, fill=ink, width=4)
    # caps lock
    cx = x - 170
    if highlight:
        hl = Image.new("RGBA", base.size, (0, 0, 0, 0))
        ImageDraw.Draw(hl).rounded_rectangle([cx - 30, 8, cx + 30, h - 8], radius=12,
                                             fill=(255, 255, 255, 40) if not light else (0, 0, 0, 25))
        base.alpha_composite(hl)
    g = glyph(40, on=True)
    base.alpha_composite(g, (cx - 20, h // 2 - 20))
    return cx


def framed(client, light=False, height=1500):
    """The rendered window inside a macOS frame: traffic lights, rounded corners, shadow."""
    w0, h0 = client.size
    win = client.copy()
    d = ImageDraw.Draw(win)
    for i, col in enumerate([(255, 95, 87), (254, 188, 46), (40, 200, 64)]):
        d.ellipse([34 + i * 40, 30, 58 + i * 40, 54], fill=col + (255,))
    scale = height / h0
    win = win.resize((int(w0 * scale), height), Image.LANCZOS)
    mask = Image.new("L", win.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, win.size[0] - 1, win.size[1] - 1], radius=26, fill=255)
    out = Image.new("RGBA", (win.size[0] + 200, win.size[1] + 200), (0, 0, 0, 0))
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([100, 124, 100 + win.size[0], 124 + win.size[1]], radius=30,
                                         fill=(0, 0, 0, 70 if light else 140))
    out.alpha_composite(sh.filter(ImageFilter.GaussianBlur(40)))
    body = Image.new("RGBA", win.size, (0, 0, 0, 0))
    body.paste(win, (0, 0), mask)
    out.alpha_composite(body, (100, 100))
    return out


def headline(base, title, sub, x, y, light=False):
    d = ImageDraw.Draw(base)
    tc = (20, 24, 32, 255) if light else (245, 247, 250, 255)
    sc = (70, 78, 92, 255) if light else (200, 208, 220, 255)
    for line in title.split("\n"):
        d.text((x, y), line, font=font(116, bold=True), fill=tc)
        y += 136
    y += 30
    for line in sub.split("\n"):
        d.text((x, y), line, font=font(54), fill=sc)
        y += 74


def pill(name, scale=1.6):
    img = ui(name)
    img = img.resize((int(img.size[0] * scale), int(img.size[1] * scale)), Image.LANCZOS)
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, img.size[0] - 1, img.size[1] - 1], radius=img.size[1] // 2, fill=255)
    out = Image.new("RGBA", (img.size[0] + 120, img.size[1] + 120), (0, 0, 0, 0))
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([60, 74, 60 + img.size[0], 74 + img.size[1]], radius=img.size[1] // 2, fill=(0, 0, 0, 120))
    out.alpha_composite(sh.filter(ImageFilter.GaussianBlur(24)))
    body = Image.new("RGBA", img.size, (0, 0, 0, 0))
    body.paste(img, (0, 0), mask)
    out.alpha_composite(body, (60, 60))
    return out


def shot_menubar():
    base = wallpaper()
    cx = menu_bar(base)
    d = ImageDraw.Draw(base)
    d.text((cx, 150), "Caps Lock is on", font=font(40, bold=True), fill=(180, 225, 255, 255), anchor="mm")
    d.line([(cx, 120), (cx, 84)], fill=(120, 200, 255, 220), width=4)
    headline(base, "Caps Lock,\nin your menu bar", "A cyan A while Caps Lock is on.\nAn outline while it's off.\nAbout 14 MB of memory.", 220, 620)
    win = framed(ui("settings-dark.png"), height=1440)
    base.alpha_composite(win, (W - win.size[0] - 140, 170))
    base.convert("RGB").save(os.path.join(OUT, "01-menubar.png"))


def shot_alert():
    base = wallpaper()
    menu_bar(base, highlight=False)
    d = ImageDraw.Draw(base)
    d.text((W // 2, 520), "A heads-up where you're looking", font=font(116, bold=True), fill=(245, 247, 250, 255), anchor="mm")
    d.text((W // 2, 660), "Press Caps Lock and a short alert shows on the screen you're using,", font=font(54), fill=(200, 208, 220, 255), anchor="mm")
    d.text((W // 2, 734), "so you never type a password in capitals again.", font=font(54), fill=(200, 208, 220, 255), anchor="mm")
    on = pill("alert-on-dark.png", 1.9)
    base.alpha_composite(on, (W // 2 - on.size[0] // 2, H - on.size[1] - 160))
    off = pill("alert-off-dark.png", 1.3)
    d.text((W // 2, 900), "and when it turns off", font=font(44), fill=(170, 185, 205, 255), anchor="mm")
    base.alpha_composite(off, (W // 2 - off.size[0] // 2, 930))
    base.convert("RGB").save(os.path.join(OUT, "02-alert.png"))


def shot_light():
    base = wallpaper(light=True)
    menu_bar(base, light=True)
    headline(base, "Light or dark,\nit fits right in", "Native controls that follow your\nappearance. No account, no tracking,\nno keyboard monitoring.", 220, 560, light=True)
    win = framed(ui("settings-light.png"), light=True, height=1440)
    base.alpha_composite(win, (W - win.size[0] - 140, 170))
    base.convert("RGB").save(os.path.join(OUT, "03-light.png"))


shot_menubar()
shot_alert()
shot_light()
print("done:", sorted(os.listdir(OUT)))
