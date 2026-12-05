# EAE AND COMPRESSED AUDIO (M3348, 2026-12-05). The three recordings of Test\Data\Capture, EACH CHANNEL CODED ON ITS OWN with FFmpeg, decoded, put back together, and given to the Enhanced Audioconference
# Experience App (build it in Release first): voices found, error of their directions, and what the coding did to each channel. Needs numpy and FFmpeg.
import os, subprocess, json, wave, struct, math, sys, shutil
import numpy as np
FFD = r'C:\Users\Thor\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.0.2-full_build\bin'
FF, FP = FFD + r'\ffmpeg.exe', FFD + r'\ffprobe.exe'
APP = r'D:\AI\Apps\CAE\EAE\App\bin\Release\net10.0\EaeApp.exe'
CAP = r'D:\AI\Test\Data\Capture'
W = os.path.join(os.path.expanduser('~'), 'Downloads', 'Claude-work', 'eae-compression'); os.makedirs(W, exist_ok=True)      # the coded files and results.json
TRUTH = {'two voices 1': [(60, 20), (-90, 0)], 'two voices 2': [(60, 20), (-90, 0)], 'three voices': [(60, 20), (-90, 0), (170, 10)]}

def run(*a):
    p = subprocess.run(a, capture_output=True, text=True, cwd=W)
    if p.returncode: raise RuntimeError((p.stderr or p.stdout).strip()[-300:])
    return p.stdout

def read(path):
    out = os.path.join(W, 'raw.f32')
    info = json.loads(run(FP, '-v', 'error', '-show_streams', '-of', 'json', path))['streams'][0]
    run(FF, '-v', 'error', '-y', '-i', path, '-f', 'f32le', '-c:a', 'pcm_f32le', out)
    x = np.fromfile(out, np.float32).reshape(-1, info['channels']).T * 32768.0
    return x, int(info['sample_rate']), info

def unit(az, el):
    a, e = math.radians(az), math.radians(el)
    return np.array([math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)])

def angle(p, q): return math.degrees(math.acos(max(-1, min(1, float(unit(*p) @ unit(*q))))))

def separate(wav, geometry):
    out = os.path.join(W, 'out'); shutil.rmtree(out, ignore_errors=True)
    run(APP, '--capture', wav, '--array', geometry, '--out', out)
    scene = json.load(open(os.path.join(out, 'scene.json'), encoding='utf-8-sig'))
    found = []
    for m in scene['BasicAudioSceneDescriptorsData']:
        sp = m['AudioObjectSpaceTime']['SpatialAttitude1']['Position']['SpherPosition']
        found.append((sp[1], sp[2]))
    return found

def score(found, truth):
    # pair truths and found directions, closest first
    pairs, f, t = [], list(range(len(found))), list(range(len(truth)))
    while f and t:
        d, i, j = min((angle(found[i], truth[j]), i, j) for i in f for j in t)
        pairs.append((j, d)); f.remove(i); t.remove(j)
    return sorted(pairs), len(t), len(f)

def fidelity(original, decoded, rate_in):
    # per channel: signal-to-error ratio (dB) against the original, and the energy kept above 500 Hz (dB)
    x, _, _ = read(original)
    y, rate, _ = read(decoded)
    if rate != rate_in:
        tmp = os.path.join(W, 'res.wav'); run(FF, '-v', 'error', '-y', '-i', decoded, '-ar', str(rate_in), '-c:a', 'pcm_s16le', tmp); y, _, _ = read(tmp)
    n = min(x.shape[1], y.shape[1]); x, y = x[:, :n], y[:, :n]
    snr, high = [], []
    for c in range(x.shape[0]):
        snr.append(10 * math.log10(np.sum(x[c] ** 2) / max(np.sum((x[c] - y[c]) ** 2), 1e-9)))
        X, Y = np.abs(np.fft.rfft(x[c])) ** 2, np.abs(np.fft.rfft(y[c])) ** 2
        k = int(500 * n / rate_in)
        high.append(10 * math.log10(max(Y[k:].sum(), 1e-9) / X[k:].sum()))
    return [round(v, 1) for v in snr], [round(v, 1) for v in high]

# Each channel is coded and decoded on its own (a mono stream), then the six are put back together: no method sees more than one microphone.
def each_channel(codec, ext, args, original, out):
    parts = []
    for c in range(6):
        enc = os.path.join(W, f'm{c}.{ext}'); dec = os.path.join(W, f'm{c}.wav')
        run(FF, '-v', 'error', '-y', '-i', original, '-af', f'pan=mono|c0=c{c}', '-c:a', codec, *args, enc)
        run(FF, '-v', 'error', '-y', '-i', enc, '-c:a', 'pcm_s16le', dec); parts.append((enc, dec))
    run(FF, '-v', 'error', '-y', *sum([['-i', d] for _, d in parts], []), '-filter_complex', ''.join(f'[{i}:a]' for i in range(6)) + 'amerge=inputs=6[a]', '-map', '[a]', '-c:a', 'pcm_s16le', out)
    return sum(os.path.getsize(e) for e, _ in parts), len({os.path.getsize(e) > 0 for e, _ in parts})

# Vorbis has no exact bit rate for one channel: the quality whose files come nearest to the target is taken.
def vorbis_quality(target, original, seconds):
    best = None
    for q in [-1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10]:
        enc = os.path.join(W, 'q.ogg')
        run(FF, '-v', 'error', '-y', '-i', original, '-af', 'pan=mono|c0=c0', '-c:a', 'libvorbis', '-q:a', str(q), enc)
        d = abs(math.log(os.path.getsize(enc) * 8 / seconds / 1000 / target))
        if best is None or d < best[0]: best = (d, q)
    return best[1]

CODECS = [('AAC', 'aac', 'm4a'), ('MP3', 'libmp3lame', 'mp3'), ('Opus', 'libopus', 'opus'), ('Vorbis', 'libvorbis', 'ogg')]
TARGETS = [64, 32, 16]                     # kbit/s for each channel: about 4 : 1, 8 : 1 and 16 : 1

results = []
for name, truth in TRUTH.items():
    original = os.path.join(CAP, name, 'room.wav'); geometry = os.path.join(CAP, name, 'array.json')
    with wave.open(original) as w: rate, seconds = w.getframerate(), w.getnframes() / w.getframerate()
    variants = [('PCM (WAV)', 0, None, None, None), ('FLAC', 0, 'flac', 'flac', [])]
    for label, codec, ext in CODECS:
        for target in TARGETS:
            args = ['-q:a', str(vorbis_quality(target, original, seconds))] if codec == 'libvorbis' else ['-b:a', f'{target}k']
            variants.append((label, target, codec, ext, args))
    for label, target, codec, ext, args in variants:
        r = {'recording': name, 'variant': label, 'target': target, 'args': args}
        try:
            decoded = os.path.join(W, 'decoded.wav')
            if codec is None: shutil.copy(original, decoded); size = os.path.getsize(original)
            else: size, _ = each_channel(codec, ext, args, original, decoded)
            r['kbps'] = round(size * 8 / seconds / 1000); r['ratio'] = round(os.path.getsize(original) / size, 1)
            r['snr'], r['high'] = fidelity(original, decoded, rate)
            try:
                found = separate(decoded, geometry)
            except RuntimeError as ex:
                if 'no Audio Scene' not in str(ex): raise
                found = []
            pairs, missed, spurious = score(found, truth)
            r['found'] = [(round(a, 1), round(e, 1)) for a, e in found]
            r['errors'] = {j + 1: round(d, 1) for j, d in pairs}; r['missed'] = missed; r['spurious'] = spurious
        except Exception as ex:
            r['failed'] = str(ex)[:300]
        results.append(r)
        print(name, '|', label, target, args, '|', r.get('kbps'), 'kbit/s', r.get('ratio'), '| found', len(r.get('found', [])), '| errors', r.get('errors'), '| min snr', min(r.get('snr', [0])), '| min >500Hz', min(r.get('high', [0])), r.get('failed', ''), flush=True)
json.dump(results, open(os.path.join(W, 'results.json'), 'w'), indent=1)

print('--- totals over the three recordings (7 voices)')
for label, target in dict.fromkeys((x['variant'], x['target']) for x in results):
    xs = [x for x in results if (x['variant'], x['target']) == (label, target)]
    err = [e for x in xs for e in (x.get('errors') or {}).values()]
    print(f"{label:8} {target:3} | kbit/s {sum(x['kbps'] for x in xs) / 3:5.0f} | ratio {min(x['ratio'] for x in xs)}-{max(x['ratio'] for x in xs)} | voices {len(err)}/7 | largest error {max(err) if err else None} | added {sum(x.get('spurious', 0) for x in xs)} | snr {min(min(x['snr']) for x in xs)}-{max(max(x['snr']) for x in xs)} | args {sorted({' '.join(x['args'] or []) for x in xs})} | failed {sum('failed' in x for x in xs)}")
