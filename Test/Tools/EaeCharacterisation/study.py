# WHAT THE EAE REFERENCE SOFTWARE DOES, MEASURED (2026-12-05), for the Reference Software chapter of CAE-USC V2.5. Simulated rooms made as the App makes its own (plane waves, no
# reverberation, independent noise at each microphone), from the clips of Test\Data\Speech; the App (build it in Release first) finds the voices. Needs numpy.
# Measured: the quality of each separated voice (SI-SDR against the voice alone, beside that of the mixture), and the voices found as the angle between two voices, the difference of
# their levels and the noise change. Work files in Downloads\Claude-work\eae-char.
import os, sys, subprocess, json, wave, math, shutil, random, time
import numpy as np
APP = r'D:\AI\Apps\CAE\EAE\App\bin\Release\net10.0\EaeApp.exe'
SPEECH = r'D:\AI\Test\Data\Speech'
GEOMETRY = r'D:\AI\Test\Data\Capture\two voices 1\array.json'
W = os.path.join(os.path.expanduser('~'), 'Downloads', 'Claude-work', 'eae-char'); os.makedirs(W, exist_ok=True)
RATE, R = 16000, 0.012
MICS = np.array([[R, 0, 0], [-R, 0, 0], [0, R, 0], [0, -R, 0], [0, 0, R], [0, 0, -R]])

def clip(name):
    with wave.open(os.path.join(SPEECH, name)) as w:
        assert w.getframerate() == RATE and w.getsampwidth() == 2
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float)
        return x.reshape(-1, w.getnchannels())[:, 0]

CLIPS = sorted(f for f in os.listdir(SPEECH) if f.startswith('clip') and f.endswith('.wav'))
def usable(name):
    with wave.open(os.path.join(SPEECH, name)) as w: return w.getframerate() == RATE and 3.0 <= w.getnframes() / RATE <= 12.0
CLIPS = [c for c in CLIPS if usable(c)]

def unit(az, el):
    a, e = math.radians(az), math.radians(el)
    return np.array([math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)])

def delayed(x, samples):                 # x heard `samples` samples EARLIER, fraction included
    n = len(x) + 64; X = np.fft.rfft(x, n)
    return np.fft.irfft(X * np.exp(2j * np.pi * np.fft.rfftfreq(n) * samples), n)[:len(x)]

# voices: list of (clip, azimuth, elevation, gain relative to the common level in dB, start in seconds)
def room(voices, noise, seed):
    parts = []
    for name, az, el, db, start in voices:
        s = clip(name); s = s * min(2500 / math.sqrt(np.mean(s ** 2)), 20) * 10 ** (db / 20)
        parts.append((s, az, el, int(round(start * RATE))))
    length = max(f + len(s) for s, _, _, f in parts) + RATE // 2
    mix = np.zeros((6, length)); alone = []
    for s, az, el, f in parts:
        full = np.zeros(length); full[f:f + len(s)] = s; alone.append(full)
        for m in range(6): mix[m] += delayed(full, float(MICS[m] @ unit(az, el)) / 343.0 * RATE)
    mix += np.random.default_rng(seed).integers(-noise, noise + 1, mix.shape)
    return np.clip(np.round(mix), -32768, 32767).astype(np.int16), alone

def separate(capture):
    path = os.path.join(W, 'room.wav')
    with wave.open(path, 'wb') as w:
        w.setnchannels(6); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(capture.T.tobytes())
    out = os.path.join(W, 'out'); shutil.rmtree(out, ignore_errors=True)
    p = subprocess.run([APP, '--capture', path, '--array', GEOMETRY, '--out', out], capture_output=True, text=True, cwd=W)
    if p.returncode:
        if 'no Audio Scene' in (p.stderr + p.stdout): return []
        raise RuntimeError((p.stderr or p.stdout)[-400:])
    scene = json.load(open(os.path.join(out, 'scene.json'), encoding='utf-8-sig'))
    found = []
    for i, m in enumerate(scene['BasicAudioSceneDescriptorsData']):
        sp = m['AudioObjectSpaceTime']['SpatialAttitude1']['Position']['SpherPosition']
        with wave.open(os.path.join(out, f'source-{i + 1}.wav')) as w: x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float)
        found.append((sp[1], sp[2], x))
    return found

def sisdr(estimate, reference):
    n = min(len(estimate), len(reference)); e, r = estimate[:n], reference[:n]
    t = (e @ r) / (r @ r) * r
    return 10 * math.log10((t @ t) / max((e - t) @ (e - t), 1e-9))

def match(found, voices):
    truth = [(v[1], v[2]) for v in voices]
    pairs, f, t = {}, list(range(len(found))), list(range(len(truth)))
    angle = lambda i, j: math.degrees(math.acos(max(-1, min(1, float(unit(found[i][0], found[i][1]) @ unit(*truth[j]))))))
    while f and t:
        d, i, j = min((angle(i, j), i, j) for i in f for j in t)
        if d > 20: break                                   # further than the App's own gathering of 20 degrees: not that voice
        pairs[j] = (i, d); f.remove(i); t.remove(j)
    return pairs, len(f)

def trial(voices, noise, seed):
    capture, alone = room(voices, noise, seed)
    t0 = time.time(); found = separate(capture); seconds = time.time() - t0
    pairs, extra = match(found, voices)
    mixture = capture.astype(float).mean(axis=0)
    q = [(sisdr(mixture, alone[j]), sisdr(found[i][2], alone[j]), d) for j, (i, d) in pairs.items()]
    return len(pairs), extra, q, seconds, capture.shape[1] / RATE, set(pairs)

TRIALS = 8
random.seed(20261205)
SETS = [random.sample(CLIPS, 4) for _ in range(TRIALS)]
PLACES = [(60, 20), (-90, 0), (170, 10), (-20, 0)]

def voices_for(clips, count, db=None):
    return [(clips[i], PLACES[i][0], PLACES[i][1], 0 if db is None else db[i], 2.0 * i) for i in range(count)]

def report(label, runs, count):
    found = sum(r[0] for r in runs); extra = sum(r[1] for r in runs); q = [x for r in runs for x in r[2]]
    line = f'{label:46} found {found}/{count * len(runs)}  extra {extra}'
    if q:
        before = np.median([a for a, _, _ in q]); after = np.median([b for _, b, _ in q]); gain = [b - a for a, b, _ in q]
        line += f'  | SI-SDR mixture {before:5.1f} -> voice {after:5.1f} dB (gain median {np.median(gain):.1f}, {min(gain):.1f} to {max(gain):.1f})  | direction error median {np.median([d for _, _, d in q]):.1f}, max {max(d for _, _, d in q):.1f}'
    print(line, flush=True)

part = sys.argv[1]
print(len(CLIPS), 'clips;', TRIALS, 'random sets of speakers', flush=True)
if part == 'count':
    for count in (1, 2, 3, 4):
        report(f'{count} voice(s), noise 150', [trial(voices_for(s, count), 150, k) for k, s in enumerate(SETS)], count)
if part == 'angle':
    for sep in (90, 60, 45, 30, 20):
        report(f'two voices {sep} degrees apart', [trial([(s[0], 60, 0, 0, 0.0), (s[1], 60 - sep, 0, 0, 2.0)], 150, k) for k, s in enumerate(SETS)], 2)
if part == 'level':
    for db in (-3, -6, -9, -12):
        runs = [trial(voices_for(s, 2, [0, db]), 150, k) for k, s in enumerate(SETS)]
        report(f'second voice {-db} dB weaker', runs, 2); print('     weaker voice found in', sum(1 in r[5] for r in runs), 'of', len(runs))
if part == 'noise':
    for noise in (500, 1500, 3000):
        snr = 20 * math.log10(2500 / (noise / math.sqrt(3)))
        report(f'two voices, voice to noise about {snr:.0f} dB', [trial(voices_for(s, 2), noise, k) for k, s in enumerate(SETS)], 2)
