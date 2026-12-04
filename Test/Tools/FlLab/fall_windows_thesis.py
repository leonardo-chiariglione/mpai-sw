# THE WINDOWS WITH THE THESIS'S LABELLING, AND THE JOINT FEDERATION (2026-12-04). The 32 features are those of fall_features.py / fall_features_more.py (waist sensor,
# low-pass 5 Hz, 20 Hz, 1 s windows with 50 % overlap; acc x,y,z, gyro x,y,z and the two magnitudes; mean, standard deviation, minimum, maximum of each). Leonor Ramos's
# thesis names the variant ("magnitude_features", 32 inputs) but does not list the 32 one by one: they remain a reconstruction.
# LABELLING AS IN THE THESIS: the label follows the activity annotation of the recording - EVERY window of a fall recording is a fall, every window of a daily-living
# recording is not. (Before: UP-Fall by the tag of the middle sample; the others only the windows within 1 s of the acceleration peak.)
# Output: <name>-windows-thesis.csv per dataset, and joint-windows-thesis.csv with the three together, the subject made distinct as dataset*1000 + subject
# (1 UP-Fall, 2 UMAFall, 3 Erciyes), which Test\FlFall reads as one federation.
#   D:\AI\Support\Python\pyannote-venv\Scripts\python.exe -I fall_windows_thesis.py <Test\Data\Fall>
import csv, datetime, os, re, sys
import numpy as np
from scipy.signal import butter, filtfilt

data = sys.argv[1]
FS = 20.0
b, a = butter(4, 5.0 / (FS / 2), 'low')
WIN = int(FS)


def windows(t, x):
    """The 32 features of each window of one recording (t in seconds, x: acc x,y,z in g, gyro x,y,z in deg/s)."""
    keep = np.concatenate([[True], np.diff(t) > 0]); t, x = t[keep], x[keep]
    if len(t) < 2 or t[-1] < 2: return
    grid = np.arange(0, t[-1], 1 / FS)
    xr = np.stack([np.interp(grid, t, x[:, k]) for k in range(6)], 1)
    if len(grid) > 27: xr = filtfilt(b, a, xr, axis=0)
    ch = np.concatenate([xr, np.linalg.norm(xr[:, :3], axis=1, keepdims=True), np.linalg.norm(xr[:, 3:], axis=1, keepdims=True)], 1)
    for st in range(0, len(grid) - WIN + 1, WIN // 2):
        seg = ch[st:st + WIN]
        yield np.concatenate([seg.mean(0), seg.std(0), seg.min(0), seg.max(0)])


def upfall():
    rows = {}
    with open(os.path.join(data, 'UP-Fall', 'CompleteDataSet.csv'), newline='') as f:
        r = csv.reader(f); h1 = next(r); next(r)
        ix = {n: i for i, n in enumerate(h1) if n}
        a0, g0 = ix['BeltAccelerometer'], ix['BeltAngularVelocity']
        for row in r:
            try:
                t = datetime.datetime.fromisoformat(row[0]).timestamp()
                v = [float(row[a0 + k]) for k in range(3)] + [float(row[g0 + k]) for k in range(3)]
            except ValueError:
                continue
            rows.setdefault((int(row[ix['Subject']]), int(row[ix['Activity']]), int(row[ix['Trial']])), []).append((t, v))
    for (s, act, tr), samples in sorted(rows.items()):
        samples.sort(key=lambda p: p[0])
        t = np.array([p[0] for p in samples]); t -= t[0]
        yield s, act, tr, 1 <= act <= 5, t, np.array([p[1] for p in samples])        # activities 1-5 are the five kinds of fall


def erciyes():
    root = os.path.join(data, 'Erciyes', 'Tests')
    for subj in sorted(os.listdir(root)):
        base = os.path.join(root, subj, 'Testler Export')
        if not os.path.isdir(base): continue
        for act_dir in sorted(os.listdir(base)):
            act = int(act_dir[:3])
            for test in sorted(os.listdir(os.path.join(base, act_dir))):
                f = os.path.join(base, act_dir, test, '340535.txt')
                if not re.fullmatch(r'Test_\d+', test) or not os.path.isfile(f): continue
                rows = []
                with open(f, encoding='latin-1') as h:
                    head = None
                    for line in h:
                        if line.startswith('//'): continue
                        p = line.rstrip('\n').rstrip('\t').split('\t')
                        if head is None: head = {n: i for i, n in enumerate(p)}; continue
                        try:
                            acc = [float(p[head[c]]) / 9.80665 for c in ('Acc_X', 'Acc_Y', 'Acc_Z')]
                            gyr = [float(p[head[c]]) * 180 / np.pi for c in ('Gyr_X', 'Gyr_Y', 'Gyr_Z')]
                        except (ValueError, IndexError, KeyError):
                            continue
                        rows.append(acc + gyr)
                if len(rows) < 50: continue
                yield int(subj), act, int(test.split('_')[1]), act >= 900, np.arange(len(rows)) / 25.0, np.array(rows)


def umafall():
    root = os.path.join(data, 'UMAFall', 'raw')
    pat = re.compile(r'UMAFall_Subject_(\d+)_(ADL|Fall)_(.+)_(\d+)_\d{4}-\d\d-\d\d')
    names = {}
    for fn in sorted(os.listdir(root)):
        m = pat.match(fn)
        if not m: continue
        s, typ, act, tr = int(m[1]), m[2], m[3], int(m[4])
        names.setdefault(act, len(names) + 1)
        waist = None; acc = {}; gyr = {}
        with open(os.path.join(root, fn), encoding='latin-1') as h:
            for line in h:
                if line.startswith('%'):
                    q = [x.strip() for x in line[1:].split(';')]
                    if len(q) >= 3 and q[2] == 'WAIST': waist = q[1]
                    continue
                q = line.strip().split(';')
                if len(q) < 7 or waist is None or q[6] != waist: continue
                try:
                    ts, v = float(q[0]) / 1000.0, [float(q[2]), float(q[3]), float(q[4])]
                except ValueError:
                    continue
                if q[5] == '0': acc[ts] = v
                elif q[5] == '1': gyr[ts] = v
        if len(acc) < 50 or len(gyr) < 50: continue
        ta = np.array(sorted(acc)); tg = np.array(sorted(gyr))
        A = np.array([acc[k] for k in ta]); G = np.array([gyr[k] for k in tg])
        G = np.stack([np.interp(ta, tg, G[:, k]) for k in range(3)], 1)
        yield s, 100 * (typ == 'Fall') + names[act], tr, typ == 'Fall', ta - ta[0], np.concatenate([A, G], 1)


header = ['subject', 'activity', 'trial', 'fall'] + [f'f{i}' for i in range(32)]
joint = []
for code, (name, source) in enumerate((('upfall', upfall), ('umafall', umafall), ('erciyes', erciyes)), 1):
    recs = list(source())
    # FlFall keeps trial 3 of each End User as its own held-out data. UP-Fall has trials 1-3; in the others the last trial of an activity with at least two is written as 3.
    last = {}
    for s, act, tr, *_ in recs: last.setdefault((s, act), []).append(tr)
    out = []
    for s, act, tr, fall, t, x in recs:
        trial = tr if name == 'upfall' else (3 if len(last[(s, act)]) >= 2 and tr == max(last[(s, act)]) else 1)
        for f in windows(t, x):
            out.append([s, act, trial, int(fall)] + [f'{v:.6g}' for v in f])
    with open(os.path.join(data, f'{name}-windows-thesis.csv'), 'w', newline='') as f:
        w = csv.writer(f); w.writerow(header); w.writerows(out)
    falls = sum(r[3] for r in out)
    print(f'{name}: recordings {len(recs)}, subjects {len({r[0] for r in recs})}, windows {len(out)}, falls {falls} ({100 * falls / len(out):.1f} %)')
    joint += [[code * 1000 + r[0]] + r[1:] for r in out]
with open(os.path.join(data, 'joint-windows-thesis.csv'), 'w', newline='') as f:
    w = csv.writer(f); w.writerow(header); w.writerows(joint)
print(f'joint: windows {len(joint)}, subjects {len({r[0] for r in joint})}')
