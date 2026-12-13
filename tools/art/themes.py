"""Theme- und Hintergrund-Vorschaubilder (eigene Motive)."""
import math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from artlib import Art, hexc, rrect, lin, text
import cairocffi as cairo

OUT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/art/out'
os.makedirs(OUT, exist_ok=True)
W, H = 360, 240


def mountains(a, layers, seed_off=0, snow=None):
    R = a.rnd
    for i, (col_top, col_bot, base_y, amp) in enumerate(layers):
        s, c = a.layer()
        c.move_to(0, H)
        x = 0
        pts = []
        while x <= W + 40:
            pts.append((x, base_y * H - R.uniform(0.2, 1) * amp * H))
            x += R.uniform(40, 80)
        c.line_to(0, pts[0][1])
        for p in pts: c.line_to(*p)
        c.line_to(W, H); c.close_path()
        c.set_source(lin(0, (base_y - amp) * H, 0, H, [(0, col_top), (1, col_bot)])); c.fill()
        if snow and i == 0:
            c.save()
            c.move_to(0, H); c.line_to(0, pts[0][1])
            for p in pts: c.line_to(*p)
            c.line_to(W, H); c.close_path(); c.clip()
            top = min(p[1] for p in pts)
            c.set_source(lin(0, top, 0, top + amp * H * 0.75, [(0, (1, 1, 1, 0.98)), (0.55, (0.9, 0.96, 1, 0.75)), (1, (0.8, 0.9, 1, 0))]))
            c.paint()
            c.restore()
        a.over(s)


def stars(a, n=60, col='#ffffff'):
    a.particles(col, n=n, rmax=1.3)


def default():
    a = Art(W, H, 101)
    a.linear_bg([(0, '#12052b'), (0.6, '#3a1180'), (1, '#0b0418')])
    stars(a)
    s, c = a.layer(); g = cairo.RadialGradient(W * 0.5, H * 0.62, 0, W * 0.5, H * 0.62, 140)
    g.add_color_stop_rgba(0, 0.7, 0.35, 1, 0.75); g.add_color_stop_rgba(1, 0.4, 0.1, 0.9, 0); c.set_source(g); c.paint(); a.add(s, 0, 0.6)
    a.cracks('#c08cff', [(0.62, 0.0, 0.5, 0.55), (0.1, 0.0, 0.3, 0.45)], width=1.8, strength=0.9)
    mountains(a, [('#4a1c9c', '#1a0838', 0.78, 0.38), ('#2a0e5e', '#0d0420', 0.92, 0.25), ('#160733', '#07020f', 1.02, 0.16)])
    a.vignette(0.5); a.save(f'{OUT}/theme-default.jpg')


def winter():
    a = Art(W, H, 202)
    a.linear_bg([(0, '#0b1b3f'), (0.6, '#2f6fb5'), (1, '#0a1630')])
    stars(a, 40)
    mountains(a, [('#7fb0e6', '#2b5a94', 0.8, 0.42), ('#5f93cc', '#1c3a66', 0.95, 0.24), ('#1d3a63', '#0a1630', 1.05, 0.15)], snow='#ffffff')
    s, c = a.layer(); R = a.rnd
    for _ in range(9):
        px = R.uniform(0, W); py = H * R.uniform(0.86, 1.0); h = R.uniform(30, 60)
        c.move_to(px, py - h); c.line_to(px + h * 0.3, py); c.line_to(px - h * 0.3, py); c.close_path(); c.set_source_rgba(*hexc('#0a1a30')); c.fill()
    a.over(s)
    a.particles('#ffffff', n=90, rmax=2.0)
    a.vignette(0.45); a.save(f'{OUT}/theme-winter.jpg')


def pumpkin(c, x, y, r, a):
    for dx, k in ((-0.55, 0.75), (0.55, 0.75), (0, 1.0)):
        c.save(); c.translate(x + dx * r * 0.6, y); c.scale(k * 0.62, 0.55); c.arc(0, 0, r, 0, math.tau); c.restore()
        c.set_source(lin(x, y - r, x, y + r, [(0, '#ff9a2e'), (1, '#b3420a')])); c.fill()
    c.rectangle(x - 3, y - r * 0.75, 6, 10); c.set_source_rgba(*hexc('#3a5a12')); c.fill()
    # Gesicht
    c.set_source_rgba(*hexc('#ffe27a'))
    for sx in (-1, 1):
        c.move_to(x + sx * r * 0.32, y - r * 0.2); c.line_to(x + sx * r * 0.18, y); c.line_to(x + sx * r * 0.46, y); c.close_path(); c.fill()
    c.move_to(x - r * 0.4, y + r * 0.12); c.line_to(x + r * 0.4, y + r * 0.12); c.line_to(x + r * 0.25, y + r * 0.3); c.line_to(x - r * 0.25, y + r * 0.3); c.close_path(); c.fill()


def halloween():
    a = Art(W, H, 303)
    a.linear_bg([(0, '#1a0703'), (0.55, '#6b2508'), (1, '#120402')])
    s, c = a.layer(); g = cairo.RadialGradient(W * 0.62, H * 0.38, 0, W * 0.62, H * 0.38, 54)
    g.add_color_stop_rgba(0, 1, 0.92, 0.7, 1); g.add_color_stop_rgba(0.8, 1, 0.7, 0.3, 1); g.add_color_stop_rgba(1, 1, 0.5, 0.1, 0)
    c.arc(W * 0.62, H * 0.38, 48, 0, math.tau); c.set_source(g); c.fill(); a.add(s, 18, 0.8); a.over(s)
    mountains(a, [('#2a0d05', '#120402', 0.9, 0.22), ('#0d0302', '#050101', 1.02, 0.12)])
    s, c = a.layer()
    pumpkin(c, W * 0.34, H * 0.82, 30, a); pumpkin(c, W * 0.56, H * 0.86, 22, a)
    a.over(s)
    s, c = a.layer()
    for (bx, by, k) in ((W * 0.25, H * 0.25, 1), (W * 0.82, H * 0.2, 0.7), (W * 0.45, H * 0.15, 0.6)):
        c.save(); c.translate(bx, by); c.scale(k, k)
        c.move_to(-20, 0); c.curve_to(-12, -8, -6, -4, -3, 2); c.curve_to(0, -3, 0, -3, 3, 2); c.curve_to(6, -4, 12, -8, 20, 0); c.curve_to(10, -2, 4, 6, 0, 6); c.curve_to(-4, 6, -10, -2, -20, 0)
        c.restore(); c.set_source_rgba(*hexc('#050101')); c.fill()
    a.over(s)
    a.particles('#ffb35c', n=24)
    a.vignette(0.45); a.save(f'{OUT}/theme-halloween.jpg')


def cyberpunk():
    a = Art(W, H, 404)
    a.linear_bg([(0, '#0a0420'), (0.6, '#3a0f5c'), (1, '#05030c')])
    R = a.rnd
    s, c = a.layer(); x = -5; win = []
    while x < W:
        bw = R.uniform(18, 40); bh = R.uniform(70, 200); top = H - bh
        c.rectangle(x, top, bw, bh); c.set_source(lin(0, top, 0, H, [(0, '#1a0c3a'), (1, '#07030f')])); c.fill()
        for wy in range(int(top + 6), H, 8):
            for wx in range(int(x + 3), int(x + bw - 3), 6):
                if R.random() < 0.25: win.append((wx, wy))
        x += bw + 2
    a.over(s)
    s, c = a.layer()
    for (wx, wy) in win:
        c.rectangle(wx, wy, 2.5, 3.5); c.set_source_rgba(*hexc(R.choice(['#ff2fd2', '#22e6ff', '#ffe14d']), R.uniform(0.5, 1))); c.fill()
    for _ in range(6):
        x0 = R.uniform(10, W - 40); y0 = R.uniform(H * 0.35, H * 0.8)
        rrect(c, x0, y0, R.uniform(18, 34), 7, 2); c.set_source_rgba(*hexc(R.choice(['#ff2fd2', '#22e6ff']))); c.fill()
    a.add(s, 3, 0.9); a.add(s, 10, 0.5); a.over(s)
    s, c = a.layer()
    for _ in range(60):
        x0 = R.uniform(0, W); y0 = R.uniform(0, H)
        c.move_to(x0, y0); c.line_to(x0 - 4, y0 + 14); c.set_source_rgba(0.6, 0.8, 1, 0.25); c.set_line_width(1); c.stroke()
    a.over(s)
    a.vignette(0.45); a.save(f'{OUT}/theme-cyberpunk.jpg')


def synthwave(name, sky, sun, grid, mount):
    a = Art(W, H, hash(name) % 1000)
    a.linear_bg(sky)
    stars(a, 40)
    cx, cy = W / 2, H * 0.56
    s, c = a.layer(); g = lin(cx, cy - 60, cx, cy + 20, [(0, sun[0]), (1, sun[1])])
    c.arc(cx, cy, 58, math.pi, 0); c.close_path(); c.set_source(g); c.fill(); a.add(s, 18, 0.7); a.over(s)
    s, c = a.layer()
    for i in range(5):
        c.rectangle(cx - 60, cy - 30 + i * 7, 120, 2 + i * 0.6); c.set_source_rgba(*hexc(sky[1][1], 1)); c.fill()
    a.over(s)
    mountains(a, [(mount[0], mount[1], 0.6, 0.2)])
    s, c = a.layer()
    c.rectangle(0, H * 0.6, W, H * 0.4); c.set_source(lin(0, H * 0.6, 0, H, [(0, '#0a0318'), (1, '#05010c')])); c.fill()
    r, g2, b, _ = hexc(grid)
    for i in range(-12, 13):
        c.move_to(cx + i * 12, H * 0.6); c.line_to(cx + i * 70, H); c.set_source_rgba(r, g2, b, 0.8); c.set_line_width(1.2); c.stroke()
    y = H * 0.6; step = 4
    while y < H:
        c.move_to(0, y); c.line_to(W, y); c.stroke(); step *= 1.35; y += step
    a.add(s, 3, 0.9); a.over(s)
    a.vignette(0.45); a.save(f'{OUT}/theme-{name}.jpg')


def custom():
    a = Art(W, H, 505)
    a.linear_bg([(0, '#4b1fd1'), (0.5, '#1d7bd8'), (1, '#0fd1c0')], 0, 0, 1, 1)
    s, c = a.layer(); R = a.rnd
    for i in range(7):
        c.move_to(R.uniform(-50, W), -10); c.line_to(R.uniform(0, W + 50), H + 10)
        c.set_source_rgba(1, 1, 1, 0.12); c.set_line_width(R.uniform(8, 30)); c.stroke()
    a.over(s)
    # Palette
    s, c = a.layer(); cx, cy = W / 2, H / 2
    c.arc(cx, cy, 46, 0, math.tau); c.set_source_rgba(1, 1, 1, 0.92); c.fill()
    c.arc(cx + 20, cy + 20, 12, 0, math.tau); c.set_operator(cairo.OPERATOR_CLEAR); c.fill(); c.set_operator(cairo.OPERATOR_OVER)
    for (ang, col) in ((200, '#ff4fd8'), (245, '#ffd34d'), (290, '#4dff9a'), (335, '#3fe6ff')):
        a0 = math.radians(ang); c.arc(cx + math.cos(a0) * 26, cy + math.sin(a0) * 26, 8, 0, math.tau); c.set_source_rgba(*hexc(col)); c.fill()
    a.add(s, 10, 0.3); a.over(s)
    a.vignette(0.4); a.save(f'{OUT}/theme-custom.jpg')


# --------------------------------------------------------------- Hintergrund-Vorschauen
def bg_animated():
    a = Art(W, H, 606)
    a.background('#2a0e5e', '#05030b', 0.5, 0.5, 0.8)
    a.shards('#8f3dff', n=12, alpha=0.22)
    a.cracks('#b77bff', [(0.0, 0.2, 0.45, 0.0), (1.0, 0.85, 0.55, 1.0), (0.0, 0.9, 0.3, 0.6), (1.0, 0.1, 0.8, 0.45)], width=2.0, strength=1.0)
    a.particles(n=40)
    a.vignette(0.5); a.save(f'{OUT}/bg-animated.jpg')


def bg_static():
    a = Art(W, H, 707)
    a.background('#1d0a42', '#05030b', 0.5, 0.35, 0.9)
    mountains(a, [('#2a0e5e', '#0d0420', 0.85, 0.3), ('#150733', '#06020d', 1.0, 0.18)])
    a.vignette(0.5); a.save(f'{OUT}/bg-static.jpg')


def bg_particles():
    a = Art(W, H, 808)
    a.background('#1a0a3a', '#04020a', 0.5, 0.5, 0.9)
    a.particles('#c9a6ff', n=140, rmax=2.4)
    a.particles('#8f3dff', n=40, rmax=3.2)
    a.vignette(0.5); a.save(f'{OUT}/bg-particles.jpg')


for f in (default, winter, halloween, cyberpunk, custom, bg_animated, bg_static, bg_particles):
    f()
synthwave('neonpurple', [(0, '#12022a'), (0.55, '#5a0f8a'), (1, '#1a0330')], ('#ffd1f5', '#ff3fb8'), '#c04cff', ('#3a0f6e', '#14052a'))
synthwave('neonblue', [(0, '#020a2a'), (0.55, '#0f3a8a'), (1, '#03102a')], ('#d1f5ff', '#2f8dff'), '#22d3ff', ('#0f2a6e', '#05102a'))
print('ok')


def christmas():
    a = Art(W, H, 909)
    a.linear_bg([(0, '#0a0d1a'), (0.6, '#1c2340'), (1, '#0a0b12')])
    stars(a, 50)
    mountains(a, [('#d9e8ff', '#5d7299', 0.86, 0.22), ('#1a2236', '#0b0f19', 1.02, 0.12)], snow='#ffffff')
    s, c = a.layer(); R = a.rnd
    # Tannenbaum mit Lichtern
    tx, ty = W * 0.5, H * 0.9
    for i, (wd, y0) in enumerate(((70, 0), (56, -38), (40, -70), (24, -96))):
        c.move_to(tx - wd, ty + y0); c.line_to(tx + wd, ty + y0); c.line_to(tx, ty + y0 - 58); c.close_path()
        c.set_source(lin(0, ty + y0 - 58, 0, ty + y0, [(0, '#1f8f50'), (1, '#0d4a2a')])); c.fill()
    c.rectangle(tx - 7, ty, 14, 14); c.set_source_rgba(*hexc('#4a2c17')); c.fill()
    a.over(s)
    s, c = a.layer()
    for k in range(26):
        lx = tx + R.uniform(-60, 60); ly = ty - R.uniform(0, 150)
        if abs(lx - tx) > (ly - (ty - 160)) * 0.45: continue
        c.arc(lx, ly, 2.4, 0, math.tau); c.set_source_rgba(*hexc(R.choice(['#ff3b4e', '#ffd166', '#4cb8ff', '#3fe08a']))); c.fill()
    # Stern
    c.move_to(tx, ty - 168)
    for k in range(1, 10):
        ang = -math.pi / 2 + k * math.pi / 5; rr = 10 if k % 2 == 0 else 4
        c.line_to(tx + math.cos(ang) * rr, ty - 158 + math.sin(ang) * rr)
    c.close_path(); c.set_source_rgba(*hexc('#ffd166')); c.fill()
    a.add(s, 4, 1.0); a.add(s, 12, 0.5); a.over(s)
    a.particles('#ffffff', n=80, rmax=1.8)
    a.vignette(0.45); a.save(f'{OUT}/theme-christmas.jpg')


def moon_scene(name, sky, moon, mount, particles, light='#ffffff'):
    a = Art(W, H, hash(name) % 997)
    a.linear_bg(sky)
    stars(a, 70)
    mx, my, mr = W * 0.72, H * 0.3, 30
    s, c = a.layer()
    g = cairo.RadialGradient(mx, my, 0, mx, my, mr * 4)
    r_, g_, b_, _ = hexc(moon)
    g.add_color_stop_rgba(0, r_, g_, b_, 0.55); g.add_color_stop_rgba(1, r_, g_, b_, 0)
    c.arc(mx, my, mr * 4, 0, math.tau); c.set_source(g); c.fill()
    c.arc(mx, my, mr, 0, math.tau); c.set_source(lin(mx - mr, my - mr, mx + mr, my + mr, [(0, light), (1, moon)])); c.fill()
    for dx, dy, rr in ((-8, -5, 6), (9, 8, 4), (11, -11, 3)):
        c.arc(mx + dx, my + dy, rr, 0, math.tau); c.set_source_rgba(0, 0, 0, 0.18); c.fill()
    a.add(s, 10, 0.5); a.over(s)
    mountains(a, mount)
    a.particles(particles, n=40)
    a.vignette(0.45); a.save(f'{OUT}/theme-{name}.jpg')

christmas()
moon_scene('midnight', [(0, '#02040c'), (0.65, '#13205a'), (1, '#03050d')], '#dde6ff', [('#1a2550', '#0a1028', 0.85, 0.3), ('#0b1230', '#03060f', 1.02, 0.16)], '#c9d6ff')
moon_scene('bloodmoon', [(0, '#080203'), (0.6, '#3b070c'), (1, '#070102')], '#ff3b30', [('#3a0a10', '#120305', 0.86, 0.28), ('#160406', '#050101', 1.02, 0.15)], '#ff8a4c', light='#ff9a8a')
print('ok')
