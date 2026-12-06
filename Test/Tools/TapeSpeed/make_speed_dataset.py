"""The dataset of the spectral speed detector (N-76). Writes Test/Data/Music/speed-dataset/:
  train.npy, val.npy, test.npy      clips of 1 s at 16 kHz (float16) and *.json with, for each clip, its class, source and kind (music or speech)
  recordings.npz / recordings.json  the WHOLE-RECORDING test: excerpts of 30 s (of the original) of the test pieces and the whole clips of the test speakers, at each speed
  split.json                        which piece or speaker is in which set (music: the split of the Tape Irregularity Classifier; speech: by speaker)
Run with the Python of Support/Python/pyannote-venv, -I.
"""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import speed_sim as ss                      # noqa: E402

PER_SECONDS = {'train': 4.0, 'val': 8.0, 'test': 8.0}     # one clip per this many seconds of the original, per speed (music)
SPEECH_CLIPS = {'train': 6, 'val': 4, 'test': 4}           # clips per speech file, per speed
EXCERPT = 30.0                                              # seconds of the original in a whole-recording test excerpt
MAX_EXCERPTS = 4


def job(args):
    key, which, seed = args
    rng = np.random.default_rng(seed)
    x, rate = ss.load(ss.path_of(key))
    speech = not key.startswith('music/')
    clips, meta, recs, recmeta = [], [], [], []
    for c, r in enumerate(ss.FACTORS):
        jitter = 1 + rng.uniform(-0.03, 0.03)          # tape speeds are never exact
        y = ss.at_speed(x, rate, r * jitter)
        starts = ss.windows(y, ss.CLIP // 4)
        if not starts:
            continue
        n = SPEECH_CLIPS[which] if speech else max(1, int(np.ceil(len(x) / rate / PER_SECONDS[which])))
        for s in rng.choice(starts, size=min(n, len(starts)), replace=False):
            clips.append(ss.degrade(y[s:s + ss.CLIP], rng).astype(np.float16))
            meta.append({'cls': c, 'key': key, 'kind': 'speech' if speech else 'music'})
        if which == 'test':
            # the whole recording: excerpts of EXCERPT s of the original (speech: the whole clip), the same degradation over the whole of it
            span = len(x) if speech else int(EXCERPT * rate)
            count = 1 if speech else min(MAX_EXCERPTS, len(x) // span)
            for e in range(count):
                piece = x[e * span:(e + 1) * span]
                z = ss.at_speed(piece, rate, r * jitter)
                if len(z) < ss.CLIP:
                    continue
                state = rng.integers(1 << 30)
                z = ss.degrade(z, np.random.default_rng(state))
                recs.append(z.astype(np.float16))
                recmeta.append({'cls': c, 'key': key, 'excerpt': e, 'kind': 'speech' if speech else 'music', 'seconds': round(len(z) / ss.RATE, 2)})
    return which, clips, meta, recs, recmeta


def main():
    os.makedirs(ss.OUT, exist_ok=True)
    split = {**ss.music_split(), **ss.speech_split()}
    json.dump({w: sorted(k for k, v in split.items() if v == w) for w in ('train', 'val', 'test')}, open(os.path.join(ss.OUT, 'split.json'), 'w', encoding='utf-8'), indent=1)
    jobs = [(k, w, 1000 + i) for i, (k, w) in enumerate(sorted(split.items()))]
    sets = {w: ([], []) for w in ('train', 'val', 'test')}
    recs, recmeta = [], []
    with ProcessPoolExecutor(max_workers=10) as pool:
        for i, (which, clips, meta, r, rm) in enumerate(pool.map(job, jobs)):
            sets[which][0].extend(clips); sets[which][1].extend(meta)
            recs.extend(r); recmeta.extend(rm)
            print(f'{i + 1}/{len(jobs)} {jobs[i][0]} {which}: {len(clips)} clips', flush=True)
    for w, (clips, meta) in sets.items():
        np.save(os.path.join(ss.OUT, w + '.npy'), np.stack(clips))
        json.dump(meta, open(os.path.join(ss.OUT, w + '.json'), 'w', encoding='utf-8'))
        print(w, len(clips), 'clips', {ss.CLASSES[c]: sum(1 for m in meta if m['cls'] == c) for c in range(len(ss.CLASSES))},
              {k: sum(1 for m in meta if m['kind'] == k) for k in ('music', 'speech')}, flush=True)
    np.savez(os.path.join(ss.OUT, 'recordings.npz'), *recs)
    json.dump(recmeta, open(os.path.join(ss.OUT, 'recordings.json'), 'w', encoding='utf-8'))
    print('recordings', len(recs), flush=True)


if __name__ == '__main__':
    main()
