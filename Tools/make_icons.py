"""Draws the white pictograms used in the headset instead of long texts -> Assets/Resources/UI/Icons (256 px, transparent).
Simple shapes only, no third-party art. Re-run after editing; Unity re-imports the PNGs."""
import math
import os
import uuid
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "UI")
OUT = os.path.join(ROOT, "Icons")
N = 1024
ON, OFF = 255, 0
ICONS = {}


def icon(f):
    ICONS[f.__name__] = f
    return f


def line(d, pts, w, c=ON):
    d.line(pts, fill=c, width=w, joint="curve")
    for x, y in pts:
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=c)


def dot(d, x, y, r, c=ON):
    d.ellipse([x - r, y - r, x + r, y + r], fill=c)


def arrow(d, x0, y0, x1, y1, w, c=ON):
    a = math.atan2(y1 - y0, x1 - x0)
    h = w * 2.1
    bx, by = x1 - h * math.cos(a), y1 - h * math.sin(a)
    d.line([(x0, y0), (bx, by)], fill=c, width=w)
    d.polygon([(x1, y1), (bx - h * .75 * math.sin(a), by + h * .75 * math.cos(a)), (bx + h * .75 * math.sin(a), by - h * .75 * math.cos(a))], fill=c)


def flame_at(d, x, y, s):
    def drop(x, y, s, c):
        pts = []
        for i in range(101):  # teardrop leaning a little
            t = i / 100 * 2 * math.pi
            px = math.sin(t) * (0.5 * (1 - math.cos(t))) ** 0.9
            py = -math.cos(t)
            pts.append((x + s * .78 * px + s * .12 * math.sin(py * 2), y - s * math.cos(t)))
        d.polygon(pts, fill=c)
    drop(x, y, s, ON)
    drop(x, y + s * .42, s * .48, OFF)


@icon
def bell(d):
    d.pieslice([292, 190, 732, 700], 180, 360, fill=ON)
    d.rectangle([292, 440, 732, 660], fill=ON)
    d.rounded_rectangle([230, 650, 794, 740], 40, fill=ON)
    dot(d, 512, 800, 70)
    dot(d, 512, 180, 45)
    for k in (0, 1):
        d.arc([150 - k * 80, 210 - k * 80, 874 + k * 80, 800 + k * 80], 195, 235, fill=ON, width=44)
        d.arc([150 - k * 80, 210 - k * 80, 874 + k * 80, 800 + k * 80], 305, 345, fill=ON, width=44)


@icon
def radio(d):
    d.rounded_rectangle([330, 300, 700, 930], 60, fill=ON)
    d.rounded_rectangle([370, 80, 440, 340], 35, fill=ON)
    d.rounded_rectangle([400, 380, 630, 520], 20, fill=OFF)
    for y in (610, 690, 770):
        line(d, [(430, y), (600, y)], 36, OFF)
    for r in (120, 220):
        d.arc([660 - r, 190 - r, 660 + r, 190 + r], -50, 50, fill=ON, width=44)


@icon
def bolt(d):
    d.polygon([(600, 60), (230, 580), (470, 580), (400, 960), (800, 400), (550, 400)], fill=ON)


@icon
def extinguisher(d):
    d.rounded_rectangle([360, 330, 680, 950], 90, fill=ON)
    d.rectangle([460, 230, 580, 340], fill=ON)
    line(d, [(430, 210), (720, 130)], 60)
    line(d, [(430, 225), (700, 235)], 50)
    line(d, [(450, 250), (270, 300), (230, 520)], 50)
    d.polygon([(190, 500), (275, 500), (320, 700), (140, 700)], fill=ON)
    d.rectangle([360, 530, 680, 700], fill=OFF)


@icon
def pin(d):
    d.ellipse([110, 320, 490, 700], outline=ON, width=80)
    line(d, [(480, 510), (900, 510)], 80)
    arrow(d, 620, 800, 220, 800, 60)
    d.rectangle([700, 330, 770, 690], fill=ON)


@icon
def flame(d):
    flame_at(d, 512, 520, 440)


@icon
def spray(d):
    d.polygon([(60, 250), (170, 190), (300, 380), (190, 450)], fill=ON)
    for y in (470, 600, 730):
        line(d, [(290, 450 + (y - 470) * .25), (560, y)], 36)
    flame_at(d, 770, 620, 290)


def person(d, x, y, s):
    dot(d, x, y - s * .78, s * .2)
    d.rounded_rectangle([x - s * .27, y - s * .52, x + s * .27, y + s * .2], s * .12, fill=ON)
    line(d, [(x - s * .14, y + s * .1), (x - s * .14, y + s * .9)], int(s * .2))
    line(d, [(x + s * .14, y + s * .1), (x + s * .14, y + s * .9)], int(s * .2))


@icon
def stand(d):
    person(d, 512, 512, 450)


@icon
def crouch(d):
    # side view: bent low, knees folded
    dot(d, 760, 430, 92)
    line(d, [(650, 530), (350, 590)], 150)
    line(d, [(350, 610), (590, 700), (400, 900), (520, 900)], 92)
    line(d, [(640, 560), (720, 760)], 70)
    arrow(d, 400, 110, 400, 400, 70)


@icon
def rescue(d):
    person(d, 340, 520, 430)
    dot(d, 690, 330, 82)
    line(d, [(670, 450), (640, 700)], 150)
    line(d, [(640, 710), (740, 820), (720, 930)], 84)
    line(d, [(600, 480), (400, 400)], 72)


@icon
def drag(d):
    dot(d, 260, 200, 88)
    line(d, [(250, 330), (330, 580)], 130)
    line(d, [(330, 590), (200, 730), (230, 920)], 84)
    line(d, [(270, 350), (480, 590)], 66)
    dot(d, 490, 660, 80)
    line(d, [(590, 740), (760, 840)], 120)
    line(d, [(780, 860), (950, 910)], 84)
    arrow(d, 900, 260, 560, 260, 64)


@icon
def hand(d):
    for x, y in ((330, 260), (450, 170), (570, 170), (690, 250)):
        line(d, [(x, y), (x + (512 - x) * .1, 560)], 96)
    line(d, [(210, 560), (360, 720)], 100)
    d.rounded_rectangle([290, 500, 740, 900], 130, fill=ON)


@icon
def door_hot(d):
    d.rectangle([130, 110, 560, 930], outline=ON, width=60)
    dot(d, 470, 530, 40)
    for x in (660, 780, 900):
        pts = [(x + 34 * math.sin(i / 20 * 4 * math.pi), 250 + i * 27) for i in range(21)]
        line(d, pts, 40)


def running(d, cx, cy, s):
    P = lambda x, y: (cx + x * s, cy + y * s)
    w = int(s * .22)
    dot(d, *P(.32, -.92), s * .17)
    line(d, [P(.18, -.62), P(-.08, .05)], int(w * 1.25))
    line(d, [P(.15, -.55), P(.45, -.32), P(.72, -.48)], w)
    line(d, [P(.12, -.55), P(-.2, -.38), P(-.42, -.58)], w)
    line(d, [P(-.08, .05), P(.32, .32), P(.28, .82)], w)
    line(d, [P(-.08, .05), P(-.3, .42), P(-.68, .5)], w)


@icon
def exit(d):
    d.line([(560, 110), (900, 110), (900, 930), (560, 930)], fill=ON, width=60, joint="curve")
    running(d, 400, 540, 370)


@icon
def lift_no(d):
    d.rectangle([250, 190, 774, 840], outline=ON, width=50)
    d.line([(512, 190), (512, 840)], fill=ON, width=40)
    d.polygon([(390, 400), (320, 510), (460, 510)], fill=ON)
    d.polygon([(634, 620), (564, 510), (704, 510)], fill=ON)
    d.line([(110, 130), (914, 914)], fill=OFF, width=170)
    line(d, [(120, 130), (904, 904)], 80)


@icon
def stairs(d):
    pts = [(120, 250), (320, 250), (320, 430), (500, 430), (500, 610), (680, 610), (680, 790), (900, 790)]
    line(d, pts, 76)
    arrow(d, 560, 180, 850, 470, 64)


@icon
def report(d):
    d.rounded_rectangle([210, 150, 814, 950], 60, fill=ON)
    d.rounded_rectangle([370, 70, 654, 230], 40, fill=ON)
    d.rounded_rectangle([400, 130, 624, 190], 20, fill=OFF)
    for y in (390, 570, 750):
        line(d, [(300, y), (345, y + 45), (425, y - 45)], 34, OFF)
        line(d, [(510, y), (710, y)], 44, OFF)


@icon
def heart(d):
    dot(d, 330, 370, 220)
    dot(d, 694, 370, 220)
    d.polygon([(142, 480), (882, 480), (512, 910)], fill=ON)
    d.polygon([(330, 370), (694, 370), (700, 560), (320, 560)], fill=ON)


@icon
def lungs(d):
    line(d, [(512, 100), (512, 420)], 70)
    line(d, [(512, 400), (400, 500)], 60)
    line(d, [(512, 400), (624, 500)], 60)
    for f in (-1, 1):
        x = lambda v: 512 + f * v
        d.polygon([(x(90), 560), (x(110), 330), (x(190), 250), (x(290), 330), (x(390), 560), (x(420), 850), (x(330), 910), (x(180), 820), (x(90), 780)], fill=ON)
        line(d, [(x(90), 520), (x(250), 620)], 36, OFF)


@icon
def question(d):
    d.arc([300, 110, 724, 534], 170, 435, fill=ON, width=110)
    line(d, [(590, 505), (512, 600), (512, 690)], 104)
    dot(d, 512, 860, 72)


@icon
def check(d):
    line(d, [(170, 540), (420, 790), (860, 270)], 130)


@icon
def cross(d):
    line(d, [(220, 220), (804, 804)], 130)
    line(d, [(804, 220), (220, 804)], 130)


@icon
def clock(d):
    d.ellipse([110, 110, 914, 914], outline=ON, width=80)
    line(d, [(512, 290), (512, 530), (680, 620)], 70)


@icon
def retry(d):
    d.arc([170, 170, 854, 854], -20, 250, fill=ON, width=100)
    d.polygon([(690, 400), (960, 400), (850, 190)], fill=ON)


@icon
def home(d):
    d.polygon([(512, 110), (70, 530), (954, 530)], fill=ON)
    d.rectangle([210, 500, 814, 900], fill=ON)
    d.rectangle([430, 620, 594, 900], fill=OFF)


@icon
def details(d):
    for y in (270, 512, 754):
        dot(d, 190, y, 60)
        line(d, [(350, y), (860, y)], 84)


@icon
def warn(d):
    d.polygon([(512, 90), (60, 900), (964, 900)], fill=ON)
    line(d, [(512, 390), (512, 620)], 84, OFF)
    dot(d, 512, 760, 50, OFF)


@icon
def smoke(d):
    for x, y, r in ((300, 600, 170), (500, 480, 220), (720, 590, 180), (510, 660, 180)):
        dot(d, x, y, r)
    line(d, [(230, 880), (790, 880)], 56)


@icon
def mic(d):
    d.rounded_rectangle([382, 100, 642, 600], 130, fill=ON)
    d.arc([260, 290, 764, 760], 0, 180, fill=ON, width=64)
    line(d, [(512, 760), (512, 910)], 64)
    line(d, [(370, 920), (654, 920)], 64)


@icon
def eye(d):
    d.polygon([(60, 512)] + [(60 + i * 45.2, 512 - 290 * math.sin(i / 20 * math.pi)) for i in range(21)]
              + [(964 - i * 45.2, 512 + 290 * math.sin(i / 20 * math.pi)) for i in range(21)], fill=ON)
    dot(d, 512, 512, 190, OFF)
    dot(d, 512, 512, 100)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    meta = open(os.path.join(ROOT, "EF_GuideArrow.png.meta"), encoding="utf-8").read()
    old = meta.split("guid: ")[1].split("\n")[0]
    for name, f in ICONS.items():
        a = Image.new("L", (N, N), 0)
        f(ImageDraw.Draw(a))
        a = a.resize((256, 256), Image.LANCZOS)
        im = Image.new("RGBA", (256, 256), (255, 255, 255, 0))
        im.putalpha(a)
        p = os.path.join(OUT, name + ".png")
        im.save(p)
        if not os.path.exists(p + ".meta"):  # same import settings as the guide arrow, a stable guid per name
            g = uuid.uuid5(uuid.NAMESPACE_URL, "escapefire/icons/" + name).hex
            open(p + ".meta", "w", encoding="utf-8", newline="\n").write(meta.replace(old, g))
    print(len(ICONS), "icons ->", os.path.abspath(OUT))
