"""Draws the tiling surface textures of the drill building and its yard -> Assets/Art/Textures (EF_T_*.png, *_N.png =
normal map). Everything is computed here (no third-party art). One texture covers METRES[name] metres; the scene
builder sets the UVs in metres. Re-run after editing; Unity re-imports the PNGs."""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Art", "Textures")
N = 1024
rng = np.random.default_rng(5)


def noise(cells, octaves=4, gain=0.5):
    """Tiling value noise in 0..1."""
    out, amp, total = np.zeros((N, N)), 1.0, 0.0
    for _ in range(octaves):
        g = rng.random((cells, cells))
        t = np.arange(N) * cells / N
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        j = (i + 1) % cells
        a = g[np.ix_(i, i)] * (1 - f)[None, :] + g[np.ix_(i, j)] * f[None, :]
        b = g[np.ix_(j, i)] * (1 - f)[None, :] + g[np.ix_(j, j)] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None])
        total += amp
        amp *= gain
        cells = min(cells * 2, N)
    return out / total


def rgb(base, shade):
    """Colour (0-255) times a brightness field around 1."""
    return np.clip(np.array(base, float)[None, None, :] * np.atleast_3d(shade), 0, 255)


def save(name, img):
    Image.fromarray(img.astype(np.uint8)).save(os.path.join(OUT, name + ".png"), optimize=True)


def normal(name, h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    save(name + "_N", (n * 0.5 + 0.5) * 255)


def soft(a, r):
    pad = 32
    im = Image.fromarray(np.clip(np.pad(a, pad, mode="wrap") * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), float)[pad:-pad, pad:-pad] / 255


def tiles(count, joint):
    """1 on the tile, 0 in the joint; and a random number per tile."""
    s = N // count
    y, x = np.mgrid[0:N, 0:N]
    m = ((x % s) >= joint) & ((y % s) >= joint)
    ids = rng.random((count, count))[np.minimum(y // s, count - 1), np.minimum(x // s, count - 1)]
    return m.astype(float), ids


def terrazzo():
    im = Image.new("RGB", (N, N), (214, 208, 196))
    d = ImageDraw.Draw(im)
    chips = [(168, 158, 142), (236, 232, 224), (142, 136, 128), (188, 164, 138), (120, 124, 126)]
    for _ in range(5200):
        x, y, r = rng.integers(0, N), rng.integers(0, N), rng.uniform(1.5, 6.5)
        a = np.sort(rng.random(5)) * 6.283
        c = chips[rng.integers(len(chips))]
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                if -10 < x + ox < N + 10 and -10 < y + oy < N + 10:
                    d.polygon([(x + ox + r * np.cos(t), y + oy + r * np.sin(t)) for t in a], fill=c)
    img = np.asarray(im, float)
    m, ids = tiles(2, 5)
    shade = (0.97 + 0.05 * ids + 0.06 * (noise(6) - 0.5)) * (0.72 + 0.28 * m)
    save("EF_T_Terrazzo", np.clip(img * shade[..., None], 0, 255))


def paving():
    """Concrete slabs in running bond, warm grey."""
    rows, h = 4, N // 4
    y, x = np.mgrid[0:N, 0:N]
    r = y // h
    xs = (x + (r % 2) * (N // 4)) % N
    m = ((y % h) >= 7) & ((xs % (N // 2)) >= 7)
    ids = rng.random((rows, 2))[r, np.minimum(xs // (N // 2), 1)]
    m = soft(m.astype(float), 1.6)
    grain = noise(128, 2)
    shade = (0.86 + 0.16 * ids + 0.10 * (noise(5) - 0.5) + 0.14 * (grain - 0.5)) * (0.55 + 0.45 * m)
    save("EF_T_Paving", rgb((196, 187, 172), shade))
    normal("EF_T_Paving", m + 0.05 * grain, 2.2)


def brick():
    rows, cols = 12, 4
    h, w = N / rows, N / cols
    y, x = np.mgrid[0:N, 0:N]
    r = np.minimum((y / h).astype(int), rows - 1)
    xs = (x + (r % 2) * w / 2) % N
    c = np.minimum((xs / w).astype(int), cols - 1)
    m = ((y % h) >= 9) & ((xs % w) >= 9)
    ids = rng.random((rows, cols))[r, c]
    m = soft(m.astype(float), 1.3)
    grain = noise(96, 3)
    b = rgb((172, 92, 68), 0.82 + 0.34 * ids + 0.22 * (grain - 0.5))
    mortar = rgb((204, 196, 184), 0.95 + 0.1 * (grain - 0.5))
    save("EF_T_Brick", b * m[..., None] + mortar * (1 - m[..., None]))
    normal("EF_T_Brick", m + 0.12 * grain, 2.6)


def grass():
    im = np.zeros((N, N))
    y, x = np.mgrid[0:N, 0:N]
    blades = noise(256, 2)
    clumps = noise(10, 4)
    shade = 0.62 + 0.45 * clumps + 0.38 * (blades - 0.5)
    img = rgb((104, 142, 62), shade)
    dry = np.clip((noise(7, 3) - 0.58) * 4, 0, 1)[..., None] * 0.35
    save("EF_T_Grass", img * (1 - dry) + rgb((150, 146, 84), shade) * dry)


def asphalt():
    g = noise(300, 2)
    save("EF_T_Asphalt", rgb((92, 93, 97), 0.84 + 0.22 * (noise(5) - 0.5) + 0.42 * (g - 0.5)))


def plaster():
    """Nearly white: the material colour paints it."""
    save("EF_T_Plaster", rgb((250, 249, 246), 0.96 + 0.06 * (noise(4) - 0.5) + 0.05 * (noise(180, 2) - 0.5)))


def planks():
    y, x = np.mgrid[0:N, 0:N]
    n = 6
    w = N / n
    c = np.minimum((x / w).astype(int), n - 1)
    off = rng.integers(0, N, n)
    yy = (y + off[c]) % N
    m = ((x % w) >= 4) & (yy >= 5)
    ids = rng.random((n, 1))[c, 0]
    streak = np.repeat(noise(64, 3)[:, :], 1, axis=0)
    grain = np.asarray(Image.fromarray((streak * 255).astype(np.uint8)).resize((N, N * 1)).filter(ImageFilter.GaussianBlur(0.6)), float) / 255
    long = noise(128, 1)
    long = np.repeat(long[::64], 64, axis=0)
    long = soft(long, 7)
    shade = (0.84 + 0.2 * ids + 0.16 * (long - 0.5) + 0.06 * (grain - 0.5)) * np.where(m, 1.0, 0.6)
    save("EF_T_Wood", rgb((190, 146, 98), shade))


def vinyl():
    """Light grey-blue lab floor, 50 cm tiles."""
    m, ids = tiles(4, 3)
    speck = noise(340, 1)
    save("EF_T_Vinyl", rgb((196, 203, 206), (0.95 + 0.06 * ids + 0.12 * (speck - 0.5)) * (0.86 + 0.14 * m)))


def facade_windows(name, wall, frame, seed):
    """4 x 4 windows of a lecture block, seen from far away: wall, frame, sky in the glass, a few blinds and lit rooms."""
    r = np.random.default_rng(seed)
    im = Image.new("RGB", (N, N), wall)
    d = ImageDraw.Draw(im)
    s = N // 4
    for j in range(4):
        d.rectangle([0, j * s, N, j * s + 16], fill=tuple(int(v * 0.88) for v in wall))
        for i in range(4):
            x0, y0, x1, y1 = i * s + 34, j * s + 58, i * s + s - 34, j * s + 208
            d.rectangle([x0 - 8, y0 - 8, x1 + 8, y1 + 12], fill=frame)
            lit = r.random() < 0.14
            for y in range(y0, y1):
                t = (y - y0) / (y1 - y0)
                col = (232, 214, 160) if lit else (int(126 - 62 * t), int(160 - 70 * t), int(186 - 72 * t))
                d.line([(x0, y), (x1, y)], fill=col)
            if r.random() < 0.45:
                d.rectangle([x0, y0, x1, y0 + int((y1 - y0) * r.uniform(0.2, 0.7))], fill=(214, 210, 200))
            d.rectangle([(x0 + x1) // 2 - 3, y0, (x0 + x1) // 2 + 3, y1], fill=frame)
            d.rectangle([x0 - 14, y1 + 10, x1 + 14, y1 + 20], fill=tuple(min(255, int(v * 1.06)) for v in wall))
    img = np.asarray(im, float) * (0.97 + 0.08 * (noise(8) - 0.5))[..., None]
    save(name, np.clip(img, 0, 255))


def turnout(name, jacket, trousers, band, trim):
    """Work suit by height: v 0 = floor, 1 = 1.8 m (jacket above 0.92 m, trousers below, reflective bands)."""
    h = 512
    img = np.zeros((h, 16, 3))
    for i in range(h):
        y = 1.8 * (1 - (i + 0.5) / h)
        c = jacket if y > 0.92 else trousers
        for mid in (1.02, 1.20, 0.34):
            d = abs(y - mid)
            if d < 0.022:
                c = band
            elif d < 0.034:
                c = trim
        img[i] = c
    save(name, img)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for f in (terrazzo, paving, brick, grass, asphalt, plaster, planks, vinyl):
        f()
    facade_windows("EF_T_WindowsCream", (226, 214, 190), (92, 96, 102), 3)
    facade_windows("EF_T_WindowsGrey", (188, 194, 200), (70, 78, 88), 8)
    facade_windows("EF_T_WindowsBrick", (184, 112, 88), (232, 228, 220), 12)
    turnout("EF_T_SuitRescue", (226, 92, 28), (44, 50, 66), (226, 230, 226), (236, 206, 60))
    turnout("EF_T_SuitCommand", (168, 28, 26), (38, 42, 56), (226, 230, 226), (236, 206, 60))
    turnout("EF_T_SuitMedic", (40, 104, 178), (40, 104, 178), (232, 236, 236), (232, 236, 236))
    print("textures:", sorted(os.listdir(OUT)))
