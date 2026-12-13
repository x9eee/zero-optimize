"""3D-Navigationssymbole (eigene Formen) als transparente PNGs."""
import math, os, sys
import numpy as np, cv2
import cairocffi as cairo

OUT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/art/out/nav'
os.makedirs(OUT, exist_ok=True)
S = 112; PAD = 6


def grad(c, y0, y1, top=(1, 1, 1), bot=(0.72, 0.67, 0.84), a=1.0):
    g = cairo.LinearGradient(0, y0, 0, y1)
    g.add_color_stop_rgba(0, *top, a); g.add_color_stop_rgba(1, *bot, a)
    return g


def finish(surf, name):
    surf.flush()
    w, h = surf.get_width(), surf.get_height()
    a = np.ndarray((h, surf.get_stride() // 4, 4), np.uint8, surf.get_data())[:, :w].astype(np.float32) / 255
    alpha = a[..., 3]
    sh = cv2.GaussianBlur(alpha, (0, 0), 3.2)
    sh = np.roll(sh, 4, axis=0) * 0.6
    # vormultipliziert: out = fg + shadow*(1-a_fg)
    out_a = alpha + sh * (1 - alpha)
    out_rgb = a[..., [2, 1, 0]]  # Schatten ist schwarz
    rgb = np.where(out_a[..., None] > 1e-4, out_rgb / np.maximum(out_a[..., None], 1e-4), 0)
    img = np.dstack([rgb[..., 2], rgb[..., 1], rgb[..., 0], out_a])  # BGRA
    cv2.imwrite(f'{OUT}/{name}.png', (np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8))


def icon(name, draw):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, S, S)
    c = cairo.Context(s)
    c.translate(PAD, PAD)
    c.scale((S - 2 * PAD) / 100, (S - 2 * PAD) / 100)
    c.set_line_join(cairo.LINE_JOIN_ROUND); c.set_line_cap(cairo.LINE_CAP_ROUND)
    draw(c)
    finish(s, name)


def shade(c, path, y0=0, y1=100, top=(1, 1, 1), bot=(0.72, 0.67, 0.84)):
    path(c); c.set_source(grad(c, y0, y1, top, bot)); c.fill_preserve()
    c.save(); c.clip()
    g = cairo.LinearGradient(10, 10, 95, 95)
    g.add_color_stop_rgba(0, 1, 1, 1, 0.0); g.add_color_stop_rgba(1, 0.18, 0.1, 0.42, 0.38)
    c.set_source(g); c.paint()
    c.restore()
    path(c); c.set_source_rgba(1, 1, 1, 0.75); c.set_line_width(1.6); c.stroke()


def clear(c, path):
    c.save(); c.set_operator(cairo.OPERATOR_CLEAR); path(c); c.fill(); c.restore()


def home(c):
    def p(c):
        c.move_to(50, 8); c.line_to(95, 47); c.line_to(83, 47); c.line_to(83, 90); c.line_to(17, 90); c.line_to(17, 47); c.line_to(5, 47); c.close_path()
    def chim(c):
        c.rectangle(68, 14, 11, 22)
    shade(c, chim, 14, 40); shade(c, p, 8, 90)
    clear(c, lambda c: (c.new_sub_path(), c.move_to(40, 90), c.line_to(40, 66), c.curve_to(40, 60, 60, 60, 60, 66), c.line_to(60, 90), c.close_path()))


def wrench(c):
    def p(c):
        c.save(); c.translate(50, 50); c.rotate(math.radians(45))
        c.new_sub_path(); c.arc(0, -26, 22, 0, math.tau)
        c.new_sub_path()
        x, y, w, h, r = -9, -16, 18, 66, 9
        c.move_to(x + r, y); c.line_to(x + w - r, y); c.arc(x + w - r, y + h - r, r, 0, math.pi / 2) if False else None
        c.restore()
    def full(c):
        c.save(); c.translate(50, 50); c.rotate(math.radians(45))
        c.new_sub_path(); c.arc(0, -27, 23, 0, math.tau)
        c.new_sub_path(); c.rectangle(-9.5, -20, 19, 56); c.new_sub_path(); c.arc(0, 36, 9.5, 0, math.pi)
        c.restore()
    full(c); c.set_source(grad(c, 0, 100)); c.fill()
    # Schattierung
    c.save(); full(c); c.clip()
    g = cairo.LinearGradient(10, 10, 95, 95); g.add_color_stop_rgba(0, 1, 1, 1, 0); g.add_color_stop_rgba(1, 0.18, 0.1, 0.42, 0.4)
    c.set_source(g); c.paint(); c.restore()
    # Maulöffnung
    clear(c, lambda c: (c.save(), c.translate(50, 50), c.rotate(math.radians(45)), c.rectangle(-8, -56, 16, 26), c.restore()))
    clear(c, lambda c: (c.save(), c.translate(50, 50), c.rotate(math.radians(45)), c.arc(0, 36, 3.6, 0, math.tau), c.restore()))
    c.save(); c.translate(50, 50); c.rotate(math.radians(45))
    c.move_to(-7, 4); c.line_to(-7, 30); c.set_source_rgba(1, 1, 1, 0.6); c.set_line_width(2.2); c.stroke()
    c.restore()


def binx(c):
    def lid(c):
        c.new_sub_path(); c.rectangle(14, 18, 72, 11)
        c.new_sub_path(); c.rectangle(38, 9, 24, 10)
    def body(c):
        c.move_to(21, 33); c.line_to(79, 33); c.line_to(73, 93); c.line_to(27, 93); c.close_path()
    shade(c, body, 33, 93); shade(c, lid, 9, 29)
    clear(c, lambda c: c.rectangle(44, 12, 12, 5))
    for x in (37, 50, 63):
        clear(c, lambda c, x=x: (c.new_sub_path(), c.rectangle(x - 2.5, 42, 5, 42)))


def cube(c):
    top = [(50, 6), (91, 27), (50, 48), (9, 27)]
    left = [(9, 27), (50, 48), (50, 95), (9, 73)]
    right = [(50, 48), (91, 27), (91, 73), (50, 95)]
    def poly(pts):
        return lambda c: (c.move_to(*pts[0]), [c.line_to(*q) for q in pts[1:]], c.close_path())
    for pts, t, b in ((left, (0.86, 0.82, 0.95), (0.62, 0.56, 0.78)), (right, (0.66, 0.6, 0.82), (0.45, 0.39, 0.62)), (top, (1, 1, 1), (0.88, 0.85, 0.96))):
        poly(pts)(c); g = cairo.LinearGradient(0, min(p[1] for p in pts), 0, max(p[1] for p in pts))
        g.add_color_stop_rgb(0, *t); g.add_color_stop_rgb(1, *b); c.set_source(g); c.fill_preserve()
        c.set_source_rgba(1, 1, 1, 0.7); c.set_line_width(1.4); c.stroke()


def gamepad(c):
    def p(c):
        c.save(); c.translate(50, 52); c.scale(0.31, 0.31)
        c.move_to(-60, -58); c.line_to(60, -58)
        c.curve_to(110, -58, 140, -40, 150, 10); c.curve_to(160, 62, 150, 96, 120, 98)
        c.curve_to(96, 100, 84, 70, 64, 46); c.line_to(-64, 46)
        c.curve_to(-84, 70, -96, 100, -120, 98); c.curve_to(-150, 96, -160, 62, -150, 10)
        c.curve_to(-140, -40, -110, -58, -60, -58); c.close_path(); c.restore()
    shade(c, p, 32, 84)
    clear(c, lambda c: (c.rectangle(23, 46, 16, 5), c.rectangle(28.5, 40.5, 5, 16)))
    for (x, y) in ((68, 42), (75, 49), (68, 56), (61, 49)):
        clear(c, lambda c, x=x, y=y: (c.new_sub_path(), c.arc(x, y, 3.2, 0, math.tau)))


def gear(c):
    def p(c):
        teeth, r, ri = 9, 47, 37
        for i in range(teeth):
            a0 = i * math.tau / teeth
            for (ang, rr) in ((a0 - 0.2, ri), (a0 - 0.13, r), (a0 + 0.13, r), (a0 + 0.2, ri)):
                x, y = 50 + math.cos(ang) * rr, 50 + math.sin(ang) * rr
                (c.move_to if i == 0 and rr == ri and ang == a0 - 0.2 else c.line_to)(x, y)
            a1 = a0 + 0.2; a2 = (i + 1) * math.tau / teeth - 0.2
            c.arc(50, 50, ri, a1, a2)
        c.close_path()
    shade(c, p, 3, 97)
    clear(c, lambda c: (c.new_sub_path(), c.arc(50, 50, 15, 0, math.tau)))
    c.new_sub_path(); c.arc(50, 50, 15, 0, math.tau); c.set_source_rgba(0.3, 0.2, 0.55, 0.5); c.set_line_width(2); c.stroke()


def layers(c):
    """Gestapelte Ebenen = Hintergrundprozesse."""
    def slab(y, a):
        def top(c):
            c.move_to(50, y); c.line_to(92, y + 18); c.line_to(50, y + 36); c.line_to(8, y + 18); c.close_path()
        def side(c):
            c.move_to(8, y + 18); c.line_to(50, y + 36); c.line_to(92, y + 18); c.line_to(92, y + 25); c.line_to(50, y + 43); c.line_to(8, y + 25); c.close_path()
        side(c); c.set_source(grad(c, y + 18, y + 43, (0.62, 0.56, 0.8), (0.36, 0.3, 0.55), a)); c.fill()
        shade(c, top, y, y + 36)
    slab(52, 1); slab(30, 1); slab(8, 1)
    # Puls-Linie auf der obersten Ebene
    c.move_to(28, 26); c.line_to(40, 26); c.line_to(45, 18); c.line_to(52, 34); c.line_to(57, 24); c.line_to(72, 26)
    c.set_source_rgba(0.42, 0.25, 0.85, 0.85); c.set_line_width(3.2); c.stroke()


def drive(c):
    """Laufwerk mit Fuellstands-Tortenstueck = Speicher."""
    y = 30
    def top(c):
        c.move_to(50, y); c.line_to(92, y + 20); c.line_to(50, y + 40); c.line_to(8, y + 20); c.close_path()
    c.move_to(8, y + 20); c.line_to(50, y + 40); c.line_to(92, y + 20); c.line_to(92, y + 36); c.line_to(50, y + 56); c.line_to(8, y + 36); c.close_path()
    c.set_source(grad(c, y + 20, y + 56, (0.62, 0.56, 0.8), (0.33, 0.27, 0.52), 1)); c.fill()
    shade(c, top, y, y + 40)
    # LED
    c.arc(74, y + 34, 3.2, 0, math.tau); c.set_source_rgba(0.35, 1.0, 0.6, 1); c.fill()
    # Tortendiagramm auf der Oberseite (isometrisch gestaucht)
    c.save(); c.translate(50, y + 20); c.scale(1, 0.5)
    c.arc(0, 0, 22, 0, math.tau); c.set_source_rgba(1, 1, 1, 0.35); c.fill()
    c.move_to(0, 0); c.arc(0, 0, 22, -math.pi / 2, math.pi * 0.85); c.close_path(); c.set_source_rgba(0.42, 0.25, 0.85, 0.9); c.fill()
    c.restore()


for n, f in (('home', home), ('layers', layers), ('drive', drive), ('wrench', wrench), ('bin', binx), ('cube', cube), ('gamepad', gamepad), ('gear', gear)):
    icon(n, f)
print('ok')
