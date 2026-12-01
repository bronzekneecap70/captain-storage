"""Captain Gigabeard and Parrot-byte: every picture of the mascot comes from this one script.

Run it from this folder (Python 3 + Pillow):   python make_art.py
It writes:
  app.ico, icon.png             the .exe icon (head on a dark tile with a crimson edge) and a PNG copy for the README
  bust.png, full-body.png       the mascot pictures (family rule: icon, bust and full body)
  holiday-preview.png           all 8 holiday costumes, for a quick look
  ../src/CaptainStorage.App/Art/CaptainArt.cs   the sprites as text rows for the program (one per costume)
The sprite and the costumes are the approved concept art (Pixel Posse sheet 2 and the holiday sheet).
"""
import random
from PIL import Image, ImageDraw

HERE = __file__.rsplit("/", 1)[0] if "/" in __file__ else "."

# ---------------- pixel canvas ----------------
class C:
    def __init__(s, w, h, pal): s.w, s.h, s.pal = w, h, pal; s.g = [["."] * w for _ in range(h)]
    def p(s, x, y, c):
        if 0 <= x < s.w and 0 <= y < s.h: s.g[y][x] = c
    def r(s, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1): s.p(x, y, c)
    def circ(s, cx, cy, rad, c, ring=False):
        for y in range(cy - rad, cy + rad + 1):
            for x in range(cx - rad, cx + rad + 1):
                d = (x - cx) ** 2 + (y - cy) ** 2
                if d <= rad * rad + rad and (not ring or d >= (rad - 1) ** 2): s.p(x, y, c)
    def line(s, x0, y0, x1, y1, c):
        n = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(n + 1): s.p(round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n), c)
    def outline(s, oc="K"):
        out = [row[:] for row in s.g]
        for y in range(s.h):
            for x in range(s.w):
                if s.g[y][x] != ".": continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    xx, yy = x + dx, y + dy
                    if 0 <= xx < s.w and 0 <= yy < s.h and s.g[yy][xx] != ".": out[y][x] = oc; break
        s.g = out
    def img(s, k):
        im = Image.new("RGBA", (s.w * k, s.h * k), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
        for y, row in enumerate(s.g):
            for x, c in enumerate(row):
                if c != ".": d.rectangle([x * k, y * k, x * k + k - 1, y * k + k - 1], fill=s.pal[c] + (255,))
        return im



# ---------------- the Captain (with Parrot-byte on his shoulder) ----------------
def captain():
    pal = {"K": (10, 12, 24), "k": (26, 24, 34), "E": (210, 156, 116), "e": (170, 118, 84), "W": (240, 234, 219), "w": (196, 188, 168),
           "N": (34, 56, 112), "n": (22, 36, 78), "C": (190, 40, 60), "c": (130, 26, 42), "S": (196, 204, 216), "M": (120, 130, 148),
           "B": (58, 108, 196), "A": (150, 196, 240), "R": (228, 50, 44), "r": (170, 30, 30), "Y": (250, 204, 40), "U": (40, 120, 220)}
    c = C(46, 62, pal)
    # tricorn hat with skull and crossbones
    c.r(14, 1, 29, 8, "k"); c.r(8, 6, 13, 9, "k"); c.r(30, 6, 35, 9, "k"); c.r(6, 8, 37, 10, "k")
    c.r(8, 10, 35, 10, "C")
    c.r(20, 3, 23, 5, "W"); c.p(21, 4, "k"); c.p(22, 4, "k"); c.r(21, 6, 22, 6, "W")
    c.p(18, 6, "W"); c.p(25, 6, "W"); c.p(19, 7, "W"); c.p(24, 7, "W")
    # long black hair, face, eye patch
    c.r(12, 11, 13, 22, "k"); c.r(30, 11, 31, 22, "k")
    c.r(14, 11, 29, 24, "E"); c.r(28, 11, 29, 24, "e")
    c.line(14, 12, 29, 11, "k"); c.r(23, 13, 26, 16, "k")
    c.r(16, 14, 18, 15, "W"); c.p(18, 15, "k"); c.r(16, 13, 18, 13, "k")
    c.r(20, 16, 21, 18, "e")
    # big black beard with a grin (one silver tooth)
    c.r(14, 19, 29, 27, "k"); c.r(16, 28, 27, 29, "k"); c.r(19, 30, 24, 30, "k")
    c.r(17, 20, 26, 21, "W"); c.p(22, 20, "S"); c.r(17, 22, 26, 22, "c")
    # navy coat with crimson trim, bone shirt, belt
    c.r(10, 31, 33, 50, "N"); c.r(31, 31, 33, 50, "n")
    c.r(19, 31, 24, 40, "W"); c.r(19, 31, 19, 50, "C"); c.r(24, 31, 24, 50, "C")
    c.r(10, 41, 33, 42, "k"); c.r(20, 41, 23, 42, "S")
    c.r(9, 47, 10, 51, "N"); c.r(33, 47, 34, 51, "n")
    for y in (33, 36, 39): c.p(17, y, "S"); c.p(26, y, "S")
    # sleeves: hook on the right
    c.r(34, 31, 37, 44, "N"); c.r(34, 43, 37, 44, "C"); c.r(35, 45, 36, 47, "S"); c.r(36, 48, 38, 48, "S"); c.p(38, 47, "S"); c.p(38, 46, "S")
    c.r(6, 31, 9, 38, "N"); c.r(6, 38, 9, 39, "C")
    # pants, boot, peg leg
    c.r(12, 51, 31, 54, "n"); c.r(12, 55, 19, 57, "n"); c.r(11, 58, 19, 61, "k")
    c.r(25, 55, 28, 56, "n"); c.r(26, 57, 27, 61, "M")
    # treasure chest full of files under his left arm
    c.r(0, 44, 17, 56, "c"); c.r(0, 44, 17, 45, "C"); c.r(0, 50, 17, 50, "M"); c.r(4, 44, 5, 56, "M"); c.r(12, 44, 13, 56, "M")
    c.r(7, 48, 10, 51, "S"); c.p(8, 50, "k"); c.p(9, 50, "k")
    for i, (x, h) in enumerate(((1, 8), (5, 11), (9, 9), (13, 7))):   # file folders sticking out
        c.r(x, 44 - h, x + 3, 43, "W"); c.r(x, 44 - h, x + 1, 44 - h, "B" if i % 2 else "A"); c.r(x + 3, 44 - h + 1, x + 3, 43, "w")
    c.r(6, 40, 9, 43, "E")                    # hand holding the chest
    # Parrot-byte, a scarlet macaw on his shoulder
    c.r(35, 18, 40, 22, "R"); c.r(36, 17, 39, 17, "R")          # head
    c.r(37, 19, 39, 21, "W"); c.p(38, 20, "k")                  # white face patch and eye
    c.r(41, 19, 42, 21, "k"); c.p(43, 21, "k"); c.p(42, 22, "k") # hooked beak
    c.r(34, 23, 40, 30, "R"); c.r(39, 24, 40, 30, "r")          # body
    c.r(34, 25, 37, 27, "Y"); c.r(34, 28, 37, 30, "U")          # wing: yellow then blue
    c.r(33, 31, 35, 36, "U"); c.r(36, 31, 37, 34, "R")          # tail down his back
    c.p(37, 31, "k"); c.p(39, 31, "k")                          # feet on the shoulder
    c.outline(); return c


# ---------------- costume tools ----------------
PAD = 14
X = {  # extra costume colors (chars not used by the base sprites)
    "0": (214, 40, 48), "1": (250, 250, 250), "2": (40, 150, 70), "3": (20, 100, 45), "4": (250, 205, 50), "5": (240, 110, 160),
    "6": (60, 90, 210), "7": (130, 84, 44), "8": (240, 140, 40), "9": (30, 30, 34), "@": (120, 170, 100), "#": (86, 128, 72),
    "$": (175, 205, 225), "%": (130, 160, 190), "&": (238, 232, 214), "*": (150, 154, 168), "+": (110, 116, 132),
    "=": (170, 120, 230), "?": (90, 200, 170), "!": (255, 240, 160), "<": (200, 150, 110), ">": (160, 60, 60), "~": (250, 180, 200),
    "^": (90, 60, 30), ":": (60, 160, 230), ";": (255, 120, 60),
}

class Look:
    """A padded copy of a sprite. Draw with base-sprite coordinates; layers get their own outline."""
    def __init__(s, base):
        s.pal = dict(base.pal); s.pal.update(X)
        s.c = C(base.w + 2 * PAD, base.h + 2 * PAD, s.pal)
        for y in range(base.h):
            for x in range(base.w): s.c.g[y + PAD][x + PAD] = base.g[y][x]
    def layer(s): return C(s.c.w, s.c.h, s.pal)
    def front(s, draw):
        l = s.layer(); draw(Pen(l)); l.outline(); s._merge(l, over=True)
    def behind(s, draw):
        l = s.layer(); draw(Pen(l)); l.outline(); s._merge(l, over=False)
    def _merge(s, l, over):
        for y in range(s.c.h):
            for x in range(s.c.w):
                if l.g[y][x] != "." and (over or s.c.g[y][x] == "."): s.c.g[y][x] = l.g[y][x]
    def recolor(s, mapping, box=None):
        for y in range(s.c.h):
            for x in range(s.c.w):
                bx, by = x - PAD, y - PAD
                if box and not (box[0] <= bx <= box[2] and box[1] <= by <= box[3]): continue
                if s.c.g[y][x] in mapping: s.c.g[y][x] = mapping[s.c.g[y][x]]
    def clear(s, x0, y0, x1, y1):
        s.c.r(x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD, ".")
    def img(s, k):
        bb = s.c.img(1).getbbox(); return s.c.img(k).crop(tuple(v * k for v in bb))

class Pen:
    def __init__(s, c): s.c = c
    def p(s, x, y, k): s.c.p(x + PAD, y + PAD, k)
    def r(s, x0, y0, x1, y1, k): s.c.r(x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD, k)
    def circ(s, x, y, rad, k, ring=False): s.c.circ(x + PAD, y + PAD, rad, k, ring)
    def line(s, x0, y0, x1, y1, k): s.c.line(x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD, k)
    def heart(s, x, y, k, big=False):
        if big:
            s.r(x + 1, y, x + 2, y, k); s.r(x + 4, y, x + 5, y, k); s.r(x, y + 1, x + 6, y + 2, k); s.r(x + 1, y + 3, x + 5, y + 3, k)
            s.r(x + 2, y + 4, x + 4, y + 4, k); s.p(x + 3, y + 5, k)
        else:
            s.p(x, y, k); s.p(x + 2, y, k); s.r(x, y + 1, x + 2, y + 1, k); s.p(x + 1, y + 2, k)
    def shamrock(s, x, y):
        for dx, dy in ((-2, 0), (1, 0), (0, -2)): s.r(x + dx, y + dy, x + dx + 1, y + dy + 1, "2")
        s.p(x, y + 2, "3"); s.p(x, y + 3, "3")
    def egg(s, x, y, k, band):
        s.r(x + 1, y, x + 2, y, k); s.r(x, y + 1, x + 3, y + 4, k); s.r(x + 1, y + 5, x + 2, y + 5, k); s.r(x, y + 3, x + 3, y + 3, band)
    def santa(s, x0, x1, base, tipx, tipy):
        for y in range(tipy, base):
            t = (y - tipy) / max(1, base - tipy)
            a = round(tipx + (x0 - tipx) * t); b = round(tipx + (x1 - tipx) * t)
            s.r(min(a, b), y, max(a, b), y, "0")
        s.r(x0 - 1, base, x1 + 1, base + 1, "1"); s.r(tipx - 1, tipy - 2, tipx + 1, tipy, "1")
    def party(s, cx, base, h=9):
        for y in range(base - h, base + 1):
            half = (y - (base - h)) * 4 // h
            s.r(cx - half, y, cx + half, y, "6" if (y // 2) % 2 else "5")
        s.r(cx - 1, base - h - 2, cx + 1, base - h - 1, "4")
    def bunny(s, xa, xb, base, h=10):
        for x in (xa, xb):
            s.r(x, base - h, x + 2, base, "1"); s.p(x + 1, base - h + 2, "~"); s.r(x + 1, base - h + 3, x + 1, base - 2, "~")
    def flag(s, x, y, w=8, h=6, pole=True):
        if pole: s.r(x - 1, y, x - 1, y + h + 8, "7")
        for i in range(h): s.r(x, y + i, x + w, y + i, "0" if i % 2 == 0 else "1")
        s.r(x, y, x + 3, y + 2, "6"); s.p(x + 1, y + 1, "1")
    def sparkler(s, x0, y0, x1, y1):
        s.line(x0, y0, x1, y1, "*")
        for dx, dy in ((0, -2), (2, 0), (-2, 0), (0, 2), (1, -1), (-1, 1), (1, 1), (-1, -1)): s.p(x1 + dx, y1 + dy, "4" if abs(dx) + abs(dy) == 2 else "!")


# ---------------- costumes ----------------
def cap(h):
    L = Look(captain())
    parrot = (33, 16, 45, 37)
    if h == "halloween":   # ghost pirate; skeleton parrot
        ghost = {"E": "$", "e": "%", "N": "%", "n": "*", "C": "$", "c": "%", "k": "+", "W": "1", "M": "$", "S": "1"}
        L.recolor(ghost, (0, 0, 33, 61)); L.recolor({"R": "1", "r": "&", "Y": "&", "U": "*", "W": "1"}, parrot)
        L.front(lambda p: (p.r(37, 19, 39, 21, "9"), p.p(38, 20, "1"), p.r(35, 25, 38, 25, "9"), p.r(35, 27, 38, 27, "9")))
    elif h == "christmas": # Santa tricorn, chest wrapped as a present; parrot elf hat
        L.recolor({"k": "0"}, (6, 0, 37, 9)); L.recolor({"C": "1"}, (6, 10, 37, 10)); L.recolor({"W": "1"}, (17, 2, 26, 8))
        L.recolor({"c": "2", "C": "2", "M": "0", "S": "4"}, (0, 44, 17, 56))
        L.front(lambda p: (p.r(16, 1, 18, 2, "1"), p.r(35, 12, 40, 16, "2"), p.r(37, 9, 39, 11, "2"), p.r(40, 8, 41, 9, "1"), p.r(35, 16, 40, 16, "1")))
    elif h == "newyear":   # party tricorn + confetti cannon
        L.front(lambda p: (p.party(22, 1, 9), p.r(-6, 50, 1, 54, "9"), p.r(-8, 49, -6, 55, "9"),
                           [p.p(x, y, random.Random(x * 7 + y).choice("4560")) for x, y in ((-10, 44), (-7, 41), (-12, 38), (-4, 36), (-9, 33), (-2, 30))]))
    elif h == "valentine": # heart eye patch; parrot holds a rose
        L.front(lambda p: (p.heart(22, 13, "5", True), p.r(44, 21, 45, 22, "0"), p.p(43, 20, "0"), p.line(44, 23, 43, 28, "2"), p.p(42, 26, "2")))
    elif h == "stpatrick": # pot of gold instead of the chest; green parrot
        L.clear(-PAD + 1, 30, 18, 57)
        L.front(lambda p: (p.r(0, 45, 17, 56, "9"), p.r(-1, 45, 18, 46, "9"), p.r(1, 41, 16, 44, "4"), p.r(3, 39, 13, 40, "4"),
                           p.p(5, 42, "!"), p.p(10, 40, "!"), p.p(13, 42, "!"), p.r(6, 39, 9, 43, "E"), p.shamrock(4, 50)))
        L.recolor({"R": "2", "r": "3"}, parrot)
    elif h == "easter":    # chest full of eggs; parrot eggshell hat
        L.clear(-PAD + 1, 30, 18, 43)
        L.front(lambda p: (p.egg(0, 38, "~", "1"), p.egg(4, 36, "?", "4"), p.egg(8, 37, "=", "1"), p.egg(12, 38, "4", "5"),
                           p.r(6, 40, 9, 43, "E"), p.r(35, 13, 41, 16, "1"), p.p(36, 12, "1"), p.p(38, 12, "1"), p.p(40, 12, "1")))
    elif h == "july4":     # flag cape; parrot Uncle Sam hat
        # A flag cape behind him: it gets wider to the bottom, so its stripes show at both sides and under the coat.
        # The blue star field sits on the right flap, under Parrot-byte.
        def cape(p):
            for y in range(30, 57):
                spread = (y - 30) * 7 // 26
                p.r(6 - spread, y, 37 + spread, y, "0" if (y // 2) % 2 == 0 else "1")
            p.r(37, 34, 43, 40, "6")
            for x, y in ((38, 35), (40, 35), (42, 35), (39, 37), (41, 37), (38, 39), (40, 39), (42, 39)):
                p.p(x, y, "1")
        L.behind(cape)
        L.front(lambda p: (p.r(34, 15, 42, 16, "6"), p.r(36, 8, 40, 14, "1"), p.r(36, 10, 40, 10, "0"), p.r(36, 12, 40, 12, "0"), p.r(36, 14, 40, 14, "6")))
    elif h == "thanksgiving":  # parrot NOT A TURKEY sign
        L.front(lambda p: (p.line(35, 23, 37, 29, "7"), p.line(42, 23, 40, 29, "7"), p.r(33, 29, 45, 36, "1"),
                           p.r(35, 31, 43, 31, "0"), p.r(35, 33, 43, 33, "0"), p.p(38, 20, "1"), p.p(39, 19, "9")))
    return L



# ---------------- output ----------------
HOLIDAYS = ["halloween", "christmas", "newyear", "valentine", "stpatrick", "easter", "july4", "thanksgiving"]
CS_NAMES = {"normal": "Normal", "halloween": "Halloween", "christmas": "Christmas", "newyear": "NewYear", "valentine": "Valentine",
            "stpatrick": "StPatrick", "easter": "Easter", "july4": "July4", "thanksgiving": "Thanksgiving"}
NAVY_BG, NAVY_CARD, CRIMSON = (10, 18, 38), (19, 32, 69), (201, 48, 73)


def look(name):
    """The padded costume canvas (normal = no costume)."""
    random.seed(7)
    if name == "normal":
        return Look(captain())
    return cap(name)


def crop(L):
    """Rows of the costume, cut to the drawn pixels, and where the normal sprite's top-left pixel is in them."""
    g = L.c.g
    ys = [y for y in range(L.c.h) if any(ch != "." for ch in g[y])]
    xs = [x for x in range(L.c.w) if any(g[y][x] != "." for y in range(L.c.h))]
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    rows = ["".join(g[y][x0:x1 + 1]) for y in range(y0, y1 + 1)]
    return rows, PAD - x0, PAD - y0


def image(rows, k):
    pal = Look(captain()).pal
    im = Image.new("RGBA", (len(rows[0]) * k, len(rows) * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                d.rectangle([x * k, y * k, x * k + k - 1, y * k + k - 1], fill=pal[ch] + (255,))
    return im


def icon_tile(base):
    """Head and chest on a dark tile with a 1-pixel crimson edge and cut corners (the family icon style)."""
    head = base.img(1).crop((6, 0, 44, 38))
    n = 40
    tile = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    for y in range(n):
        for x in range(n):
            corner = min(x, n - 1 - x) + min(y, n - 1 - y)
            if corner >= 2:
                edge = min(x, n - 1 - x, y, n - 1 - y) == 0 or corner == 2
                tile.putpixel((x, y), (CRIMSON if edge else NAVY_CARD) + (255,))
    inner = Image.new("RGBA", (n - 2, n - 2), (0, 0, 0, 0))
    inner.paste(head, ((n - 2 - head.width) // 2, n - 2 - head.height), head)
    tile.alpha_composite(inner, (1, 1))
    for y in range(n):
        for x in range(n):
            if tile.getpixel((x, y))[3] and (min(x, n - 1 - x, y, n - 1 - y) == 0 or min(x, n - 1 - x) + min(y, n - 1 - y) == 2):
                tile.putpixel((x, y), CRIMSON + (255,))
    return tile


def write_cs(sprites, pal):
    out = []
    out.append("// Generated by assets/make_art.py from the approved concept art. Do not edit by hand: change the script and run it.")
    out.append("namespace CaptainStorage.App.Art;")
    out.append("")
    out.append("/// <summary>One look of the mascot as text rows (one character = one pixel, '.' = empty).</summary>")
    out.append("/// <param name=\"OriginX\">Column of the normal sprite's left edge in these rows (a costume can add pixels on the left).</param>")
    out.append("/// <param name=\"OriginY\">Row of the normal sprite's top edge in these rows (a costume can add pixels on top).</param>")
    out.append("public sealed record SpriteLook(string[] Rows, int OriginX, int OriginY)")
    out.append("{")
    out.append("    public int Width => Rows[0].Length;")
    out.append("    public int Height => Rows.Length;")
    out.append("}")
    out.append("")
    out.append("/// <summary>Captain Gigabeard with Parrot-byte on his shoulder, normal and in 8 holiday costumes.</summary>")
    out.append("public static class CaptainArt")
    out.append("{")
    out.append("    /// <summary>Size of the normal sprite in pixels.</summary>")
    out.append("    public const int BaseWidth = 46, BaseHeight = 62;")
    out.append("")
    out.append("    /// <summary>Where the Captain's mouth and Parrot-byte's beak are in the normal sprite (for the bubble tails).</summary>")
    out.append("    public const int CaptainMouthX = 21, ParrotBeakX = 41;")
    out.append("")
    out.append("    public static readonly IReadOnlyDictionary<char, int> Colors = new Dictionary<char, int>")
    out.append("    {")
    items = [f"['{ch}'] = 0x{r:02X}{g:02X}{b:02X}" for ch, (r, g, b) in sorted(pal.items())]
    for i in range(0, len(items), 6):
        out.append("        " + ", ".join(items[i:i + 6]) + ",")
    out.append("    };")
    for key, (rows, ox, oy) in sprites.items():
        out.append("")
        out.append(f"    public static readonly SpriteLook {CS_NAMES[key]} = new(new[]")
        out.append("    {")
        for r in rows:
            out.append(f'        "{r}",')
        out.append(f"    }}, {ox}, {oy});")
    out.append("}")
    path = HERE + "/../src/CaptainStorage.App/Art/CaptainArt.cs"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


def main():
    base = captain()
    pal = Look(base).pal

    sprites = {name: crop(look(name)) for name in ["normal"] + HOLIDAYS}
    write_cs(sprites, pal)

    tile = icon_tile(base)
    big = tile.resize((320, 320), Image.NEAREST)
    big.save(HERE + "/app.ico", sizes=[(z, z) for z in (16, 24, 32, 48, 64, 128, 256)])
    big.resize((256, 256), Image.NEAREST).save(HERE + "/icon.png")

    image(sprites["normal"][0], 8).save(HERE + "/full-body.png")
    bust = base.img(1).crop((2, 0, 46, 38))
    bust.resize((bust.width * 8, bust.height * 8), Image.NEAREST).save(HERE + "/bust.png")

    # Holiday preview: normal + 8 costumes on the dark theme background.
    cells = [image(sprites[n][0], 3) for n in ["normal"] + HOLIDAYS]
    cw = max(c.width for c in cells) + 20
    ch = max(c.height for c in cells) + 20
    sheet = Image.new("RGB", (cw * 3, ch * 3), NAVY_BG)
    for i, c in enumerate(cells):
        x, y = (i % 3) * cw, (i // 3) * ch
        sheet.paste(c, (x + (cw - c.width) // 2, y + ch - c.height - 10), c)
    sheet.save(HERE + "/holiday-preview.png")


if __name__ == "__main__":
    main()
