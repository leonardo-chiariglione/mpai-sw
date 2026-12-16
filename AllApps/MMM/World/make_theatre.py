"""THE THEATRE OF THE MMM (2026-12-16, the user: "design and build a theatre in MMM city"; the venue of the MMM show).

  python AllApps/MMM/World/make_theatre.py     (theatre.glb and the building Theatre in world.json)

A building 30 m east-west by 30 m north-south, 9 m high (building frame, origin at its centre; it faces north, onto the Square), in the south-west of the campus, at (-40, -42). Four rooms:

  Foyer          x -15..15, y  9..15   public: the main door in the north wall, the box office, benches, posters
  Auditorium     x -15..15, y -6..9    public: 96 seats in 6 rows of two blocks of 8, a centre aisle, all looking south at the stage; the seats of a public room are public
  Stage          x -11..11, y -15..-6  NOT public: its Rights are the performers' (the show's Process gives them); the steps in the middle of its front edge are the way up
  Backstage      x -15..-11, y -15..-6 NOT public: the dressing room, entered from the stage (the east wing, x 11..15, is the prop store, closed)

The stage floor is level with the rest (a Persona has no height in the world yet); the stage is shown by its wood, its front edge, the proscenium and the curtains.
Ids: Theatre, Theatre-Foyer / -Auditorium / -Stage / -Backstage, doors Theatre-MainDoor / -AuditoriumDoor / -StageSteps / -BackstageDoor, seats Theatre-Auditorium-S1 .. S96 (row by row from the
front, each row from the west). Axes as in make_world.py: x east, y north, z up, metres; yaw 0 north, 90 west, 180 south, 270 east.
"""
import json, math, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshes import Mesh
import furniture as F
from make_villa import wall

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Viewer', 'world')
CX, CY = -40.0, -42.0               # the centre of the building in the world: the south-west of the campus, its front door facing the Square
W, D, H = 30.0, 30.0, 9.0
FLOOR = 0.1
ROW_Y = [6.5, 5.4, 4.3, 3.2, 2.1, 1.0]         # the rows, front (south) to back, in the building frame; the Persona sits at the seat, looking south
BLOCKS = [[-8.6 + 0.85 * k for k in range(8)], [1.8 + 0.85 * k for k in range(8)]]   # the seats of the west and the east block of a row, x in the building frame (a centre aisle 3.8 m wide)

ROOMS = [
    dict(key='Foyer', name='Theatre foyer', x0=-15.0, x1=15.0, y0=9.0, y1=15.0, kind='foyer', public=True, height=4.5),
    dict(key='Auditorium', name='Theatre auditorium', x0=-15.0, x1=15.0, y0=-6.0, y1=9.0, kind='auditorium', public=True, height=H),
    dict(key='Stage', name='Theatre stage', x0=-11.0, x1=11.0, y0=-15.0, y1=-6.0, kind='stage', public=False, height=H),
    dict(key='Backstage', name='Backstage', x0=-15.0, x1=-11.0, y0=-15.0, y1=-6.0, kind='backstage', public=False, height=4.0),
]
DOORS = [
    dict(key='MainDoor', name='Theatre, main door', a='MVS', b='Foyer', x=0.0, y=15.0, axis='y', width=2.4, outside=1),
    dict(key='AuditoriumDoor', name='auditorium door', a='Foyer', b='Auditorium', x=0.0, y=9.0, axis='y', width=2.4, outside=1),
    dict(key='StageSteps', name='stage steps', a='Auditorium', b='Stage', x=0.0, y=-6.0, axis='y', width=3.0, outside=1),
    dict(key='BackstageDoor', name='backstage door', a='Stage', b='Backstage', x=-11.0, y=-10.5, axis='x', width=1.4, outside=1),
]


def seats():
    """The seats of the auditorium in the building frame: [(number, x, y), ...], row by row from the front."""
    out, n = [], 0
    for y in ROW_Y:
        for block in BLOCKS:
            for x in block:
                n += 1; out.append((n, x, y))
    return out


def make():
    m, solids = Mesh(), []
    x0, y0, x1, y1 = -W / 2, -D / 2, W / 2, D / 2
    m.box('floor', x0, y0, 0, x1, y1, FLOOR * 0.5)
    m.box('carpet', -1.9, -6.0, FLOOR * 0.5, 1.9, 9.0, FLOOR * 0.5 + 0.01)                              # the centre aisle
    m.box('carpet', x0, 9.0, FLOOR * 0.5, x1, y1, FLOOR * 0.5 + 0.01)                                    # the foyer
    m.box('stagewood', -11.0, -15.0, FLOOR * 0.5, 11.0, -6.0, FLOOR * 0.5 + 0.02)                      # the stage floor
    m.box('ceiling', x0 - 0.1, y0 - 0.1, H, x1 + 0.1, y1 + 0.1, H + FLOOR)
    m.box('roof', x0 - 0.4, y0 - 0.4, H + FLOOR, x1 + 0.4, y1 + 0.4, H + FLOOR + 0.2)
    m.box('ceiling', x0, 9.0, 4.5, x1, y1, 4.5 + FLOOR)                                                    # the lower ceiling of the foyer
    door = lambda c, w: (c, w, 0, 2.6, 'door')
    window = lambda c: (c, 1.8, 1.0, 3.4, 'window')
    wall(m, 'brick', (x0, y1), (x1, y1), H, [window(-11.0), window(-7.0), door(0.0, 2.4), window(7.0), window(11.0)], solids, thick=0.3)     # north: the main door
    wall(m, 'brick', (x0, y0), (x1, y0), H, [], solids, thick=0.3)                                         # south: the back of the stage
    wall(m, 'brick', (x0, y0), (x0, y1), H, [window(12.0)], solids, thick=0.3)                              # west
    wall(m, 'brick', (x1, y0), (x1, y1), H, [window(12.0)], solids, thick=0.3)                              # east
    wall(m, 'wall', (x0, 9.0), (x1, 9.0), H, [door(0.0, 2.4)], solids)                                     # foyer | auditorium
    # the front of the stage: a low wooden edge with the steps in the middle, and the proscenium over it
    for a, b in ((-11.0, -1.5), (1.5, 11.0)):
        m.box('stagewood', a, -6.15, FLOOR * 0.5, b, -5.95, 1.0); solids.append([a, -6.15, b, -5.95])
    m.box('curtain', -11.0, -6.05, 6.0, 11.0, -5.85, H - 0.4)                                             # the valance over the opening
    m.box('gold', -11.2, -6.1, 5.85, 11.2, -5.8, 6.0); m.box('gold', -11.2, -6.1, H - 0.45, 11.2, -5.8, H - 0.3)
    wall(m, 'wall', (x0, -6.0), (-11.0, -6.0), H, [], solids); wall(m, 'wall', (11.0, -6.0), (x1, -6.0), H, [], solids)   # the proscenium's sides
    # the curtains of the stage: the back one, and a drape each side of the opening
    m.box('curtain', -10.8, -14.7, FLOOR * 0.5, 10.8, -14.6, 8.0)
    for a, b in ((-11.0, -8.6), (8.6, 11.0)): m.box('curtain', a, -6.6, FLOOR * 0.5, b, -6.3, 8.0)
    # the wings: the dressing room on the west (its door in the wall x=-11), the prop store on the east (closed)
    wall(m, 'wall', (-11.0, -15.0), (-11.0, -6.0), H, [(-10.5, 1.4, 0, 2.2, 'door')], solids)
    wall(m, 'wall', (11.0, -15.0), (11.0, -6.0), H, [], solids)
    F.table(m, -14.5, -14.4, -12.0, -13.4, 0.9); F.chair(m, -13.2, -12.5, 90); F.plant(m, -12.0, -7.2)       # the dressing room: a dressing table, a chair
    # THE OUTSIDE: the stage house (the fly tower) over the stage, a cornice and pilasters on the front, a marquee over the main door
    m.box('brick', x0, -D / 2, H + FLOOR, x1, -6.0, 14.0); m.box('roof', x0 - 0.4, -D / 2 - 0.4, 14.0, x1 + 0.4, -5.6, 14.2)
    m.box('gold', x0 - 0.2, y1 - 0.15, 8.4, x1 + 0.2, y1 + 0.35, 8.9)                                      # the cornice, the whole front
    for k in range(-2, 3):
        if k: m.box('wall', k * 6.0 - 0.4, y1, 0, k * 6.0 + 0.4, y1 + 0.35, 8.4)                          # the pilasters between the windows and the door
    m.box('curtain', -4.0, y1, 3.4, 4.0, y1 + 3.0, 3.7); m.box('gold', -4.1, y1 + 2.9, 3.35, 4.1, y1 + 3.1, 3.8)    # the marquee, red with a gold edge
    for px in (-3.8, 3.8): m.box('gold', px - 0.1, y1 + 2.8, 0, px + 0.1, y1 + 3.0, 3.4)
    for k in range(-7, 8): m.box('gold', k * 0.5 - 0.06, y1 + 3.1, 3.5, k * 0.5 + 0.06, y1 + 3.2, 3.62)  # the marquee bulbs
    # the footlights and the spots over the audience
    for k in range(-4, 5): m.box('gold', k * 2.2 - 0.12, -5.6, 0.0, k * 2.2 + 0.12, -5.35, 0.18)
    for k in range(-3, 4): F.cyl(m, 'trim', k * 3.6, 3.0, 7.4, 8.4, 0.18, 12)
    # the seats: velvet, in rows, looking south at the stage
    for _n, x, y in seats(): F.chair(m, x, y, 180, mat='velvet')
    # the foyer: the box office, two benches, plants, posters
    m.box('counter', 6.0, 13.4, FLOOR * 0.5, 12.0, 14.6, 1.1); m.box('trim', 6.0, 13.3, 1.1, 12.0, 14.7, 1.16)
    F.sofa(m, -11.5, -5.5, 11.0, 12.0); F.sofa(m, 5.5, 11.5, 10.0, 11.0)
    for px in (-13.5, 13.5): F.plant(m, px, 10.0)
    for k, px in enumerate((-12.0, -8.0, -4.0, 4.0)): F.picture(m, px, 14.7, 1.8, 1.4, 2.0, axis='y', facing=-1)
    return m, solids


def building(solids, acoustics):
    """The building Theatre of world.json: the plan above, its ids."""
    rooms = []
    for r in ROOMS:
        rx, ry = (r['x0'] + r['x1']) / 2, (r['y0'] + r['y1']) / 2
        d = next(d for d in DOORS if d['b'] == r['key'])
        j = {'id': f"Theatre-{r['key']}", 'name': r['name'], 'x': rx, 'y': ry, 'footprint': [r['x0'] - rx, r['y0'] - ry, r['x1'] - rx, r['y1'] - ry], 'height': r['height'], 'kind': r['kind'], 'acoustics': acoustics[r['key']],
             'door': {'id': f"Theatre-{d['key']}", 'name': d['name'], 'from': 'MVS' if d['a'] == 'MVS' else f"Theatre-{d['a']}", 'to': f"Theatre-{r['key']}",
                      'x': CX + d['x'], 'y': CY + d['y'], 'axis': d['axis'], 'width': d['width'], 'outside': d['outside']}}
        if r['public']: j['public'] = True
        if r['key'] == 'Auditorium':
            j['seats'] = [{'id': f'Theatre-Auditorium-S{n}', 'x': round(sx - rx, 3), 'y': round(sy - ry, 3), 'yaw': 180} for n, sx, sy in seats()]
        rooms.append(j)
    return {'id': 'Theatre', 'name': 'Theatre', 'model': 'world/theatre.glb', 'x': CX, 'y': CY, 'yaw': 0, 'height': 14.0, 'footprint': [-W / 2, -D / 2, W / 2, D / 2],
            'sign': {'image': 'world/theatre-sign.png', 'x': CX, 'y': CY + D / 2 + 0.4, 'z': 5.0, 'width': 9.0, 'height': 1.4, 'facing': 'north'},
            'solids': [[round(s[0] + CX, 3), round(s[1] + CY, 3), round(s[2] + CX, 3), round(s[3] + CY, 3)] for s in solids], 'doors': [], 'rooms': rooms}


def sign_png(path):
    """The name over the main door: gold letters on a dark red board (the viewer shows it facing north)."""
    from PIL import Image, ImageDraw, ImageFont
    img = Image.new('RGB', (1800, 280), (74, 10, 18)); d = ImageDraw.Draw(img)
    d.rectangle([10, 10, 1789, 269], outline=(200, 158, 56), width=10)
    font = next((ImageFont.truetype(f, 190) for f in ('C:/Windows/Fonts/georgiab.ttf', 'C:/Windows/Fonts/timesbd.ttf', 'C:/Windows/Fonts/arialbd.ttf') if os.path.exists(f)), ImageFont.load_default())
    text = 'THEATRE'; box = d.textbbox((0, 0), text, font=font)
    d.text(((1800 - (box[2] - box[0])) / 2 - box[0], (280 - (box[3] - box[1])) / 2 - box[1]), text, font=font, fill=(232, 190, 80))
    img.save(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    sign_png(os.path.join(OUT, 'theatre-sign.png'))
    m, solids = make()
    m.glb(os.path.join(OUT, 'theatre.glb'))
    path = os.path.join(OUT, 'world.json')
    raw = open(path, 'rb').read(); crlf = b'\r\n' in raw
    world = json.loads(raw.decode('utf-8'))
    def profile(name, rt, early, late, diffusion, absorption):
        return {'Header': 'CAE-ACP-V1.0', 'AcousticProfileID': f'Acoustics-Theatre-{name}', 'Reflectivity': [{'EarlyReflectionTime': early, 'LateReflectionTime': late}],
                'Reverberation': [{'RT60': {'Header': 'OSD-PLT-V1.5', 'PlotID': f'RT60-Theatre-{name}', 'Plot': {'2D': [[125, rt * 1.2], [250, rt * 1.1], [500, rt], [1000, rt * 0.9], [2000, rt * 0.8], [4000, rt * 0.65]]}}, 'EDT': rt * 0.6}],
                'Diffusion': diffusion, 'Absorption': absorption}
    acoustics = {'Foyer': profile('Foyer', 1.0, 0.012, 0.08, 0.5, 0.3), 'Auditorium': profile('Auditorium', 1.4, 0.02, 0.1, 0.7, 0.45),
                 'Stage': profile('Stage', 1.2, 0.015, 0.09, 0.6, 0.4), 'Backstage': profile('Backstage', 0.6, 0.008, 0.05, 0.4, 0.5)}
    world['buildings'] = [b for b in world['buildings'] if b.get('id') != 'Theatre'] + [building(solids, acoustics)]
    text = json.dumps(world, indent=1)
    open(path, 'wb').write((text.replace('\n', '\r\n') if crlf else text).encode('utf-8'))
    print('wrote theatre.glb and the building Theatre in world.json:', [r['id'] for r in world['buildings'][-1]['rooms']], len(seats()), 'seats')


if __name__ == '__main__':
    main()
