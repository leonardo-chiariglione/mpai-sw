"""Furniture and cars with rounded forms for the MMM world (2026-12-09, the user: "make it so" - better models, not different rendering).

Everything is still made here, of numbers: no file is downloaded. Three kinds of surface on top of the boxes of meshes.py:
  rbox   a box with rounded edges (cushions, arms, table tops, drawers): smooth normals, so light runs round the edge;
  cyl    a cylinder with a smooth side (legs, poles, pots, the gas column of an office chair);
  loft   a body drawn by its stations along an axis (a car): a rounded section that changes in width and height from end to end.
The materials are those the viewer already knows by name (chair, table, desk, shelf, trim, leaves, carbody, cabin...), so nothing in the viewer changes.

Axes: space - x east, y north, z up, metres. glTF is Y-up: (x, y, z) is written (x, z, -y).
"""
import math, random

from meshes import COL

COL.update(book1=(0.55, 0.12, 0.12, 1), book2=(0.15, 0.3, 0.5, 1), book3=(0.85, 0.75, 0.4, 1), book4=(0.2, 0.4, 0.28, 1), lampshade=(0.96, 0.9, 0.75, 1),
           cushion=(0.82, 0.62, 0.3, 1), pot=(0.55, 0.3, 0.2, 1), frame=(0.18, 0.13, 0.1, 1), art=(0.85, 0.82, 0.7, 1), metal=(0.68, 0.7, 0.72, 1))

tr = lambda x, y, z: (x, z, -y)                                           # space -> glTF


def _emit(m, mat, P, N, tris):
    """Triangles over points P (space) with vertex normals N, each wound so that its front faces where the normals point."""
    pos, nor, idx = m.prims.setdefault(mat, ([], [], []))
    b = len(pos)
    pos.extend(tr(*p) for p in P); nor.extend(tr(*n) for n in N)
    for i, j, k in tris:
        a, c, d = P[i], P[j], P[k]
        u, v = (c[0] - a[0], c[1] - a[1], c[2] - a[2]), (d[0] - a[0], d[1] - a[1], d[2] - a[2])
        g = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        s = sum(g[t] * (N[i][t] + N[j][t] + N[k][t]) for t in range(3))
        if s < 0: j, k = k, j
        idx.extend((b + i, b + j, b + k))


def _norm(v):
    l = math.sqrt(sum(c * c for c in v)) or 1.0
    return (v[0] / l, v[1] / l, v[2] / l)


def rbox(m, mat, cx, cy, z0, sx, sy, sz, r=0.03, yaw=0.0, n=2):
    """A box sx (across) x sy (deep) x sz (high) standing on z0 at (cx, cy), turned yaw degrees (as chair: 0 looks north, positive west), its edges rounded by r."""
    hx, hy, hz = sx / 2, sy / 2, sz / 2
    r = min(r, hx - 1e-4, hy - 1e-4, hz - 1e-4)
    ix, iy, iz = hx - r, hy - r, hz - r
    fr = math.radians(yaw); fx, fy = -math.sin(fr), math.cos(fr); ux, uy = -fy, fx
    ts = [i / n for i in range(n + 1)]
    ax = lambda h, i: [-(i + r * t) for t in reversed(ts)] + [i + r * t for t in ts] if r > 0 else [-h, h]
    cz = z0 + hz
    for face in range(6):
        axis, sign = face // 2, 1 if face % 2 == 0 else -1
        o1, o2 = [a for a in range(3) if a != axis]
        hs = (hx, hy, hz); ins = (ix, iy, iz)
        c1, c2 = ax(hs[o1], ins[o1]), ax(hs[o2], ins[o2])
        P, N = [], []
        for u in c1:
            for v in c2:
                p = [0.0, 0.0, 0.0]; p[axis] = sign * hs[axis]; p[o1] = u; p[o2] = v
                q = [max(-ins[t], min(ins[t], p[t])) for t in range(3)]
                d = _norm([p[t] - q[t] for t in range(3)])
                e = [q[t] + d[t] * r for t in range(3)]
                P.append((cx + e[0] * ux + e[1] * fx, cy + e[0] * uy + e[1] * fy, cz + e[2])); N.append((d[0] * ux + d[1] * fx, d[0] * uy + d[1] * fy, d[2]))
        w = len(c2)
        _emit(m, mat, P, N, [t for i in range(len(c1) - 1) for j in range(w - 1) for t in ((i * w + j, (i + 1) * w + j, (i + 1) * w + j + 1), (i * w + j, (i + 1) * w + j + 1, i * w + j + 1))])


def cyl(m, mat, cx, cy, z0, z1, r, n=20, r1=None):
    """A vertical cylinder (a cone when r1, the top radius, is given) with a smooth side and flat ends."""
    r1 = r if r1 is None else r1
    P, N, T = [], [], []
    for k in range(n):
        a = 2 * math.pi * k / n; c, s = math.cos(a), math.sin(a)
        nn = _norm((c, s, (r - r1) / max(z1 - z0, 1e-6)))
        P += [(cx + r * c, cy + r * s, z0), (cx + r1 * c, cy + r1 * s, z1)]; N += [nn, nn]
    for k in range(n):
        a, b = 2 * k, 2 * ((k + 1) % n)
        T += [(a, b, a + 1), (b, b + 1, a + 1)]
    _emit(m, mat, P, N, T)
    for z, rr, nz in ((z1, r1, 1), (z0, r, -1)):
        if rr <= 1e-6: continue
        P = [(cx, cy, z)] + [(cx + rr * math.cos(2 * math.pi * k / n), cy + rr * math.sin(2 * math.pi * k / n), z) for k in range(n)]
        _emit(m, mat, P, [(0, 0, nz)] * len(P), [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)])


def loft(m, mat, stations, around=28, p=2.6):
    """A body along y. stations: (y, half-width, z bottom, z top), from one end to the other; the section at each is a rounded rectangle (squareness p: 2 an ellipse, 4 nearly a box)."""
    P, rows = [], []
    for y, w, zb, zt in stations:
        zm, hh = (zb + zt) / 2, (zt - zb) / 2; row = []
        for j in range(around):
            a = 2 * math.pi * j / around; c, s = math.cos(a), math.sin(a)
            row.append(len(P)); P.append((w * math.copysign(abs(c) ** (2 / p), c), y, zm + hh * math.copysign(abs(s) ** (2 / p), s)))
        rows.append(row)
    N = [None] * len(P)
    for i, row in enumerate(rows):
        i0, i1 = max(i - 1, 0), min(i + 1, len(rows) - 1)
        zm = (stations[i][2] + stations[i][3]) / 2
        for j, k in enumerate(row):
            a, b = P[rows[i1][j]], P[rows[i0][j]]
            dy = (a[0] - b[0], a[1] - b[1], a[2] - b[2])
            a, b = P[row[(j + 1) % around]], P[row[(j - 1) % around]]
            da = (a[0] - b[0], a[1] - b[1], a[2] - b[2])
            nn = (dy[1] * da[2] - dy[2] * da[1], dy[2] * da[0] - dy[0] * da[2], dy[0] * da[1] - dy[1] * da[0])
            q = P[k]
            if nn[0] * q[0] + nn[2] * (q[2] - zm) < 0: nn = (-nn[0], -nn[1], -nn[2])
            N[k] = _norm(nn) if abs(nn[0]) + abs(nn[1]) + abs(nn[2]) > 1e-12 else _norm((q[0], 0, q[2] - zm))
    T = [t for i in range(len(rows) - 1) for j in range(around) for t in ((rows[i][j], rows[i + 1][j], rows[i + 1][(j + 1) % around]), (rows[i][j], rows[i + 1][(j + 1) % around], rows[i][(j + 1) % around]))]
    _emit(m, mat, P, N, T)


# ------------------------------------------------------------------ the chairs, the sofa, the tables, the desk, the shelves
def chair(m, cx, cy, yaw_deg, mat='chair', arms=False, legs='trim'):
    """A chair for the Persona seated at (cx, cy) looking the way yaw says (0 north, positive west). The seat top stays at 0.45 m and the back 0.42 m behind the Persona, where the
    avatars expect them: only the form is richer - a cushion, a slightly leaning back, four legs, and arms for an armchair."""
    r = math.radians(yaw_deg); dx, dy = -math.sin(r), math.cos(r)
    sx, sy = cx - dx * 0.08, cy - dy * 0.08
    rbox(m, mat, sx, sy, 0.37, 0.5, 0.5, 0.08, 0.035, yaw_deg)                                      # the seat cushion, top at 0.45
    px, py = cx - dx * 0.42, cy - dy * 0.42
    for k in range(3):                                                                              # the back, leaning: three slices one over the other, each a little further back
        rbox(m, mat, px - dx * 0.03 * k, py - dy * 0.03 * k, 0.45 + 0.18 * k, 0.5, 0.07, 0.2, 0.03, yaw_deg)
    for a in (-0.21, 0.21):
        for b in (-0.21, 0.21):
            cyl(m, legs, sx + (-dy) * a + dx * b, sy + dx * a + dy * b, 0.0, 0.37, 0.022, 10, 0.016)
    if arms:
        for a in (-0.29, 0.29):
            rbox(m, mat, sx + (-dy) * a - dx * 0.02, sy + dx * a - dy * 0.02, 0.45, 0.07, 0.5, 0.2, 0.03, yaw_deg)


def office_chair(m, cx, cy, yaw_deg, mat='chair', arms=True):
    """The Manager's chair: a five-star base, a gas column, a seat, a tall back and two arms; the seat top at 0.45 m as for chair."""
    r = math.radians(yaw_deg); dx, dy = -math.sin(r), math.cos(r)
    sx, sy = cx - dx * 0.08, cy - dy * 0.08
    for k in range(5):
        a = 2 * math.pi * k / 5 + r
        ex, ey = sx + 0.3 * math.cos(a), sy + 0.3 * math.sin(a)
        c, s_ = math.cos(a), math.sin(a)                                                               # a spoke: a flat bar from the column to the caster
        m.prism('trim', [(sx - s_ * 0.025, sy + c * 0.025), (ex - s_ * 0.02, ey + c * 0.02), (ex + s_ * 0.02, ey - c * 0.02), (sx + s_ * 0.025, sy - c * 0.025)], 0.075, 0.1)
        cyl(m, 'trim', ex, ey, 0.0, 0.075, 0.028, 6)
    cyl(m, 'metal', sx, sy, 0.1, 0.37, 0.035, 8)
    rbox(m, mat, sx, sy, 0.36, 0.54, 0.52, 0.09, 0.04, yaw_deg, 1)
    px, py = cx - dx * 0.44, cy - dy * 0.44
    rbox(m, mat, px - dx * 0.04, py - dy * 0.04, 0.55, 0.48, 0.08, 0.5, 0.04, yaw_deg, 1)
    rbox(m, 'trim', cx - dx * 0.37, cy - dy * 0.37, 0.4, 0.07, 0.12, 0.28, 0.02, yaw_deg, 1)          # the spine that joins the back to the seat
    for a in ((-0.3, 0.3) if arms else ()):
        ax_, ay_ = sx + (-dy) * a, sy + dx * a
        rbox(m, 'trim', ax_ - dx * 0.02, ay_ - dy * 0.02, 0.58, 0.05, 0.3, 0.04, 0.015, yaw_deg)
        cyl(m, 'trim', ax_, ay_, 0.45, 0.58, 0.015, 8)


def sofa(m, x0, x1, y0, y1, mat='chair'):
    """A sofa with its back to the north wall: a frame on legs, a cushion for each seat, a back with a cushion for each seat, rounded arms. The seat top at 0.45 m."""
    w = x1 - x0; seats = max(2, round(w / 1.2)); sw = (w - 0.4) / seats
    for x in (x0 + 0.12, x1 - 0.12):
        for y in (y0 + 0.1, y1 - 0.1): cyl(m, 'trim', x, y, 0.0, 0.1, 0.03, 10, 0.022)
    rbox(m, mat, (x0 + x1) / 2, (y0 + y1) / 2, 0.1, w - 0.1, y1 - y0 - 0.05, 0.22, 0.05)             # the frame
    for k in range(seats):
        cx = x0 + 0.2 + sw * (k + 0.5)
        rbox(m, mat, cx, y0 + (y1 - y0 - 0.4) / 2 + 0.05, 0.3, sw - 0.02, y1 - y0 - 0.4, 0.16, 0.06)  # seat cushion, top 0.46
        rbox(m, mat, cx, y1 - 0.24, 0.4, sw - 0.02, 0.26, 0.62, 0.08, 0)                             # back cushion
        rbox(m, 'cushion', cx + (0.1 if k % 2 else -0.1), y1 - 0.5, 0.58, 0.4, 0.12, 0.38, 0.05, 12 if k % 2 else -12)   # a loose pillow
    for x in (x0 + 0.1, x1 - 0.1):
        rbox(m, mat, x, (y0 + y1) / 2, 0.1, 0.2, y1 - y0, 0.58, 0.07)                                # the arms
    rbox(m, mat, (x0 + x1) / 2, y1 - 0.06, 0.1, w, 0.12, 0.88, 0.05)                                 # the back frame


def table(m, x0, y0, x1, y1, h, mat='table', top=0.04):
    """A table with a rounded top on four legs."""
    rbox(m, mat, (x0 + x1) / 2, (y0 + y1) / 2, h - top, x1 - x0, y1 - y0, top, 0.015)
    for x in (x0 + 0.07, x1 - 0.07):
        for y in (y0 + 0.07, y1 - 0.07): cyl(m, 'trim', x, y, 0.0, h - top, 0.028, 10, 0.02)
    rbox(m, mat, (x0 + x1) / 2, (y0 + y1) / 2, 0.12, x1 - x0 - 0.18, y1 - y0 - 0.18, 0.02, 0.008)    # the low shelf


def books(m, x0, x1, y, z, depth=0.22, seed=0, maxh=0.3):
    """A row of books standing on a shelf at height z from x0 to x1 against the wall at y (they come forward by depth)."""
    rnd = random.Random(seed); x = x0 + 0.02
    while x < x1 - 0.1:
        w, h = 0.025 + rnd.random() * 0.03, 0.17 + rnd.random() * (maxh - 0.17)
        if rnd.random() < 0.08: x += 0.12; continue
        m.box(f'book{rnd.randint(1, 4)}', x, y, z, x + w, y + depth, z + h); x += w + 0.004


def shelves(m, x0, x1, y0, y1, h, mat='shelf', rows=5, seed=3):
    """A bookcase against the north wall: two sides, a back, a top, a plinth and the shelves with books."""
    t = 0.03
    m.box(mat, x0, y0, 0, x0 + t, y1, h); m.box(mat, x1 - t, y0, 0, x1, y1, h)
    m.box(mat, x0, y1 - 0.02, 0, x1, y1, h); m.box(mat, x0, y0, h - t, x1, y1, h); m.box('trim', x0, y0, 0, x1, y1, 0.08)
    gap = (h - 0.08 - t) / rows
    for k in range(1, rows):
        z = 0.08 + gap * k; m.box(mat, x0 + t, y0, z, x1 - t, y1 - 0.02, z + 0.025)
    for k in range(rows):
        z = 0.08 + gap * k + (0.025 if k else 0.0)
        if k == rows - 1: continue                                                                # the top shelf is left for a plant and a lamp
        books(m, x0 + t, x1 - t - (0.5 if k == 1 else 0), y1 - 0.24, z, 0.21, seed + k, gap - 0.06)


def desk(m, cx, cy, yaw=90):
    """The desk of the studio: a rounded top on two panels, with drawers on one side. Placed as the old box: 0.6 m x 2 m, top at 0.75 m (the long side runs north-south)."""
    x0, x1, y0, y1 = cx - 0.3, cx + 0.3, cy - 1.0, cy + 1.0
    rbox(m, 'desk', cx, cy, 0.71, x1 - x0, y1 - y0, 0.04, 0.015)
    m.box('desk', x0 + 0.03, y0 + 0.02, 0, x1 - 0.03, y0 + 0.05, 0.71); m.box('desk', x0 + 0.03, y1 - 0.05, 0, x1 - 0.03, y1 - 0.02, 0.71)   # the side panels
    m.box('desk', x0 + 0.03, y0 + 0.05, 0.25, x0 + 0.05, y1 - 0.05, 0.71)                                                              # the modesty panel at the far side
    for k in range(3):                                                                              # drawers in the north panel's block
        rbox(m, 'desk', cx + 0.02, y1 - 0.4, 0.13 + 0.19 * k, 0.5, 0.64, 0.17, 0.012)
        rbox(m, 'metal', cx - 0.275, y1 - 0.4, 0.2 + 0.19 * k, 0.01, 0.16, 0.025, 0.004)
    rbox(m, 'trim', cx + 0.0, cy - 0.45, 0.75, 0.16, 0.16, 0.012, 0.005)                           # a desk pad's corner
    rbox(m, 'lampshade', cx - 0.08, cy + 0.0, 0.75, 0.2, 0.28, 0.025, 0.01)                         # a notepad


def floor_lamp(m, x, y, h=1.6):
    cyl(m, 'trim', x, y, 0.0, 0.03, 0.17, 20)
    cyl(m, 'metal', x, y, 0.03, h - 0.28, 0.017, 10)
    cyl(m, 'lampshade', x, y, h - 0.32, h, 0.1, 22, 0.19)


def plant(m, x, y):
    cyl(m, 'pot', x, y, 0.0, 0.34, 0.2, 20, 0.27)
    rnd = random.Random(int(x * 10 + y * 7))
    for k in range(9):
        a = 2 * math.pi * k / 9 + rnd.random() * 0.4; d = 0.1 + rnd.random() * 0.2
        rbox(m, 'leaves', x + d * math.cos(a), y + d * math.sin(a), 0.4 + rnd.random() * 0.5, 0.3, 0.3, 0.3, 0.14)


def coat_stand(m, x, y):
    cyl(m, 'trim', x, y, 0.0, 0.04, 0.22, 20); cyl(m, 'trim', x, y, 0.04, 1.8, 0.022, 10)
    for k in range(4):
        a = math.pi / 2 * k; rbox(m, 'trim', x + 0.07 * math.cos(a), y + 0.07 * math.sin(a), 1.66, 0.12 if k % 2 else 0.04, 0.04 if k % 2 else 0.12, 0.04, 0.015)


def chest(m, x0, y0, x1, y1, h):
    """A chest of drawers in the hall, drawers with handles."""
    rbox(m, 'shelf', (x0 + x1) / 2, (y0 + y1) / 2, 0.06, x1 - x0, y1 - y0, h - 0.06, 0.02); m.box('trim', x0 + 0.03, y0 + 0.03, 0, x1 - 0.03, y1 - 0.03, 0.06)
    for k in range(3):
        z = 0.1 + (h - 0.16) / 3 * k
        rbox(m, 'desk', x1 - 0.01, (y0 + y1) / 2, z, 0.02, y1 - y0 - 0.1, (h - 0.16) / 3 - 0.03, 0.006)
        rbox(m, 'metal', x1 + 0.015, (y0 + y1) / 2, z + (h - 0.16) / 6 - 0.012, 0.02, 0.12, 0.022, 0.008)


def picture(m, x, y, z, w, h, axis='y', facing=1):
    """A framed picture on a wall: axis y = a wall that faces north/south, facing +1 = the side that looks north."""
    t = 0.03
    if axis == 'y':
        y0 = y if facing > 0 else y - t
        m.box('frame', x - w / 2, y0, z, x + w / 2, y0 + t, z + h); m.box('art', x - w / 2 + 0.05, y0 + (t if facing > 0 else -0.005), z + 0.05, x + w / 2 - 0.05, y0 + (t + 0.005 if facing > 0 else 0), z + h - 0.05)
    else:
        x0 = x if facing > 0 else x - t
        m.box('frame', x0, y - w / 2, z, x0 + t, y + w / 2, z + h); m.box('art', x0 + (t if facing > 0 else -0.005), y - w / 2 + 0.05, z + 0.05, x0 + (t + 0.005 if facing > 0 else 0), y + w / 2 - 0.05, z + h - 0.05)


# ------------------------------------------------------------------ the cars
def circle(cy, cz, r, n=24):
    return [(cy + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def car(m, body, extrude_x, length=2.32, taxi=True, cav=False):
    """A saloon facing south (-y): a smooth lofted body with a rounded nose and tail, a glass greenhouse and a roof, wheels with arches and hubs, lamps, bumpers, mirrors.
    4.6 m x 1.8 m, wheels on z = 0 - the same size as the boxes it replaces, so the bays, the lay-by and the drive of the CAV do not change.
    taxi: the chequered stripe and the TAXI sign. cav: the sensors of an autonomous vehicle - a LiDAR on the roof, cameras on the windscreen, radars in the bumpers."""
    L = length; W = 0.9
    def hw(y):                                                                                          # half-width: constant along the middle, rounded off at both ends
        e = abs(y) - (L - 0.36)
        return W if e <= 0 else W * math.sqrt(max(0.0, 1 - (e / 0.36) ** 2)) ** 0.9
    prof = [(-L, 0.74), (-L + 0.25, 0.86), (-L + 0.75, 0.96), (-L + 1.4, 1.0), (0.0, 1.0), (L - 1.2, 1.0), (L - 0.5, 0.94), (L - 0.12, 0.88), (L, 0.8)]
    def zt(y):
        for (ya, za), (yb, zb) in zip(prof, prof[1:]):
            if ya <= y <= yb: return za + (zb - za) * (y - ya) / (yb - ya)
        return prof[-1][1]
    ys = sorted({-L + L * 2 * i / 44 for i in range(45)} | {-L + 0.03, L - 0.03, -L + 0.12, L - 0.12})
    loft(m, body, [(y, max(hw(y), 0.015), 0.3 + 0.03 * (abs(y) / L) ** 4, zt(y)) for y in ys], 36, 5.0)
    # the greenhouse: the glass in a rounded section, narrower than the body, and a roof over it
    gs = [(-0.95, 0.1, 0.98, 1.0), (-0.8, 0.62, 0.98, 1.18), (-0.5, 0.74, 0.98, 1.42), (-0.3, 0.78, 0.98, 1.5), (0.9, 0.78, 0.98, 1.5), (1.1, 0.77, 0.98, 1.42), (1.3, 0.72, 0.98, 1.22), (1.46, 0.5, 0.98, 1.05), (1.5, 0.1, 0.98, 1.0)]
    if cav or taxi: cav_greenhouse(m, body)                                                              # a CAV, and a taxi (2026-12-28): clear panes held by a solid frame
    else: loft(m, 'cabin', gs, 32, 4.6)
    for x0, x1 in ((0.7, 0.94), (-0.94, -0.7)):                                                           # wheels: the tyre, the hub on its outer face, a cap
        for y in (-0.62 * L, 0.62 * L):
            extrude_x(m, 'tyre', circle(y, 0.33, 0.33, 28), x0, x1)
            ex = (x1, x1 + 0.012) if x0 > 0 else (x0 - 0.012, x0)
            extrude_x(m, 'hub', circle(y, 0.33, 0.2, 16), *ex)
            cap = (ex[1], ex[1] + 0.01) if x0 > 0 else (ex[0] - 0.01, ex[0])
            extrude_x(m, 'grille', circle(y, 0.33, 0.045, 8), *cap)
    m.box('grille', -0.66, -L - 0.05, 0.34, 0.66, -L + 0.1, 0.5); m.box('grille', -0.66, L - 0.1, 0.34, 0.66, L + 0.05, 0.5)   # bumpers
    m.box('grille', -0.35, -L - 0.03, 0.55, 0.35, -L + 0.06, 0.7)                                          # the grille
    for x in (-0.72, 0.46):
        m.box('headlight', x, -L - 0.02, 0.62, x + 0.26, -L + 0.12, 0.76); m.box('taillight', x, L - 0.12, 0.64, x + 0.26, L + 0.02, 0.82)
    for x0, x1 in ((0.78, 0.98), (-0.98, -0.78)):
        m.box('grille', x0, -0.93, 0.96, x1, -0.78, 1.06)                                                 # the mirrors, set into the shoulder of the body
    if taxi:
        for side in (1, -1):
            x0, x1 = (W - 0.02, W + 0.006) if side > 0 else (-W - 0.006, -W + 0.02)
            for k in range(30):
                y = -1.75 + k * 0.12; z0 = 0.7 if k % 2 == 0 else 0.76
                m.box('grille', x0, y, z0, x1, y + 0.12, z0 + 0.06)
        m.box('taxisign', -0.3, 0.05, 1.55, 0.3, 0.42, 1.75)
    if cav:
        m.box('grille', -0.28, 0.1, 1.54, 0.28, 0.5, 1.58)                                                # the base plate of the sensors
        for k, (r_, z0_, z1_) in enumerate(((0.12, 1.58, 1.66), (0.1, 1.66, 1.78))):
            _cyl_in(m, 'grille', 0.0, 0.3, z0_, z1_, r_)
        _cyl_in(m, 'hub', 0.0, 0.3, 1.66, 1.68, 0.115)                                                    # the ring of the LiDAR
        for x in (-0.25, 0.25): m.box('grille', x - 0.05, -0.34, 1.3, x + 0.05, -0.26, 1.38)               # the cameras at the top of the windscreen
        m.box('grille', -0.14, -0.3, 1.34, 0.14, -0.22, 1.4)
        for x in (-0.55, 0.55): m.box('grille', x - 0.08, -L - 0.01, 0.38, x + 0.08, -L + 0.02, 0.47)    # the radars
        m.box('grille', -0.1, -L - 0.01, 0.38, 0.1, -L + 0.02, 0.47)


# ------------------------------------------------------------------ the greenhouse of a CAV: clear panes held by a solid frame (2026-12-18)
# The user, from inside the CAV: the windows were black boards; they must be transparent, and joined by the solid body of the car (pillars, roof, sills). So the CAV has its glass as clear
# panes (material cavglass) and its frame - the three pillars on each side, the roof, the headers and the sills - in the colour of the body.
def _cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _quad(m, mat, a, b, c, d):
    """A flat quadrilateral a, b, c, d (in the car's frame x, y, z), the front of its triangles on the side of cross(b - a, c - a)."""
    pos, nor, idx = m.prims.setdefault(mat, ([], [], []))
    n = _norm(_cross(_sub(b, a), _sub(c, a)))
    tr = lambda p: (p[0], p[2], -p[1])                                          # to glTF: (x, z, -y)
    base = len(pos)
    for p in (a, b, c, d):
        pos.append(tr(p)); nor.append(tr(n))
    idx.extend((base, base + 1, base + 2, base, base + 2, base + 3))


def _beam(m, mat, p0, p1, t, up=(1.0, 0.0, 0.0)):
    """A straight beam of square section t from p0 to p1, its faces turned outwards."""
    d = _sub(p1, p0)
    n1 = _cross(d, up)
    if abs(n1[0]) + abs(n1[1]) + abs(n1[2]) < 1e-6: n1 = _cross(d, (0.0, 1.0, 0.0))
    n1 = _norm(n1); n2 = _norm(_cross(d, n1))
    h = t / 2
    def corner(p, s1, s2): return (p[0] + s1 * h * n1[0] + s2 * h * n2[0], p[1] + s1 * h * n1[1] + s2 * h * n2[1], p[2] + s1 * h * n1[2] + s2 * h * n2[2])
    ring = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
    A = [corner(p0, *s) for s in ring]; B = [corner(p1, *s) for s in ring]
    centre = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2)
    faces = [(A[k], A[(k + 1) % 4], B[(k + 1) % 4], B[k]) for k in range(4)] + [(A[0], A[3], A[2], A[1]), (B[0], B[1], B[2], B[3])]
    for f in faces:
        mid = tuple(sum(p[i] for p in f) / 4 for i in range(3))
        n = _cross(_sub(f[1], f[0]), _sub(f[2], f[0]))
        if n[0] * (mid[0] - centre[0]) + n[1] * (mid[1] - centre[1]) + n[2] * (mid[2] - centre[2]) < 0: f = (f[0], f[3], f[2], f[1])
        _quad(m, mat, *f)


def cav_greenhouse(m, body):
    z0, z1 = 0.97, 1.5                                   # the line of the shoulder, and the roof
    hb, ht = 0.80, 0.70                                  # half-width at the shoulder and at the roof (the sides lean in)
    yfb, yft, yrb, yrt = -0.92, -0.32, 1.45, 0.92        # front and rear, at the shoulder and at the roof (the windscreen and the rear window lean)
    g = 'cavglass'
    _quad(m, g, (-hb, yfb, z0), (hb, yfb, z0), (ht, yft, z1), (-ht, yft, z1))                  # the windscreen
    _quad(m, g, (hb, yrb, z0), (-hb, yrb, z0), (-ht, yrt, z1), (ht, yrt, z1))                  # the rear window
    _quad(m, g, (hb, yfb, z0), (hb, yrb, z0), (ht, yrt, z1), (ht, yft, z1))                    # the side windows, one on each side, held by the pillars
    _quad(m, g, (-hb, yrb, z0), (-hb, yfb, z0), (-ht, yft, z1), (-ht, yrt, z1))
    for s in (1, -1):
        _beam(m, body, (s * hb, yfb, z0), (s * ht, yft, z1), 0.09)                              # the A pillar, at the windscreen
        _beam(m, body, (s * hb, 0.30, z0), (s * ht, 0.30, z1), 0.09)                            # the B pillar, between the doors
        _beam(m, body, (s * hb, yrb, z0), (s * ht, yrt, z1), 0.10)                              # the C pillar, at the rear window
        _beam(m, body, (s * ht, yft, z1), (s * ht, yrt, z1), 0.07)                              # the roof rail
        _beam(m, body, (s * hb, yfb, z0), (s * hb, yrb, z0), 0.07)                              # the sill
    for y in (yft, yrt): _beam(m, body, (-ht, y, z1), (ht, y, z1), 0.08)                          # the headers of the roof
    for y in (yfb, yrb): _beam(m, body, (-hb, y, z0), (hb, y, z0), 0.07)                          # the cowl and the rear shelf
    rbox(m, body, 0.0, (yft + yrt) / 2, z1 - 0.03, 2 * ht + 0.04, (yrt - yft) + 0.04, 0.08, 0.03)   # the roof


def _cyl_in(m, mat, cx, cy, z0, z1, r, n=24):
    cyl(m, mat, cx, cy, z0, z1, r, n)


def round_table(m, cx, cy, radius, mat='table', sides=40):
    """A round table of a meeting room: a top 0.06 m thick at 0.72-0.78 m with a bevelled edge, a pedestal and a round foot (the old one was a prism on a prism)."""
    cyl(m, mat, cx, cy, 0.745, 0.78, radius, sides)
    cyl(m, mat, cx, cy, 0.72, 0.745, radius - 0.04, sides, radius)
    cyl(m, mat, cx, cy, 0.04, 0.72, 0.09, 24, 0.12)
    cyl(m, mat, cx, cy, 0.0, 0.04, 0.5, sides, 0.46)
