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
    """The taxi: the car of furniture.py (a lofted body, a glass greenhouse, wheels, lamps) in the yellow of a cab, with its chequered stripe and its sign."""
    import furniture
    car = Mesh()
    furniture.car(car, 'yellow', extrude_x, taxi=True)
    car.glb(path)


if __name__ == '__main__':
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world', 'taxi.glb')
    build(out)
    print('wrote', os.path.normpath(out))
