"""The taxi of the Metaverse Square (taxi.glb): a yellow saloon car with dark windows, wheels, bumpers, lights, a chequered stripe and the TAXI sign on its roof (2026-11-28, the
author: "the cabs are really too stylised. can you make them resemble more a vehicle than a soap box?").

  python AllApps/MMM/World/make_taxi.py          (make_city.py also calls it)

The car faces south (-y) in its own frame, its wheels on z = 0; 4.6 m long, 1.8 m wide, 1.75 m high to the top of its sign - the size of the box it replaces, so the bays, the
lay-by and the drive of the CAV are unchanged. Its side shape is drawn in (y, z) and extruded across the car (x).

Axes: x east, y north, z up, metres (AllApps/MMM/Docs/AXES.md).
"""
import math, os

from meshes import COL, Mesh

COL.update(taxisign=(0.98, 0.96, 0.86, 1), grille=(0.12, 0.12, 0.13, 1), hub=(0.72, 0.72, 0.74, 1))


def extrude_x(m, mat, pts, x0, x1):
    """A convex polygon pts = [(y, z), ...] (counter-clockwise with y to the right and z up, as seen from +x), extruded from x0 to x1."""
    pos, nor, idx = m.prims.setdefault(mat, ([], [], []))
    tr = lambda x, y, z: (x, z, -y)                                      # to glTF: (x, z, -y)

    def face(n, vs):
        (ax, ay, az), (bx, by, bz), (cx, cy, cz) = vs[0], vs[1], vs[2]
        u, v = (bx - ax, by - ay, bz - az), (cx - ax, cy - ay, cz - az)
        c = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        if c[0] * n[0] + c[1] * n[1] + c[2] * n[2] < 0: vs = list(reversed(vs))   # the front of each triangle outwards
        b = len(pos); pos.extend(tr(*p) for p in vs); nor.extend([tr(*n)] * len(vs))
        idx.extend(i for k in range(1, len(vs) - 1) for i in (b, b + k, b + k + 1))

    face((1, 0, 0), [(x1, y, z) for y, z in pts]); face((-1, 0, 0), [(x0, y, z) for y, z in pts])
    for (ay, az), (by, bz) in zip(pts, pts[1:] + pts[:1]):
        dy, dz = by - ay, bz - az; ln = math.hypot(dy, dz) or 1.0
        face((0, dz / ln, -dy / ln), [(x0, ay, az), (x0, by, bz), (x1, by, bz), (x1, ay, az)])


def circle(cy, cz, r, n=18):
    return [(cy + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def build(path):
    car = Mesh()
    W = 0.9                                                                  # half the width of the body
    # the body: bonnet sloping to the front, boot at the back, ends rounded off
    extrude_x(car, 'yellow', [(-2.25, 0.32), (2.25, 0.32), (2.32, 0.45), (2.32, 0.85), (2.2, 0.98), (1.55, 1.0), (-1.0, 1.0), (-2.05, 0.9), (-2.3, 0.75), (-2.32, 0.45)], -W, W)
    # the cabin: windscreen, side windows and rear window (dark glass), a little narrower than the body
    extrude_x(car, 'cabin', [(-1.0, 1.0), (1.45, 1.0), (0.95, 1.5), (-0.35, 1.52)], -0.8, 0.8)
    # the roof, the pillars between the windows
    extrude_x(car, 'yellow', [(-0.38, 1.5), (0.98, 1.5), (0.95, 1.55), (-0.33, 1.57)], -0.79, 0.79)
    for x0, x1 in ((-0.81, -0.74), (0.74, 0.81)):
        car.box('yellow', x0, 0.22, 1.0, x1, 0.34, 1.51)                        # the B pillars, one on each side (2026-11-28: a slab across the car hid the road from the back seat)
    # the wheels: tyres with their hubs, half inside the body
    for x0, x1 in ((0.7, 0.95), (-0.95, -0.7)):
        for y in (-1.42, 1.42):
            extrude_x(car, 'tyre', circle(y, 0.33, 0.33), x0, x1)
            hx = (x1, x1 + 0.015) if x0 > 0 else (x0 - 0.015, x0)
            extrude_x(car, 'hub', circle(y, 0.33, 0.17, 12), *hx)
    # bumpers, grille, lights
    car.box('grille', -0.88, -2.38, 0.34, 0.88, -2.28, 0.52); car.box('grille', -0.88, 2.28, 0.34, 0.88, 2.38, 0.52)
    car.box('grille', -0.5, -2.335, 0.55, 0.5, -2.29, 0.7)
    for x in (-0.82, 0.55):
        car.box('headlight', x, -2.34, 0.6, x + 0.27, -2.27, 0.74)
        car.box('taillight', x, 2.28, 0.62, x + 0.27, 2.335, 0.82)
    # the mirrors
    for x0, x1 in ((0.88, 1.0), (-1.0, -0.88)): car.box('grille', x0, -0.92, 1.0, x1, -0.8, 1.1)
    # the chequered stripe along each side
    for side in (1, -1):
        x0, x1 = (W, W + 0.008) if side > 0 else (-W - 0.008, -W)
        for k in range(30):
            y = -1.75 + k * 0.12
            z0 = 0.7 if k % 2 == 0 else 0.76
            car.box('grille', x0, y, z0, x1, y + 0.12, z0 + 0.06)
    # the TAXI sign on the roof
    car.box('taxisign', -0.3, 0.05, 1.56, 0.3, 0.42, 1.75)
    car.glb(path)


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world', 'taxi.glb')
    build(out)
    print('wrote', os.path.normpath(out))
