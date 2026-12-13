"""Rendert die Kategorie-Illustrationen (eigene Motive, keine Marken-Logos)."""
import math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from artlib import Art, hexc, rrect, lin, text
import cairocffi as cairo

OUT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/art/out'
os.makedirs(OUT, exist_ok=True)
W, H = 400, 330


def base(seed, c0='#2a0f5c', c1='#06030d', accent='#8f3dff', cx=0.55, cy=0.5, bolts=None, crack='#a35cff'):
    a = Art(W, H, seed)
    a.background(c0, c1, cx, cy, 0.8)
    a.shards(accent, n=10, alpha=0.2)
    a.cracks(crack, bolts or [(0.0, 0.1, 0.35, 0.0), (1.0, 0.75, 0.72, 1.0)], width=1.6, strength=0.8)
    a.particles(n=36)
    return a


# ------------------------------------------------------------------ WASD
def wasd():
    a = base(11, '#2d0f63', '#07030f', bolts=[(0.0, 0.18, 0.3, 0.0), (1.0, 0.85, 0.6, 1.02), (0.9, 0.0, 1.0, 0.3)])
    keys = [('Q', 0, 0, False), ('W', 1, 0, True), ('E', 2, 0, False), ('R', 3, 0, False),
            ('A', 0.28, 1, True), ('S', 1.28, 1, True), ('D', 2.28, 1, True), ('F', 3.28, 1, False),
            ('Z', 0.6, 2, False), ('X', 1.6, 2, False), ('C', 2.6, 2, False)]
    pitch, ks, depth = 86, 72, 16
    M = cairo.Matrix(xx=0.95, yx=-0.26, xy=0.42, yy=0.78, x0=62, y0=118)

    def keys_layer(emissive_only):
        s, c = a.layer()
        c.transform(M)
        for (ch, col, row, hot) in sorted(keys, key=lambda k: (k[2], k[1])):
            x, y = col * pitch, row * pitch
            if emissive_only:
                if not hot: continue
                rrect(c, x - 3, y - 3, ks + 6, ks + depth + 6, 14)
                c.set_source_rgba(*hexc('#9a4dff', 1)); c.set_line_width(5); c.stroke()
                continue
            # Seitenwand
            rrect(c, x, y + depth * 0.15, ks, ks + depth, 13)
            c.set_source(lin(0, y, 0, y + ks + depth, [(0, '#1a0c34' if hot else '#120a20'), (1, '#0a0614')])); c.fill()
            # Oberseite
            rrect(c, x + 4, y, ks - 8, ks - 6, 11)
            if hot:
                c.set_source(lin(x, y, x + ks, y + ks, [(0, '#5b2bb0'), (0.5, '#341672'), (1, '#1e0c44')]))
            else:
                c.set_source(lin(x, y, x + ks, y + ks, [(0, '#2a1c44'), (1, '#140c24')]))
            c.fill_preserve()
            c.set_source_rgba(*hexc('#c48dff' if hot else '#3a2a5c', 0.95 if hot else 0.8)); c.set_line_width(2 if hot else 1.2); c.stroke()
            # Glanzkante
            c.move_to(x + 14, y + 4); c.line_to(x + ks - 18, y + 4)
            c.set_source_rgba(1, 1, 1, 0.35 if hot else 0.12); c.set_line_width(2); c.stroke()
            text(c, ch, x + ks / 2 - 2, y + ks / 2 - 4, 34 if hot else 26, '#ffffff' if hot else '#5b4a7e', italic=False)
            c.fill()
        return s

    em = keys_layer(True)
    a.add(em, 8, 0.9); a.add(em, 22, 0.8); a.add(em, 50, 0.5)
    a.over(keys_layer(False))
    # Buchstaben-Glow
    s, c = a.layer(); c.transform(M)
    for (ch, col, row, hot) in keys:
        if hot:
            text(c, ch, col * pitch + ks / 2 - 2, row * pitch + ks / 2 - 4, 34, '#d9b8ff', italic=False); c.fill()
    a.add(s, 5, 0.9)
    a.vignette(0.6)
    a.save(f'{OUT}/tile-wasd.jpg')


# ------------------------------------------------------------------ NETWORK
def network():
    a = base(23, '#0b2a6b', '#020611', accent='#2f8dff', crack='#3fa9ff', cx=0.5, cy=0.55,
             bolts=[(0.0, 0.25, 0.28, 0.0), (1.0, 0.7, 0.75, 1.02)])
    cx, cy = W * 0.5, H * 0.66
    # Netz im Hintergrund
    s, c = a.layer()
    R = a.rnd
    nodes = [(R.uniform(20, W - 20), R.uniform(20, H - 20)) for _ in range(16)]
    c.set_source_rgba(*hexc('#3a8bff', 0.28)); c.set_line_width(1)
    for i, p in enumerate(nodes):
        for q in nodes[i + 1:]:
            if math.dist(p, q) < 120:
                c.move_to(*p); c.line_to(*q); c.stroke()
    for p in nodes:
        c.arc(*p, 2.4, 0, math.tau); c.set_source_rgba(*hexc('#7cc4ff', 0.7)); c.fill()
    a.add(s, 2, 0.6); a.over(s, 0.8)
    # Globus
    s, c = a.layer()
    c.set_source_rgba(*hexc('#2f7bff', 0.22)); c.set_line_width(1.2)
    gx, gy, gr = cx, cy - 40, 128
    c.arc(gx, gy, gr, 0, math.tau); c.stroke()
    for k in (0.35, 0.7):
        c.save(); c.translate(gx, gy); c.scale(k, 1); c.arc(0, 0, gr, 0, math.tau); c.restore(); c.stroke()
        c.save(); c.translate(gx, gy); c.scale(1, k); c.arc(0, 0, gr, 0, math.tau); c.restore(); c.stroke()
    a.over(s)

    def arcs(width_boost=0):
        s, c = a.layer()
        for i, r in enumerate((52, 96, 140)):
            c.arc(cx, cy, r, math.radians(-138), math.radians(-42))
            c.set_line_width(20 + width_boost)
            c.set_source(lin(cx - r, cy - r, cx + r, cy, [(0, '#22d3ff'), (1, '#2f6bff')])); c.stroke()
        c.arc(cx, cy, 17 + width_boost / 2, 0, math.tau); c.set_source(lin(cx, cy - 17, cx, cy + 17, [(0, '#7ef0ff'), (1, '#2f8dff')])); c.fill()
        return s
    g = arcs(6)
    a.add(g, 10, 1.0); a.add(g, 30, 0.8); a.add(g, 60, 0.5)
    a.over(arcs())
    # Glanz
    s, c = a.layer()
    for r in (52, 96, 140):
        c.arc(cx, cy, r + 5, math.radians(-128), math.radians(-70)); c.set_line_width(3); c.set_source_rgba(1, 1, 1, 0.45); c.stroke()
    a.add(s, 2, 0.6)
    a.vignette(0.6)
    a.save(f'{OUT}/tile-network.jpg')


# ------------------------------------------------------------------ WINDOWS (Monitor + Zahnrad, kein Logo)
def gear_path(c, x, y, r, teeth=8, tooth=0.28):
    for i in range(teeth * 2):
        a0 = i * math.pi / teeth
        rr = r if i % 2 == 0 else r * (1 - tooth)
        a1 = a0 + math.pi / teeth
        c.arc(x, y, rr, a0, a1) if i == 0 else c.arc(x, y, rr, a0, a1)
    c.close_path()


def windows():
    a = base(37, '#0a2a72', '#020511', accent='#2f8dff', crack='#4aa3ff', cx=0.45, cy=0.5,
             bolts=[(0.0, 0.8, 0.25, 1.0), (0.8, 0.0, 1.0, 0.35)])
    mx, my, mw, mh = 70, 62, 238, 156
    s, c = a.layer()
    rrect(c, mx - 6, my - 6, mw + 12, mh + 12, 14); c.set_source_rgba(*hexc('#3d8bff', 1)); c.set_line_width(5); c.stroke()
    a.add(s, 12, 0.9); a.add(s, 34, 0.6)
    s, c = a.layer()
    # Standfuss
    c.move_to(mx + mw / 2 - 26, my + mh + 6); c.line_to(mx + mw / 2 + 26, my + mh + 6); c.line_to(mx + mw / 2 + 40, my + mh + 40); c.line_to(mx + mw / 2 - 40, my + mh + 40); c.close_path()
    c.set_source(lin(0, my + mh, 0, my + mh + 40, [(0, '#1b2b55'), (1, '#0b1124')])); c.fill()
    rrect(c, mx + mw / 2 - 70, my + mh + 38, 140, 10, 5); c.set_source_rgba(*hexc('#24345f')); c.fill()
    # Gehaeuse + Bildschirm
    rrect(c, mx - 6, my - 6, mw + 12, mh + 12, 14); c.set_source(lin(0, my, 0, my + mh, [(0, '#1c2a52'), (1, '#0b1230')])); c.fill()
    rrect(c, mx, my, mw, mh, 9); c.set_source(lin(mx, my, mx + mw, my + mh, [(0, '#0f3a8f'), (0.6, '#0a1f55'), (1, '#071338')])); c.fill()
    # UI im Bildschirm
    rrect(c, mx + 8, my + 8, mw - 16, 14, 4); c.set_source_rgba(*hexc('#5fb0ff', 0.55)); c.fill()
    rrect(c, mx + 8, my + 28, 50, mh - 36, 5); c.set_source_rgba(*hexc('#2f7bff', 0.35)); c.fill()
    for i in range(4):
        rrect(c, mx + 14, my + 38 + i * 22, 38, 8, 3); c.set_source_rgba(*hexc('#9fd0ff', 0.6 if i == 1 else 0.3)); c.fill()
    for i, v in enumerate((0.75, 0.45, 0.9)):
        y = my + 44 + i * 34
        c.move_to(mx + 70, y); c.line_to(mx + mw - 20, y); c.set_source_rgba(*hexc('#2a5fc0', 0.9)); c.set_line_width(5); c.stroke()
        c.move_to(mx + 70, y); c.line_to(mx + 70 + (mw - 90) * v, y); c.set_source(lin(mx + 70, y, mx + mw, y, [(0, '#22d3ff'), (1, '#3d7bff')])); c.stroke()
        c.arc(mx + 70 + (mw - 90) * v, y, 7, 0, math.tau); c.set_source_rgba(1, 1, 1, 0.95); c.fill()
    a.over(s)
    # Bildschirm-Glanz
    s, c = a.layer()
    c.move_to(mx, my); c.line_to(mx + mw * 0.55, my); c.line_to(mx + mw * 0.3, my + mh); c.line_to(mx, my + mh); c.close_path()
    c.set_source(lin(mx, my, mx + mw * 0.4, my + mh, [(0, (1, 1, 1, 0.10)), (1, (1, 1, 1, 0))])); c.fill()
    a.over(s)
    # Zahnrad
    gx, gy, gr = 300, 220, 58
    def gear(stroke_only=False):
        s, c = a.layer()
        gear_path(c, gx, gy, gr, 9, 0.24)
        c.new_sub_path(); c.arc_negative(gx, gy, gr * 0.36, math.tau, 0)
        if stroke_only:
            c.set_source_rgba(*hexc('#a06bff')); c.set_line_width(6); c.stroke()
        else:
            c.set_fill_rule(cairo.FILL_RULE_EVEN_ODD)
            c.set_source(lin(gx - gr, gy - gr, gx + gr, gy + gr, [(0, '#b98cff'), (0.5, '#7b3dff'), (1, '#3a1689')])); c.fill_preserve()
            c.set_source_rgba(*hexc('#e2ccff', 0.9)); c.set_line_width(1.6); c.stroke()
        return s
    g = gear(True); a.add(g, 10, 0.9); a.add(g, 28, 0.6)
    a.over(gear())
    a.vignette(0.6)
    a.save(f'{OUT}/tile-windows.jpg')


# ------------------------------------------------------------------ FPS
def fps():
    a = base(41, '#3a0f6e', '#07030f', crack='#b55cff', cx=0.5, cy=0.42,
             bolts=[(0.0, 0.55, 0.22, 0.0), (1.0, 0.2, 0.78, 1.0)])
    cx, cy, r = W / 2, H * 0.4, 78
    # Speedlines
    s, c = a.layer()
    R = a.rnd
    for _ in range(26):
        y = R.uniform(30, H - 30); x = R.uniform(-40, W)
        L = R.uniform(40, 140)
        c.move_to(x, y); c.line_to(x + L, y - L * 0.18)
        c.set_source_rgba(*hexc('#a66bff', R.uniform(0.1, 0.35))); c.set_line_width(R.uniform(1, 2.4)); c.stroke()
    a.add(s, 2, 0.5); a.over(s)

    def reticle(w=0):
        s, c = a.layer()
        c.set_source(lin(cx - r, cy - r, cx + r, cy + r, [(0, '#f0d9ff'), (0.5, '#b26bff'), (1, '#7a2dff')]))
        for k in range(4):
            a0 = k * math.pi / 2 + math.radians(14)
            c.arc(cx, cy, r, a0, a0 + math.radians(62)); c.set_line_width(9 + w); c.stroke()
        c.arc(cx, cy, r * 0.42, 0, math.tau); c.set_line_width(4 + w); c.stroke()
        for k in range(4):
            ang = k * math.pi / 2
            c.move_to(cx + math.cos(ang) * (r * 0.62), cy + math.sin(ang) * (r * 0.62))
            c.line_to(cx + math.cos(ang) * (r * 1.28), cy + math.sin(ang) * (r * 1.28)); c.set_line_width(6 + w); c.stroke()
        c.arc(cx, cy, 7 + w / 2, 0, math.tau); c.fill()
        return s
    g = reticle(3); a.add(g, 7, 0.75); a.add(g, 22, 0.5); a.add(g, 50, 0.3)
    a.over(reticle())
    # FPS-Schriftzug
    def word(stroke=False):
        s, c = a.layer()
        text(c, 'FPS', cx, H * 0.79, 86, '#ffffff', src=lin(0, H * 0.68, 0, H * 0.92, [(0, '#ffffff'), (0.55, '#d6b4ff'), (1, '#8a4dff')]))
        if stroke:
            c.set_source_rgba(*hexc('#9b4dff')); c.set_line_width(10); c.stroke()
        else:
            c.fill_preserve(); c.set_source_rgba(*hexc('#2a0c5a')); c.set_line_width(2.5); c.stroke()
        return s
    g = word(True); a.add(g, 8, 0.9); a.add(g, 24, 0.6)
    a.over(word())
    a.vignette(0.6)
    a.save(f'{OUT}/tile-fps.jpg')


# ------------------------------------------------------------------ "Battle Royale" (Fortnite-Kachel, eigenes Motiv: Sturmauge)
def storm():
    a = Art(W, H, 53)
    a.background('#1b3cff', '#05061a', 0.55, 0.45, 0.85)
    a.shards('#3a7bff', n=12, alpha=0.22)
    cx, cy = W * 0.55, H * 0.46
    s, c = a.layer()
    R = a.rnd
    for i in range(46):
        r0 = R.uniform(30, 210); sweep = R.uniform(0.6, 1.8); a0 = R.uniform(0, math.tau)
        c.save(); c.translate(cx, cy); c.scale(1, 0.62)
        c.arc(0, 0, r0, a0, a0 + sweep)
        c.restore()
        col = R.choice(['#7d4dff', '#4f8bff', '#b35cff', '#3fd0ff'])
        c.set_source_rgba(*hexc(col, R.uniform(0.25, 0.7))); c.set_line_width(R.uniform(2, 7)); c.stroke()
    a.add(s, 6, 0.8); a.add(s, 20, 0.5); a.over(s)
    # Auge
    s, c = a.layer()
    g = cairo.RadialGradient(cx, cy, 0, cx, cy, 70)
    g.add_color_stop_rgba(0, 0.85, 0.95, 1, 1); g.add_color_stop_rgba(0.25, 0.45, 0.65, 1, 0.9); g.add_color_stop_rgba(1, 0.3, 0.2, 1, 0)
    c.save(); c.translate(cx, cy); c.scale(1, 0.62); c.arc(0, 0, 70, 0, math.tau); c.restore()
    c.set_source(g); c.fill()
    a.add(s, 10, 0.8); a.over(s)
    a.cracks('#c9a0ff', [(0.55, 0.46, 0.18, 1.0), (0.55, 0.46, 0.95, 0.05), (0.56, 0.47, 1.0, 0.95)], width=2.6, strength=1.1)
    # Gleiter-Silhouette
    s, c = a.layer()
    gx, gy = W * 0.22, H * 0.26
    c.move_to(gx - 38, gy); c.curve_to(gx - 20, gy - 22, gx + 20, gy - 22, gx + 38, gy); c.curve_to(gx + 20, gy - 10, gx - 20, gy - 10, gx - 38, gy); c.close_path()
    c.set_source(lin(gx - 40, gy - 20, gx + 40, gy, [(0, '#ffffff'), (1, '#9ab8ff')])); c.fill()
    for dx in (-30, -10, 10, 30):
        c.move_to(gx + dx, gy - 2); c.line_to(gx, gy + 34); c.set_source_rgba(1, 1, 1, 0.7); c.set_line_width(1); c.stroke()
    c.arc(gx, gy + 40, 7, 0, math.tau); c.set_source_rgba(*hexc('#dfe8ff')); c.fill()
    a.add(s, 6, 0.7); a.over(s)
    a.particles('#cfe0ff', n=50)
    a.vignette(0.55)
    a.save(f'{OUT}/tile-fortnite.jpg')


# ------------------------------------------------------------------ Taktik-Shooter (Valorant-Kachel, eigenes Motiv)
def tactical():
    a = Art(W, H, 61)
    a.background('#5a0a1e', '#0b0306', 0.58, 0.48, 0.85)
    a.shards('#ff4655', n=14, alpha=0.26)
    cx, cy = W * 0.55, H * 0.5
    def brackets(w=0):
        s, c = a.layer()
        c.set_source(lin(cx - 90, cy - 90, cx + 90, cy + 90, [(0, '#ffd0d6'), (0.5, '#ff4655'), (1, '#b3122d')]))
        L, r = 34, 86
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = cx + sx * r, cy + sy * r * 0.82
                c.move_to(x, y - sy * L); c.line_to(x, y); c.line_to(x - sx * L, y)
                c.set_line_width(8 + w); c.set_line_join(cairo.LINE_JOIN_MITER); c.set_line_cap(cairo.LINE_CAP_SQUARE); c.stroke()
        # Raute
        c.move_to(cx, cy - 40); c.line_to(cx + 30, cy); c.line_to(cx, cy + 40); c.line_to(cx - 30, cy); c.close_path()
        c.set_line_width(5 + w); c.stroke()
        c.arc(cx, cy, 6 + w / 2, 0, math.tau); c.fill()
        # Visierlinien
        for d in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            c.move_to(cx + d[0] * 46, cy + d[1] * 50); c.line_to(cx + d[0] * 70, cy + d[1] * 66); c.set_line_width(4 + w); c.stroke()
        return s
    g = brackets(5); a.add(g, 9, 1.0); a.add(g, 26, 0.8); a.add(g, 56, 0.45)
    a.over(brackets())
    # scharfe Splitter im Vordergrund
    s, c = a.layer()
    for (pts, al) in [([(10, 300), (120, 210), (80, 330)], 0.8), ([(330, 20), (400, 0), (400, 130)], 0.7), ([(250, 330), (300, 260), (340, 330)], 0.6)]:
        c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path()
        c.set_source(lin(pts[0][0], pts[0][1], pts[1][0], pts[1][1], [(0, (1, 0.27, 0.33, al)), (1, (0.4, 0.02, 0.08, al * 0.4))])); c.fill()
    a.over(s)
    a.cracks('#ff6b7a', [(0.0, 0.2, 0.3, 0.0), (1.0, 0.65, 0.75, 1.0)], width=1.6, strength=0.7)
    a.particles('#ffc2c8', n=34)
    a.vignette(0.55)
    a.save(f'{OUT}/tile-valorant.jpg')


# ------------------------------------------------------------------ Open-World-Stadt (GTA-Kachel, eigenes Motiv: Skyline bei Sonnenuntergang)
def city():
    a = Art(W, H, 71)
    a.linear_bg([(0, '#1a0638'), (0.45, '#7a1d6b'), (0.72, '#f06a3a'), (1, '#2a0b20')])
    cx, cy = W * 0.6, H * 0.47
    s, c = a.layer()
    g = cairo.RadialGradient(cx, cy, 0, cx, cy, 95)
    g.add_color_stop_rgba(0, 1, 0.85, 0.45, 1); g.add_color_stop_rgba(0.6, 1, 0.45, 0.35, 1); g.add_color_stop_rgba(1, 1, 0.3, 0.4, 0)
    c.arc(cx, cy, 78, 0, math.tau); c.set_source(g); c.fill()
    a.add(s, 22, 0.7); a.over(s)
    # Streifen in der Sonne
    s, c = a.layer()
    for i in range(6):
        y = cy + 8 + i * 11
        c.rectangle(0, y, W, 3 + i * 0.8); c.set_source_rgba(*hexc('#3b0d3a', 0.9)); c.fill()
    a.over(s)
    # Skyline
    R = a.rnd
    s, c = a.layer()
    x = -10
    windows = []
    while x < W + 10:
        bw = R.uniform(18, 46); bh = R.uniform(60, 190)
        top = H * 0.9 - bh
        c.rectangle(x, top, bw, bh + 40)
        c.set_source(lin(0, top, 0, H, [(0, '#2a0f3c'), (1, '#0c0512')])); c.fill()
        if R.random() < 0.4:
            c.move_to(x + bw / 2, top); c.line_to(x + bw / 2, top - R.uniform(10, 30)); c.set_source_rgba(*hexc('#2a0f3c')); c.set_line_width(2); c.stroke()
        for wy in range(int(top + 8), int(H * 0.9), 9):
            for wx in range(int(x + 4), int(x + bw - 4), 7):
                if R.random() < 0.28: windows.append((wx, wy))
        x += bw + R.uniform(-4, 4)
    a.over(s)
    s, c = a.layer()
    for (wx, wy) in windows:
        c.rectangle(wx, wy, 3, 4); c.set_source_rgba(*hexc(R.choice(['#ffd27a', '#ff9ad5', '#7ee8ff']), R.uniform(0.5, 1))); c.fill()
    a.add(s, 3, 0.8); a.over(s)
    # Palmen
    def palm(px, py, hgt, lean):
        s, c = a.layer()
        c.set_source_rgba(*hexc('#08030c'))
        c.move_to(px - 4, py); c.curve_to(px - 2 + lean * 0.3, py - hgt * 0.5, px + lean, py - hgt * 0.8, px + lean, py - hgt)
        c.line_to(px + lean + 5, py - hgt); c.curve_to(px + lean + 3, py - hgt * 0.8, px + 6 + lean * 0.3, py - hgt * 0.5, px + 4, py); c.close_path(); c.fill()
        tx, ty = px + lean + 2, py - hgt
        for ang, ln in [(-160, 62), (-130, 56), (-95, 44), (-60, 58), (-25, 64), (10, 52), (170, 50)]:
            a0 = math.radians(ang)
            ex, ey = tx + math.cos(a0) * ln, ty + math.sin(a0) * ln + ln * 0.35
            mx, my = tx + math.cos(a0) * ln * 0.5, ty + math.sin(a0) * ln * 0.5 - 8
            c.move_to(tx, ty); c.curve_to(mx, my - 6, mx, my, ex, ey); c.curve_to(mx, my + 8, mx, my + 6, tx, ty + 4); c.fill()
        a.over(s)
    palm(60, H + 4, 230, 26); palm(352, H + 4, 196, -22)
    a.cracks('#ff8fd0', [(0.0, 0.05, 0.25, 0.0)], width=1.2, strength=0.5)
    a.particles('#ffd6f0', n=26)
    a.vignette(0.55)
    a.save(f'{OUT}/tile-gta.jpg')


# ------------------------------------------------------------------ Gamepad (OTHER GAME)
def gamepad():
    a = base(83, '#34106e', '#07030f', crack='#b06bff', cx=0.5, cy=0.5,
             bolts=[(0.0, 0.7, 0.2, 1.0), (1.0, 0.1, 0.75, 0.0)])
    cx, cy = W / 2, H * 0.52
    def body_path(c, k=1.0):
        c.save(); c.translate(cx, cy); c.scale(k, k)
        c.move_to(-60, -58); c.line_to(60, -58)
        c.curve_to(110, -58, 140, -40, 150, 10)
        c.curve_to(160, 62, 150, 96, 120, 98)
        c.curve_to(96, 100, 84, 70, 64, 46)
        c.line_to(-64, 46)
        c.curve_to(-84, 70, -96, 100, -120, 98)
        c.curve_to(-150, 96, -160, 62, -150, 10)
        c.curve_to(-140, -40, -110, -58, -60, -58)
        c.close_path(); c.restore()
    s, c = a.layer(); body_path(c, 1.0); c.set_source_rgba(*hexc('#9a4dff')); c.set_line_width(8); c.stroke()
    a.add(s, 12, 1.0); a.add(s, 34, 0.7)
    s, c = a.layer()
    body_path(c)
    c.set_source(lin(cx, cy - 60, cx, cy + 100, [(0, '#6a35d6'), (0.45, '#3b1b8a'), (1, '#160a36')])); c.fill_preserve()
    c.set_source_rgba(*hexc('#d4b3ff', 0.9)); c.set_line_width(2); c.stroke()
    # D-Pad
    dx, dy = cx - 78, cy - 6
    for (w, h) in ((14, 44), (44, 14)):
        rrect(c, dx - w / 2, dy - h / 2, w, h, 4); c.set_source_rgba(*hexc('#140834')); c.fill()
    # Sticks
    for sx, sy in ((cx - 38, cy + 34), (cx + 38, cy + 34)):
        c.arc(sx, sy, 20, 0, math.tau); c.set_source_rgba(*hexc('#0f0628')); c.fill()
        c.arc(sx, sy, 13, 0, math.tau); c.set_source(lin(sx, sy - 13, sx, sy + 13, [(0, '#4b2a8f'), (1, '#1d0d45')])); c.fill()
    a.over(s)
    # Tasten (leuchtend)
    s, c = a.layer()
    bx, by = cx + 80, cy - 6
    for (ox, oy, col) in ((0, -20, '#3fe6ff'), (20, 0, '#ff4fd8'), (0, 20, '#4dff9a'), (-20, 0, '#ffd34d')):
        c.arc(bx + ox, by + oy, 9, 0, math.tau); c.set_source_rgba(*hexc(col)); c.fill()
    c.arc(cx, cy - 28, 7, 0, math.tau); c.set_source_rgba(*hexc('#c48dff')); c.fill()
    a.add(s, 5, 1.0); a.add(s, 14, 0.6); a.over(s)
    # Glanz
    s, c = a.layer()
    c.move_to(cx - 60, cy - 52); c.curve_to(cx - 20, cy - 58, cx + 40, cy - 58, cx + 70, cy - 50)
    c.set_source_rgba(1, 1, 1, 0.35); c.set_line_width(3); c.stroke()
    a.add(s, 2, 0.6)
    a.vignette(0.6)
    a.save(f'{OUT}/tile-other.jpg')


for f in (wasd, network, windows, fps, storm, tactical, city, gamepad):
    f()
print('ok')
