"""Generate Microsoft Store screenshots for Caps Lock Viewer from the real icon assets."""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PREVIEW = os.path.join(ROOT, "preview")
OUT = os.path.join(ROOT, "store-screenshots")
os.makedirs(OUT, exist_ok=True)

W, H = 1920, 1080
FONTS = "C:/Windows/Fonts/"
def font(name, size): return ImageFont.truetype(FONTS + name, size)

f_title   = font("segoeuib.ttf", 76)
f_sub     = font("segoeui.ttf", 30)
f_cap     = font("seguisb.ttf", 30)
f_menu    = font("segoeui.ttf", 23)
f_clock   = font("segoeui.ttf", 17)
f_clock2  = font("segoeui.ttf", 15)
f_label   = font("seguisb.ttf", 34)
f_small   = font("segoeui.ttf", 24)

ON  = Image.open(os.path.join(PREVIEW, "on-128.png")).convert("RGBA")
OFF = Image.open(os.path.join(PREVIEW, "off-128.png")).convert("RGBA")

def wallpaper():
    """Windows 11 style blue/teal bloom gradient."""
    bg = Image.new("RGB", (W, H), (12, 18, 38))
    top, bot = (20, 40, 92), (8, 12, 28)
    px = bg.load()
    for y in range(H):
        t = y / H
        px2 = tuple(int(top[i] + (bot[i] - top[i]) * t) for i in range(3))
        for x in range(W):
            px[x, y] = px2
    # soft radial bloom
    bloom = Image.new("L", (W, H), 0)
    bd = ImageDraw.Draw(bloom)
    bd.ellipse([W*0.30, -H*0.45, W*1.05, H*0.75], fill=120)
    bloom = bloom.filter(ImageFilter.GaussianBlur(220))
    glow = Image.new("RGB", (W, H), (40, 120, 210))
    bg = Image.composite(glow, bg, bloom)
    return bg.convert("RGBA")

def rrect(d, box, r, fill=None, outline=None, width=1):
    d.rounded_rectangle(box, radius=r, fill=fill, outline=outline, width=width)

def paste(base, img, xy):
    base.alpha_composite(img, xy)

def start_logo(size):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    g = int(size * 0.10); c = (96, 205, 255, 255)
    cell = (size - g) // 2
    for ox, oy in [(0, 0), (cell + g, 0), (0, cell + g), (cell + g, cell + g)]:
        d.rounded_rectangle([ox, oy, ox + cell - g, oy + cell - g], radius=int(cell*0.16), fill=c)
    return img

def taskbar(base, highlight=True):
    d = ImageDraw.Draw(base)
    bar = Image.new("RGBA", (W, 60), (24, 24, 28, 245))
    paste(base, bar, (0, H - 60))
    d.line([(0, H - 60), (W, H - 60)], fill=(255, 255, 255, 22), width=1)
    cy = H - 30
    # centered cluster: start + a few neutral app glyphs
    sl = start_logo(26); paste(base, sl, (W//2 - 90, cy - 13))
    for i, col in enumerate([(120,170,235),(235,180,120),(150,220,170),(210,150,210)]):
        x = W//2 - 40 + i*34
        d.rounded_rectangle([x, cy-12, x+24, cy+12], radius=6, fill=col + (235,))
    # right tray
    tx = W - 300
    # chevron
    d.line([(tx, cy+3),(tx+7, cy-4)], fill=(220,220,225,235), width=2)
    d.line([(tx+7, cy-4),(tx+14, cy+3)], fill=(220,220,225,235), width=2)
    # wifi (arc-ish)
    wx = tx + 38
    for rr, al in [(12,120),(8,180),(4,255)]:
        d.arc([wx-rr, cy-rr+4, wx+rr, cy+rr+4], 215, 325, fill=(225,225,230,al), width=2)
    d.ellipse([wx-2, cy+5, wx+2, cy+9], fill=(225,225,230,255))
    # speaker
    sx = tx + 74
    d.polygon([(sx-6,cy-3),(sx-1,cy-3),(sx+4,cy-8),(sx+4,cy+8),(sx-1,cy+3),(sx-6,cy+3)], fill=(225,225,230,235))
    d.arc([sx+4, cy-7, sx+14, cy+7], 300, 60, fill=(225,225,230,235), width=2)
    # OUR cyan A icon
    ax = tx + 112
    icon = ON.resize((26, 26), Image.LANCZOS)
    if highlight:
        d.rounded_rectangle([ax-7, cy-16, ax+33, cy+16], radius=8, fill=(255,255,255,28))
    paste(base, icon, (ax, cy - 13))
    # clock
    cd = ImageDraw.Draw(base)
    cd.text((W - 58, cy - 16), "10:48 AM", font=f_clock, fill=(235,235,238,255), anchor="mm")
    cd.text((W - 58, cy + 4), "5/28/2026", font=f_clock2, fill=(205,205,210,255), anchor="mm")
    return ax, cy

UI = os.path.join(ROOT, "preview", "ui")
def ui(name): return Image.open(os.path.join(UI, name)).convert("RGBA")

def light_wallpaper():
    bg = Image.new("RGB", (W, H), (226, 234, 246))
    bloom = Image.new("L", (W, H), 0)
    ImageDraw.Draw(bloom).ellipse([W*0.25, -H*0.5, W*1.1, H*0.8], fill=150)
    bloom = bloom.filter(ImageFilter.GaussianBlur(240))
    glow = Image.new("RGB", (W, H), (170, 205, 245))
    return Image.composite(glow, bg, bloom).convert("RGBA")

def window(client, light, height):
    """The rendered client area inside a Windows 11 frame: title bar, rounded corners, shadow."""
    tb = 40
    w0, h0 = client.size
    win = Image.new("RGBA", (w0, h0 + tb), (243,243,243,255) if light else (32,32,32,255))
    d = ImageDraw.Draw(win)
    icon = ON.resize((18, 18), Image.LANCZOS)
    win.alpha_composite(icon, (14, 11))
    fg = (27,27,27,255) if light else (235,235,235,255)
    d.text((42, 20), "Caps Lock Viewer", font=font("segoeui.ttf", 14), fill=fg, anchor="lm")
    for i, glyph in enumerate(["min", "max", "close"]):
        cx = w0 - 25 - (2 - i) * 46
        col = fg if glyph != "max" else ((170,170,170,255) if light else (110,110,110,255))
        if glyph == "min": d.line([(cx-5, 20), (cx+5, 20)], fill=col, width=1)
        if glyph == "max": d.rectangle([cx-5, 15, cx+5, 25], outline=col)
        if glyph == "close":
            d.line([(cx-5, 15), (cx+5, 25)], fill=col, width=1); d.line([(cx-5, 25), (cx+5, 15)], fill=col, width=1)
    win.alpha_composite(client, (0, tb))
    scale = height / win.size[1]
    win = win.resize((int(win.size[0] * scale), height), Image.LANCZOS)
    mask = Image.new("L", win.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, win.size[0]-1, win.size[1]-1], radius=10, fill=255)
    out = Image.new("RGBA", (win.size[0] + 120, win.size[1] + 120), (0,0,0,0))
    sh = Image.new("RGBA", out.size, (0,0,0,0))
    ImageDraw.Draw(sh).rounded_rectangle([60, 74, 60+win.size[0], 74+win.size[1]], radius=12, fill=(0,0,0,110 if not light else 60))
    out.alpha_composite(sh.filter(ImageFilter.GaussianBlur(26)))
    framed = Image.new("RGBA", win.size, (0,0,0,0)); framed.paste(win, (0,0), mask)
    out.alpha_composite(framed, (60, 60))
    return out

def headline(base, title, sub, x, y, light=False):
    d = ImageDraw.Draw(base)
    tc = (20,24,32,255) if light else (245,247,250,255)
    sc = (70,78,92,255) if light else (200,208,220,255)
    yy = y
    for line in title.split("\n"):
        d.text((x, yy), line, font=font("segoeuib.ttf", 64), fill=tc); yy += 78
    yy += 14
    for line in sub.split("\n"):
        d.text((x, yy), line, font=f_sub, fill=sc); yy += 42

def shot_window():
    base = wallpaper()
    headline(base, "Know your lock keys\nat a glance", "Caps Lock, Num Lock and Scroll Lock,\nlive in the tray and in one clear window.\nAbout 10 MB of RAM.", 140, 300)
    win = window(ui("settings-dark.png"), False, 960)
    base.alpha_composite(win, (W - win.size[0] - 120, -10))
    taskbar(base, highlight=True)
    base.convert("RGB").save(os.path.join(OUT, "01-window.png"))

def shot_alert():
    base = wallpaper()
    d = ImageDraw.Draw(base)
    d.text((W//2, 300), "A heads-up where you're looking", font=font("segoeuib.ttf", 64), fill=(245,247,250,255), anchor="mm")
    d.text((W//2, 380), "Press Caps Lock and a short alert shows on the screen you're using,", font=f_sub, fill=(200,208,220,255), anchor="mm")
    d.text((W//2, 424), "so you never type a password in capitals again.", font=f_sub, fill=(200,208,220,255), anchor="mm")
    pill = ui("alert-on-dark.png")
    base.alpha_composite(pill, (W//2 - pill.size[0]//2, H - 60 - 40 - pill.size[1]))
    off = ui("alert-off-dark.png").resize((pill.size[0]*2//3, pill.size[1]*2//3), Image.LANCZOS)
    base.alpha_composite(off, (W//2 - off.size[0]//2, 540))
    d.text((W//2, 530), "and when it turns off", font=f_small, fill=(170,185,205,255), anchor="mm")
    taskbar(base, highlight=True)
    base.convert("RGB").save(os.path.join(OUT, "02-alert.png"))

def shot_light():
    base = light_wallpaper()
    headline(base, "Matches your\nWindows theme", "Light or dark, the window, the tray icons\nand the alert follow your settings.", 140, 320, light=True)
    win = window(ui("settings-light.png"), True, 960)
    base.alpha_composite(win, (W - win.size[0] - 120, -10))
    pill = ui("alert-on-light.png")
    base.alpha_composite(pill, (140, 660))
    base.convert("RGB").save(os.path.join(OUT, "03-light.png"))

for old in ("01-hero.png", "02-menu.png", "03-states.png"):
    try: os.remove(os.path.join(OUT, old))
    except FileNotFoundError: pass
shot_window()
shot_alert()
shot_light()
print("done:", sorted(os.listdir(OUT)))
