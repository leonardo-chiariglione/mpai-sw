"""THE APARTMENT OF "MY MMM LIFE" (2026-12-01): a building of the MMM with three rooms - an entrance hall with the front door, a living room, a studio - where the Manager's
Persona sits at its desk and its A-Users (Anna, Leo, ...) are put by the Manager.

  python AllApps/MMM/World/make_apartment.py

Writes AllApps/MMM/Viewer/world/apartment.glb and adds the building "Apartment" to AllApps/MMM/Viewer/world/world.json (or replaces it), leaving the rest of the world as it is
(make_world.py writes the Square and the MPAI building, the Library and the Cafe; make_city.py the city). Axes as in make_world.py: x east, y north, z up, metres; glTF is Y-up.

The plan, in the building's frame (origin at its centre), 14 m east-west by 10 m north-south, 3 m high:
  Entrance hall  x -7..-3   the front door in its south wall (from the street)
  Living room    x -3..3    entered from the hall; a sofa of three seats on the north wall, an armchair facing it, a low table between
  Studio         x  3..7    entered from the living room; the desk with the Manager's chair behind it looking into the room, two chairs in front of it, shelves
Seats are Locations of their room (id <room>-S<n>): a Persona at a seat is drawn seated (the viewer, as for the meeting room).
"""
import json, math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshes import Mesh

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world')
WALL, FLOOR = 0.2, 0.1
AT = (-30.0, 30.0)                 # the centre of the apartment in the world: north-west of the Square, between the Library and the Cafe (free ground)
W, D, H = 14.0, 10.0, 3.0
DOOR_W = 1.2


def wall(mesh, mat, a, b, h, openings, solids, thick=WALL):
    """As make_world.wall: a wall from a to b (axis-aligned) with door and window openings; the rectangles that stop a walker go to solids."""
    (x0, y0), (x1, y1) = a, b
    horizontal = abs(y1 - y0) < 1e-9
    lo, hi = (min(x0, x1), max(x0, x1)) if horizontal else (min(y0, y1), max(y0, y1))
    def piece(u0, u1, z0, z1):
        if u1 - u0 <= 1e-6: return
        if horizontal: mesh.box(mat, u0, y0 - thick / 2, z0, u1, y0 + thick / 2, z1)
        else: mesh.box(mat, x0 - thick / 2, u0, z0, x0 + thick / 2, u1, z1)
    def stop(u0, u1):
        if u1 - u0 <= 1e-6: return
        solids.append([u0, y0 - thick / 2, u1, y0 + thick / 2] if horizontal else [x0 - thick / 2, u0, x0 + thick / 2, u1])
    cur = lo
    for c, w, sill, head, kind in sorted(openings):
        o0, o1 = c - w / 2, c + w / 2
        piece(cur, o0, 0, h); stop(cur, o0)
        if sill > 0: piece(o0, o1, 0, sill)
        piece(o0, o1, head, h)
        if kind == 'window':
            stop(o0, o1)
            if horizontal: mesh.box('glass', o0, y0 - 0.02, sill, o1, y0 + 0.02, head)
            else: mesh.box('glass', x0 - 0.02, o0, sill, x0 + 0.02, o1, head)
        cur = o1
    piece(cur, hi, 0, h); stop(cur, hi)


import furniture as F


def chair(m, cx, cy, yaw_deg, mat='chair'):
    """As make_world.chair: the back behind the Persona seated at (cx, cy) looking the way yaw says (0 north, positive west), the seat and the leg."""
    r = math.radians(yaw_deg)
    dx, dy = -math.sin(r), math.cos(r)
    px, py = cx - dx * 0.42, cy - dy * 0.42
    ux, uy = -dy, dx
    m.prism(mat, [(px + ux * a + dx * b, py + uy * a + dy * b) for a, b in ((-0.25, -0.04), (0.25, -0.04), (0.25, 0.04), (-0.25, 0.04))], 0.0, 1.0)
    sx, sy = cx - dx * 0.08, cy - dy * 0.08
    m.prism(mat, [(sx + ux * a + dx * b, sy + uy * a + dy * b) for a, b in ((-0.25, -0.25), (0.25, -0.25), (0.25, 0.25), (-0.25, 0.25))], 0.40, 0.45)
    m.prism(mat, [(cx - dx * 0.1 + ux * a + dx * b, cy - dy * 0.1 + uy * a + dy * b) for a, b in ((-0.04, -0.04), (0.04, -0.04), (0.04, 0.04), (-0.04, 0.04))], 0.0, 0.40)


# THE ROOMS (building frame) and their seats (room frame: relative to the centre of the room; yaw 0 north, 90 west, 180 south, 270 east)
ROOMS = [
    dict(id='Apt-Hall', name='Entrance hall', x0=-7.0, x1=-3.0, kind='hall', seats=[]),
    dict(id='Apt-Living', name='Living room', x0=-3.0, x1=3.0, kind='living', seats=[('S1', -1.2, 3.75, 180), ('S2', 0.0, 3.75, 180), ('S3', 1.2, 3.75, 180), ('S4', 0.0, -2.2, 0)]),
    dict(id='Apt-Studio', name='Studio', x0=3.0, x1=7.0, kind='studio', seats=[('S1', 1.4, 0.0, 90), ('S2', -0.6, 0.7, 270), ('S3', -0.6, -0.7, 270)]),
]
for r in ROOMS: r.update(y0=-D / 2, y1=D / 2)
# THE DOORS: the front door from the street into the hall; hall -> living room; living room -> studio. (centre in the building frame, the wall it is in)
DOORS = [
    dict(id='Apt-FrontDoor', name='front door', a='MVS', b='Apt-Hall', x=-5.0, y=-D / 2, axis='y', outside=-1),
    dict(id='Apt-LivingDoor', name='living room door', a='Apt-Hall', b='Apt-Living', x=-3.0, y=-2.0, axis='x', outside=-1),
    dict(id='Apt-StudioDoor', name='studio door', a='Apt-Living', b='Apt-Studio', x=3.0, y=2.0, axis='x', outside=-1),
]


def make():
    m, solids = Mesh(), []
    x0, y0, x1, y1 = -W / 2, -D / 2, W / 2, D / 2
    m.box('floor', x0, y0, 0, x1, y1, FLOOR * 0.5)
    m.box('ceiling', x0 - 0.1, y0 - 0.1, H, x1 + 0.1, y1 + 0.1, H + FLOOR)
    m.box('roof', x0 - 0.3, y0 - 0.3, H + FLOOR, x1 + 0.3, y1 + 0.3, H + FLOOR + 0.12)
    door = lambda c: (c, DOOR_W, 0, 2.2, 'door')
    window = lambda c: (c, 1.6, 0.9, 2.2, 'window')
    wall(m, 'brick', (x0, y0), (x1, y0), H, [door(-5.0), window(0.0), window(5.0)], solids)          # south: the front door, the windows of the living room and the studio
    wall(m, 'brick', (x0, y1), (x1, y1), H, [window(-5.0), window(5.0)], solids)                    # north
    wall(m, 'brick', (x0, y0), (x0, y1), H, [window(1.5)], solids)                                  # west
    wall(m, 'brick', (x1, y0), (x1, y1), H, [window(-2.5)], solids)                                 # east
    wall(m, 'wall', (-3.0, y0), (-3.0, y1), H, [door(-2.0)], solids)                                # hall | living room
    wall(m, 'wall', (3.0, y0), (3.0, y1), H, [door(2.0)], solids)                                   # living room | studio
    # the furniture has rounded forms (furniture.py, 2026-12-09); the seats are where they were, so the Personae sit as before
    # the entrance hall: a coat stand, a chest of drawers with a picture over it
    F.chest(m, -6.8, 3.6, -6.4, 4.8, 0.9)
    F.coat_stand(m, -4.0, 4.4)
    F.picture(m, -6.4, 4.2, 1.3, 0.8, 0.6, axis='x', facing=1)
    # the living room: the sofa (three seats) on the north wall, the armchair facing it, the low table, a carpet, a lamp, a plant
    m.box('carpet', -2.2, -3.0, FLOOR * 0.5, 2.2, 3.0, FLOOR * 0.5 + 0.01)
    F.sofa(m, -1.9, 1.9, 3.35, 4.75)
    F.chair(m, 0.0, -2.2, 0, arms=True)                           # the armchair, looking north at the sofa
    F.table(m, -0.8, 0.5, 0.8, 1.4, 0.42)                         # the low table
    F.books(m, -0.35, 0.3, 0.7, 0.42, 0.3, 11, 0.06); m.box('book3', 0.4, 0.8, 0.42, 0.7, 1.1, 0.46)
    F.floor_lamp(m, -2.7, 4.4)
    F.plant(m, 2.6, -4.3)
    F.picture(m, 0.0, 4.75, 1.35, 1.4, 0.9, axis='y', facing=-1)
    # the studio (2026-12-01, the user: "I should see what is around me, chairs where I can see Anna seated"): the desk in the room, the Manager's chair behind it looking
    # west into the room, two chairs in front of the desk looking at the Manager; shelves on the north wall
    sx, sy = 5.0, 0.0                                             # the centre of the studio
    F.desk(m, sx + 0.6, sy)
    # no screen on the desk: close to the Manager's eyes it hid the room (2026-12-01)
    F.office_chair(m, sx + 1.4, sy, 90)
    F.chair(m, sx - 0.6, sy + 0.7, 270)
    F.chair(m, sx - 0.6, sy - 0.7, 270)
    F.shelves(m, sx - 1.8, sx + 1.0, sy + 4.4, sy + 4.8, 2.0)
    return m, solids


def main():
    os.makedirs(OUT, exist_ok=True)
    m, solids = make()
    m.glb(os.path.join(OUT, 'apartment.glb'))
    path = os.path.join(OUT, 'world.json')
    world = json.load(open(path, encoding='utf-8'))
    acoustics = {'Header': 'CAE-ACP-V1.0', 'AcousticProfileID': 'Acoustics-Apartment',
                 'Reflectivity': [{'EarlyReflectionTime': 0.010, 'LateReflectionTime': 0.07}],
                 'Reverberation': [{'RT60': {'Header': 'OSD-PLT-V1.5', 'PlotID': 'RT60-Apartment', 'Plot': {'2D': [[125, 0.6], [250, 0.55], [500, 0.5], [1000, 0.45], [2000, 0.4], [4000, 0.35]]}}, 'EDT': 0.3}],
                 'Diffusion': 0.5, 'Absorption': 0.35}
    rooms = []
    for r in ROOMS:
        cx, cy = (r['x0'] + r['x1']) / 2, (r['y0'] + r['y1']) / 2
        d = next(d for d in DOORS if d['b'] == r['id'])
        j = {'id': r['id'], 'name': r['name'], 'x': cx, 'y': cy, 'footprint': [r['x0'] - cx, r['y0'] - cy, r['x1'] - cx, r['y1'] - cy], 'height': H, 'kind': r['kind'], 'acoustics': acoustics,
             'door': {'id': d['id'], 'name': d['name'], 'from': d['a'], 'to': d['b'], 'x': AT[0] + d['x'], 'y': AT[1] + d['y'], 'axis': d['axis'], 'width': DOOR_W, 'outside': d['outside']}}
        if r['seats']: j['seats'] = [{'id': f"{r['id']}-{s}", 'x': sx, 'y': sy, 'yaw': yaw} for (s, sx, sy, yaw) in r['seats']]
        # the chair behind the desk is the person's own: an A-User never sits on it
        for q in j.get('seats', []):
            if q['id'] == 'Apt-Studio-S1': q['own'] = True
        rooms.append(j)
    building = {'id': 'Apartment', 'name': 'Apartment', 'home': True, 'model': 'world/apartment.glb', 'x': AT[0], 'y': AT[1], 'yaw': 0, 'height': H,
                'footprint': [-W / 2, -D / 2, W / 2, D / 2], 'solids': [[s[0] + AT[0], s[1] + AT[1], s[2] + AT[0], s[3] + AT[1]] for s in solids],
                'doors': [], 'rooms': rooms}
    world['buildings'] = [b for b in world['buildings'] if b.get('id') != 'Apartment'] + [building]
    json.dump(world, open(path, 'w', encoding='utf-8'), indent=1)
    print('wrote apartment.glb and the Apartment in world.json:', [r['id'] for r in rooms], sum(len(r.get('seats', [])) for r in rooms), 'seats')


if __name__ == '__main__':
    main()
