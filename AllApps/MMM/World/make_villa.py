"""THE VILLAS OF THE MMM (2026-12-16, the user: "every person registering will be given an apartment ... an area of MMM-city to house those apartments, villas with more rooms than now").

  python AllApps/MMM/World/make_city.py      (draws the blocks of the villa district: sidewalk, lawn, lanes)
  python AllApps/MMM/World/make_villa.py     (this: villa.glb and the buildings Villa01, Villa02, ... in world.json)

Every person that registers is given one villa by the M-Instance (MInstance.AssignHome): its Rights - the building, the rooms, the doors, the seats - are that person's, as the
Chair's Apartment is the Chair's. A villa has five rooms, in a plan 20 m east-west by 12 m north-south, 3 m high (building frame, origin at its centre; all villas face south):

  Entrance hall  x -10..-6, y -6..6   the front door in its south wall; leads to the living room (north) and the dining room (south)
  Living room    x  -6..2,  y  0..6   a sofa of three seats on the north wall, an armchair facing it, a low table between
  Dining room    x  -6..2,  y -6..0   a round table with four chairs
  Studio         x   2..10, y  0..6   entered from the living room; the desk with the owner's chair behind it, two chairs in front of it, shelves
  Guest room     x   2..10, y -6..0   entered from the studio; two armchairs and a low table (where the owner's A-Users wait)

Ids: Villa<NN>, Villa<NN>-Hall / -Living / -Dining / -Studio / -Guest, doors Villa<NN>-FrontDoor / -LivingDoor / -DiningDoor / -StudioDoor / -GuestDoor, seats <room>-S<n>.
The district: three blocks north of the campus, in rows of lots 22 m wide, three rows to a block, each row facing south onto the street or a lane (make_city.py).
Axes as in make_world.py: x east, y north, z up, metres; glTF is Y-up.
"""
import json, math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshes import Mesh
import furniture as F

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world')
WALL, FLOOR = 0.2, 0.1
W, D, H = 20.0, 12.0, 3.0
DOOR_W = 1.2
LOT = 22.0                         # the width of a lot: a villa and 2 m of garden between neighbours
WALK = 3.0                         # the sidewalk of a block (make_city.py)

# THE DISTRICT: blocks of the grid (make_city.py: the avenues XS, the streets YS), in the order the villas are given out - the nearest to the Square first
BLOCKS = [(-66.0, 66.0, 66.0, 146.0), (66.0, 66.0, 146.0, 146.0), (-146.0, 66.0, -66.0, 146.0)]
HALF = 3.5
ROW_PITCH = 25.0                   # a row: 4 m front garden, the villa 12 m, 3 m behind, then the lane (6 m) - or the next row's front garden
FIRST_ROW, LANE_W = 4.0, 6.0


def lots(block):
    """The centres of the villas of one block, row by row from the south, each row from the west: [(cx, cy, row), ...] and the lanes [(y0, y1), ...] (lx0, lx1 = the lawn)."""
    bx0, by0, bx1, by1 = block
    x0, y0, x1, y1 = bx0 + HALF, by0 + HALF, bx1 - HALF, by1 - HALF
    lx0, ly0, lx1, ly1 = x0 + WALK, y0 + WALK, x1 - WALK, y1 - WALK
    n = int((lx1 - lx0) // LOT); margin = ((lx1 - lx0) - n * LOT) / 2
    out, lanes = [], []
    for row in range(3):
        south = ly0 + FIRST_ROW + row * (D + 3.0 + LANE_W + FIRST_ROW)             # the south wall of the villas of this row
        if south + D > ly1 + 1e-6: break
        for k in range(n): out.append((lx0 + margin + LOT / 2 + k * LOT, south + D / 2, row))
        lanes.append((south + D + 3.0, south + D + 3.0 + LANE_W))
    rows = len({r for _, _, r in out})
    return out, lanes[:max(0, rows - 1)]                                          # a lane lies between two rows


def all_lots():
    """Every lot of the district, in the order the villas are given out: [(number, cx, cy), ...]."""
    result, number = [], 0
    for b in BLOCKS:
        centres, _ = lots(b)
        for cx, cy, _row in centres:
            number += 1; result.append((number, cx, cy))
    return result


def wall(mesh, mat, a, b, h, openings, solids, thick=WALL):
    """As make_apartment.wall: a wall from a to b (axis-aligned) with door and window openings; the rectangles that stop a walker go to solids."""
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


# THE ROOMS (building frame) and their seats (room frame: relative to the centre of the room; yaw 0 north, 90 west, 180 south, 270 east)
ROOMS = [
    dict(key='Hall', name='Entrance hall', x0=-10.0, x1=-6.0, y0=-6.0, y1=6.0, kind='hall', seats=[]),
    dict(key='Living', name='Living room', x0=-6.0, x1=2.0, y0=0.0, y1=6.0, kind='living', seats=[('S1', -1.2, 1.75, 180), ('S2', 0.0, 1.75, 180), ('S3', 1.2, 1.75, 180), ('S4', 0.0, -1.8, 0)]),
    dict(key='Dining', name='Dining room', x0=-6.0, x1=2.0, y0=-6.0, y1=0.0, kind='dining', seats=[('S1', 0.0, 1.5, 180), ('S2', 0.0, -1.5, 0), ('S3', 1.5, 0.0, 90), ('S4', -1.5, 0.0, 270)]),
    dict(key='Studio', name='Studio', x0=2.0, x1=10.0, y0=0.0, y1=6.0, kind='studio', seats=[('S1', 1.4, 0.0, 90), ('S2', -0.6, 0.7, 270), ('S3', -0.6, -0.7, 270)]),
    dict(key='Guest', name='Guest room', x0=2.0, x1=10.0, y0=-6.0, y1=0.0, kind='guest', seats=[('S1', -1.0, 0.0, 270), ('S2', 1.0, 0.0, 90)]),
]
# THE DOORS (building frame): a = the place it is entered from, b = the room it leads to; axis = the axis the door's wall runs ALONG is the other one, as in make_apartment
DOORS = [
    dict(key='FrontDoor', name='front door', a='MVS', b='Hall', x=-8.0, y=-6.0, axis='y', outside=-1),
    dict(key='LivingDoor', name='living room door', a='Hall', b='Living', x=-6.0, y=3.0, axis='x', outside=-1),
    dict(key='DiningDoor', name='dining room door', a='Hall', b='Dining', x=-6.0, y=-3.0, axis='x', outside=-1),
    dict(key='StudioDoor', name='studio door', a='Living', b='Studio', x=2.0, y=3.0, axis='x', outside=-1),
    dict(key='GuestDoor', name='guest room door', a='Studio', b='Guest', x=6.0, y=0.0, axis='y', outside=1),
]


def make():
    m, solids = Mesh(), []
    x0, y0, x1, y1 = -W / 2, -D / 2, W / 2, D / 2
    m.box('floor', x0, y0, 0, x1, y1, FLOOR * 0.5)
    m.box('ceiling', x0 - 0.1, y0 - 0.1, H, x1 + 0.1, y1 + 0.1, H + FLOOR)
    m.box('roof', x0 - 0.3, y0 - 0.3, H + FLOOR, x1 + 0.3, y1 + 0.3, H + FLOOR + 0.12)
    door = lambda c: (c, DOOR_W, 0, 2.2, 'door')
    window = lambda c: (c, 1.6, 0.9, 2.2, 'window')
    wall(m, 'brick', (x0, y0), (x1, y0), H, [door(-8.0), window(-2.0), window(6.0)], solids)             # south: the front door, the windows of the dining room and the guest room
    wall(m, 'brick', (x0, y1), (x1, y1), H, [window(-5.0), window(9.0)], solids)                        # north: the living room and the studio
    wall(m, 'brick', (x0, y0), (x0, y1), H, [], solids)                                                  # west
    wall(m, 'brick', (x1, y0), (x1, y1), H, [window(3.0), window(-3.0)], solids)                         # east
    wall(m, 'wall', (-6.0, y0), (-6.0, y1), H, [door(3.0), door(-3.0)], solids)                          # hall | living room, dining room
    wall(m, 'wall', (2.0, y0), (2.0, y1), H, [door(3.0)], solids)                                        # living room | studio, dining room | guest room
    wall(m, 'wall', (-6.0, 0.0), (10.0, 0.0), H, [door(6.0)], solids)                                    # north rooms | south rooms; the door is the studio's to the guest room
    # the entrance hall: a chest of drawers with a picture over it, a coat stand
    F.chest(m, -9.8, 3.6, -9.4, 4.8, 0.9); F.coat_stand(m, -9.0, 5.0); F.picture(m, -9.9, 4.2, 1.3, 0.8, 0.6, axis='x', facing=1)
    # the living room: the sofa (three seats) on the north wall, the armchair facing it, the low table, a carpet, a lamp, a plant
    m.box('carpet', -4.6, 0.8, FLOOR * 0.5, 0.6, 5.0, FLOOR * 0.5 + 0.01)
    F.sofa(m, -3.9, -0.1, 4.35, 5.75)
    F.chair(m, -2.0, 1.2, 0, arms=True)
    F.table(m, -2.8, 2.6, -1.2, 3.4, 0.42)
    F.floor_lamp(m, -5.4, 5.4); F.plant(m, 1.4, 0.7); F.picture(m, -2.0, 5.75, 1.35, 1.4, 0.9, axis='y', facing=-1)
    # the dining room: a round table, four chairs round it, a plant
    F.round_table(m, -2.0, -3.0, 1.0)
    for dx, dy, yaw in ((0, 1.5, 180), (0, -1.5, 0), (1.5, 0, 90), (-1.5, 0, 270)): F.chair(m, -2.0 + dx, -3.0 + dy, yaw)
    F.plant(m, -5.3, -5.2); F.picture(m, -2.0, -5.75, 1.35, 1.4, 0.9, axis='y', facing=1)
    # the studio: the desk in the room, the owner's chair behind it looking west into the room, two chairs in front of it, shelves on the north wall
    sx, sy = 6.0, 3.0
    F.desk(m, sx + 0.6, sy); F.office_chair(m, sx + 1.4, sy, 90); F.chair(m, sx - 0.6, sy + 0.7, 270); F.chair(m, sx - 0.6, sy - 0.7, 270)
    F.shelves(m, sx - 1.8, sx + 1.0, 5.4, 5.8, 2.0)
    # the guest room: two armchairs facing each other and a low table between them, a plant
    F.chair(m, 5.0, -3.0, 270, arms=True); F.chair(m, 7.0, -3.0, 90, arms=True); F.table(m, 5.7, -3.3, 6.3, -2.7, 0.42); F.plant(m, 9.2, -5.2)
    return m, solids


def building(number, cx, cy, solids, acoustics):
    """The building Villa<NN> of world.json at (cx, cy): the template of the plan, its ids with the villa's number."""
    vid = f'Villa{number:02d}'
    rooms = []
    for r in ROOMS:
        rx, ry = (r['x0'] + r['x1']) / 2, (r['y0'] + r['y1']) / 2
        d = next(d for d in DOORS if d['b'] == r['key'])
        j = {'id': f"{vid}-{r['key']}", 'name': r['name'], 'x': rx, 'y': ry, 'footprint': [r['x0'] - rx, r['y0'] - ry, r['x1'] - rx, r['y1'] - ry], 'height': H, 'kind': r['kind'], 'acoustics': acoustics,
             'door': {'id': f"{vid}-{d['key']}", 'name': d['name'], 'from': 'MVS' if d['a'] == 'MVS' else f"{vid}-{d['a']}", 'to': f"{vid}-{d['b']}",
                      'x': cx + d['x'], 'y': cy + d['y'], 'axis': d['axis'], 'width': DOOR_W, 'outside': d['outside']}}
        if r['seats']: j['seats'] = [{'id': f"{vid}-{r['key']}-{s}", 'x': sx, 'y': sy, 'yaw': yaw} for (s, sx, sy, yaw) in r['seats']]
        for q in j.get('seats', []):
            if r['key'] == 'Studio' and q['id'].endswith('-S1'): q['own'] = True              # the chair behind the desk is the owner's own: an A-User never sits on it
        rooms.append(j)
    return {'id': vid, 'name': f'Villa {number:02d}', 'home': True, 'model': 'world/villa.glb', 'x': cx, 'y': cy, 'yaw': 0, 'height': H, 'footprint': [-W / 2, -D / 2, W / 2, D / 2],
            'solids': [[s[0] + cx, s[1] + cy, s[2] + cx, s[3] + cy] for s in solids], 'doors': [], 'rooms': rooms}


def main():
    os.makedirs(OUT, exist_ok=True)
    m, solids = make()
    m.glb(os.path.join(OUT, 'villa.glb'))
    path = os.path.join(OUT, 'world.json')
    raw = open(path, 'rb').read(); crlf = b'\r\n' in raw
    world = json.loads(raw.decode('utf-8'))
    acoustics = {'Header': 'CAE-ACP-V1.0', 'AcousticProfileID': 'Acoustics-Villa',
                 'Reflectivity': [{'EarlyReflectionTime': 0.010, 'LateReflectionTime': 0.07}],
                 'Reverberation': [{'RT60': {'Header': 'OSD-PLT-V1.5', 'PlotID': 'RT60-Villa', 'Plot': {'2D': [[125, 0.6], [250, 0.55], [500, 0.5], [1000, 0.45], [2000, 0.4], [4000, 0.35]]}}, 'EDT': 0.3}],
                 'Diffusion': 0.5, 'Absorption': 0.35}
    villas = [building(n, cx, cy, solids, acoustics) for n, cx, cy in all_lots()]
    world['buildings'] = [b for b in world['buildings'] if not str(b.get('id', '')).startswith('Villa')] + villas
    text = json.dumps(world, indent=1)
    open(path, 'wb').write((text.replace('\n', '\r\n') if crlf else text).encode('utf-8'))
    print('wrote villa.glb and', len(villas), 'villas in world.json:', [r['id'] for r in villas[0]['rooms']], sum(len(r.get('seats', [])) for r in villas[0]['rooms']), 'seats each')


if __name__ == '__main__':
    main()
