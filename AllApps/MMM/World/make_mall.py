"""MMM MALL (M3373): for the moment one shop, an eyewear shop, south of the Square at (0, -26).

  python AllApps/MMM/World/make_mall.py     (mall.glb and the building Mall in world.json)

A building 12 m east-west by 9 m north-south, one room, its door in the north wall facing the Square. A counter across the room: the salesclerk stands behind it (south of it),
the customer in front of it. Axes as in make_world.py: x east, y north, z up, metres.
"""
import json, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshes import Mesh
from make_villa import wall

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world')
CX, CY = 0.0, -26.0
W, D, H = 12.0, 9.0, 3.4
COUNTER = [-2.0, -1.6, 2.0, -0.9]      # building frame
SHELF = [W / 2 - 0.9, -D / 2 + 0.4, W / 2 - 0.4, D / 2 - 0.4]


def make():
    m, solids = Mesh(), []
    x0, y0, x1, y1 = -W / 2, -D / 2, W / 2, D / 2
    m.box('floor', x0, y0, 0, x1, y1, 0.05)
    m.box('ceiling', x0 - 0.1, y0 - 0.1, H, x1 + 0.1, y1 + 0.1, H + 0.1)
    m.box('roof', x0 - 0.3, y0 - 0.3, H + 0.1, x1 + 0.3, y1 + 0.3, H + 0.22)
    window = lambda c: (c, 1.6, 0.9, 2.2, 'window')
    for a, b, openings in [((x0, y0), (x1, y0), []), ((x0, y1), (x1, y1), [(0, 1.6, 0, 2.3, 'door'), window(-3.5), window(3.5)]),
                           ((x0, y0), (x0, y1), [window(0)]), ((x1, y0), (x1, y1), [])]:
        wall(m, 'brick', a, b, H, openings, solids)
    m.box('counter', COUNTER[0], COUNTER[1], 0, COUNTER[2], COUNTER[3], 1.0)
    m.box('shelf', SHELF[0], SHELF[1], 0, SHELF[2], SHELF[3], 1.8)
    solids += [COUNTER, SHELF]
    return m, solids


if __name__ == '__main__':
    m, solids = make()
    m.glb(os.path.join(OUT, 'mall.glb'))
    path = os.path.join(OUT, 'world.json')
    raw = open(path, 'rb').read(); crlf = b'\r\n' in raw
    world = json.loads(raw.decode('utf-8'))
    building = {'id': 'Mall', 'name': 'MMM mall', 'public': True, 'model': 'world/mall.glb', 'x': CX, 'y': CY, 'yaw': 0, 'height': H, 'footprint': [-W / 2, -D / 2, W / 2, D / 2],
                'solids': [[r[0] + CX, r[1] + CY, r[2] + CX, r[3] + CY] for r in solids],
                'doors': [{'id': 'Mall-door', 'name': 'Mall door', 'from': 'MVS', 'to': 'Mall', 'x': CX, 'y': CY + D / 2, 'axis': 'y', 'width': 1.6, 'outside': 1}], 'rooms': []}
    world['buildings'] = [b for b in world['buildings'] if b.get('id') != 'Mall'] + [building]
    text = json.dumps(world, indent=1)
    open(path, 'wb').write((text.replace('\n', '\r\n') if crlf else text).encode('utf-8'))
    print('wrote mall.glb and the building Mall in world.json')
