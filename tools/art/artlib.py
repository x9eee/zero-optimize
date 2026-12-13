"""Kleine Render-Bibliothek fuer die ZERO-OPTIMIZE-Illustrationen (cairo + OpenCV)."""
import math, random
import numpy as np
import cairocffi as cairo
import cv2


def hexc(h, a=1.0):
    h = h.lstrip('#')
    return (int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)


class Art:
    def __init__(self, w, h, seed=7):
        self.w, self.h = w, h
        self.img = np.zeros((h, w, 3), np.float32)  # linear-ish RGB 0..1
        self.rnd = random.Random(seed)

    # ------------------------------------------------------------------ Ebenen
    def layer(self):
        s = cairo.ImageSurface(cairo.FORMAT_ARGB32, self.w, self.h)
        c = cairo.Context(s)
        c.set_line_join(cairo.LINE_JOIN_ROUND)
        c.set_line_cap(cairo.LINE_CAP_ROUND)
        return s, c

    def _arr(self, s):
        s.flush()
        a = np.ndarray((self.h, s.get_stride() // 4, 4), np.uint8, s.get_data())[:, :self.w]
        rgb = a[..., [2, 1, 0]].astype(np.float32) / 255.0  # vormultipliziert
        al = a[..., 3:4].astype(np.float32) / 255.0
        return rgb, al

    def over(self, s, opacity=1.0):
        rgb, al = self._arr(s)
        self.img = rgb * opacity + self.img * (1 - al * opacity)

    def add(self, s, sigma=0.0, strength=1.0):
        rgb, _ = self._arr(s)
        if sigma > 0:
            rgb = cv2.GaussianBlur(rgb, (0, 0), sigma)
        self.img = self.img + rgb * strength

    def glow(self, s, sigmas=((4, 0.9), (14, 0.8), (36, 0.55)), core=True):
        for sg, st in sigmas:
            self.add(s, sg, st)
        if core:
            self.over(s)

    # ------------------------------------------------------------------ Hintergrund
    def background(self, c0='#2a0f5c', c1='#07040f', cx=0.5, cy=0.5, r=0.75):
        s, c = self.layer()
        g = cairo.RadialGradient(self.w * cx, self.h * cy, 0, self.w * cx, self.h * cy, max(self.w, self.h) * r)
        g.add_color_stop_rgba(0, *hexc(c0))
        g.add_color_stop_rgba(1, *hexc(c1))
        c.set_source(g); c.paint()
        self.over(s)

    def linear_bg(self, stops, x0=0, y0=0, x1=0, y1=1):
        s, c = self.layer()
        g = cairo.LinearGradient(x0 * self.w, y0 * self.h, x1 * self.w, y1 * self.h)
        for off, col in stops:
            g.add_color_stop_rgba(off, *hexc(col))
        c.set_source(g); c.paint()
        self.over(s)

    def shards(self, color='#8f3dff', n=9, alpha=0.22, edge=True):
        s, c = self.layer()
        R = self.rnd
        for _ in range(n):
            side = R.choice(['l', 'r', 't', 'b'])
            if side == 'l': x, y = R.uniform(-30, self.w * 0.25), R.uniform(0, self.h)
            elif side == 'r': x, y = R.uniform(self.w * 0.75, self.w + 30), R.uniform(0, self.h)
            elif side == 't': x, y = R.uniform(0, self.w), R.uniform(-30, self.h * 0.2)
            else: x, y = R.uniform(0, self.w), R.uniform(self.h * 0.8, self.h + 30)
            size = R.uniform(40, 120)
            ang = R.uniform(0, math.tau)
            pts = []
            for k in range(3):
                a = ang + k * math.tau / 3 + R.uniform(-0.5, 0.5)
                rr = size * R.uniform(0.4, 1.0) * (1.8 if k == 0 else 1)
                pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr))
            c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path()
            g = cairo.LinearGradient(pts[0][0], pts[0][1], pts[1][0], pts[1][1])
            r, gg, b, _ = hexc(color)
            g.add_color_stop_rgba(0, r, gg, b, alpha)
            g.add_color_stop_rgba(1, r * 0.2, gg * 0.2, b * 0.3, alpha * 0.3)
            c.set_source(g); c.fill_preserve()
            if edge:
                c.set_source_rgba(r, gg, b, alpha * 1.6); c.set_line_width(1.2); c.stroke()
            else:
                c.new_path()
        self.over(s)

    def bolt_path(self, c, x0, y0, x1, y1, seg=9, jit=18, branch=0.35, width=2.2, depth=0):
        R = self.rnd
        pts = [(x0, y0)]
        for i in range(1, seg):
            t = i / seg
            nx, ny = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            dx, dy = -(y1 - y0), (x1 - x0)
            L = math.hypot(dx, dy) or 1
            off = R.uniform(-jit, jit)
            pts.append((nx + dx / L * off, ny + dy / L * off))
        pts.append((x1, y1))
        c.set_line_width(width)
        c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.stroke()
        if depth < 2:
            for i in range(2, len(pts) - 2):
                if R.random() < branch:
                    px, py = pts[i]
                    a = math.atan2(y1 - y0, x1 - x0) + R.choice([-1, 1]) * R.uniform(0.5, 1.1)
                    L = math.hypot(x1 - x0, y1 - y0) * R.uniform(0.15, 0.35)
                    self.bolt_path(c, px, py, px + math.cos(a) * L, py + math.sin(a) * L, seg=5, jit=jit * 0.6,
                                   branch=branch * 0.5, width=width * 0.6, depth=depth + 1)

    def cracks(self, color='#b06bff', bolts=None, width=2.0, strength=1.0):
        s, c = self.layer()
        c.set_source_rgba(*hexc(color))
        for (x0, y0, x1, y1) in (bolts or []):
            self.bolt_path(c, x0 * self.w, y0 * self.h, x1 * self.w, y1 * self.h, width=width)
        self.add(s, 3, 0.9 * strength); self.add(s, 10, 0.7 * strength); self.add(s, 24, 0.35 * strength)
        # weisser Kern
        rgb, al = self._arr(s)
        self.img = self.img + (al * 0.55 * strength)

    def particles(self, color='#c9a6ff', n=40, rmax=1.8, glow=True):
        s, c = self.layer()
        R = self.rnd
        for _ in range(n):
            r, g, b, _ = hexc(color)
            c.set_source_rgba(r, g, b, R.uniform(0.3, 1))
            c.arc(R.uniform(0, self.w), R.uniform(0, self.h), R.uniform(0.5, rmax), 0, math.tau); c.fill()
        if glow: self.add(s, 3, 0.8)
        self.over(s)

    def vignette(self, strength=0.55):
        y, x = np.mgrid[0:self.h, 0:self.w].astype(np.float32)
        d = np.sqrt(((x - self.w / 2) / (self.w / 2)) ** 2 + ((y - self.h / 2) / (self.h / 2)) ** 2)
        v = 1 - np.clip(d - 0.55, 0, 1) * strength
        self.img *= v[..., None]

    def save(self, path, quality=92):
        out = np.clip(self.img, 0, 1)
        # sanfte Tonkurve gegen ausgebrannte Lichter
        out = 1 - np.exp(-out * 1.35)
        out = out / (1 - math.exp(-1.35))
        bgr = (np.clip(out, 0, 1)[..., ::-1] * 255 + 0.5).astype(np.uint8)
        if path.endswith('.png'):
            cv2.imwrite(path, bgr)
        else:
            cv2.imwrite(path, bgr, [cv2.IMWRITE_JPEG_QUALITY, quality, cv2.IMWRITE_JPEG_PROGRESSIVE, 1])


def rrect(c, x, y, w, h, r):
    c.new_sub_path()
    c.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    c.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    c.arc(x + r, y + r, r, math.pi, 1.5 * math.pi)
    c.close_path()


def lin(x0, y0, x1, y1, stops):
    g = cairo.LinearGradient(x0, y0, x1, y1)
    for off, col in stops:
        g.add_color_stop_rgba(off, *(hexc(col) if isinstance(col, str) else col))
    return g


def text(c, s, x, y, size, color, family='Exo 2', italic=True, bold=True, center=True, src=None):
    c.select_font_face(family, cairo.FONT_SLANT_ITALIC if italic else cairo.FONT_SLANT_NORMAL,
                       cairo.FONT_WEIGHT_BOLD if bold else cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(size)
    xb, yb, ew, eh, _, _ = c.text_extents(s)
    tx = x - (ew / 2 + xb) if center else x
    ty = y - (eh / 2 + yb) if center else y
    c.move_to(tx, ty)
    c.text_path(s)
    if src is not None: c.set_source(src)
    else: c.set_source_rgba(*hexc(color))
    return ew, eh
