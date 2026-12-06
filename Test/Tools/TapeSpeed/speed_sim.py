"""Tape speed simulation for the spectral speed detector of CAE-ARP (night request N-76, 2026-12-06).

A tape played at r times the speed it was written at gives y(t) = x(r t): every frequency is multiplied by r and the time is divided by r. Here r is
one of FACTORS (1 = right; 2 = played twice as fast, e.g. written at 3.75 ips and digitised at 7.5; 0.5 = half as fast; 4; 0.25). It is simulated by
resampling: the source, at its own rate, is taken as if it had been sampled at rate * r, and brought to 16 kHz.

What is NOT simulated: a real tape (its hiss, its bandwidth at each speed, its wow): only the hiss and a random band limit are added to every clip,
whatever its class, so that the bandwidth alone does not tell the class (a tape recorded at a low speed has little treble even when played right).
"""
import json
import math
import os

import numpy as np
from scipy import signal

RATE = 16000
CLIP = RATE                                   # 1 s, as in "From Tape to Code" (Audio Analyzer: spectrograms of 1 s)
FACTORS = [1.0, 2.0, 0.5, 4.0, 0.25]          # the order of the output of the network
CLASSES = ['x1', 'x2', 'x0.5', 'x4', 'x0.25']

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
CORPUS = os.path.join(ROOT, 'Test', 'Data', 'Music', 'corpus')
SPEECH = os.path.join(ROOT, 'Test', 'Data', 'Speech')
OUT = os.path.join(ROOT, 'Test', 'Data', 'Music', 'speed-dataset')


def load(path):
    """The file as mono float32 and its rate (libsndfile)."""
    import soundfile as sf
    data, rate = sf.read(path, dtype='float32', always_2d=True)
    return data.mean(axis=1), rate


def at_speed(x, rate, r):
    """x (at rate) as heard from a tape played r times too fast, sampled at 16 kHz."""
    target = RATE / r                               # x is taken as sampled at rate * r; at 16 kHz: rate -> 16000 / r
    up, down = int(round(target)), int(rate)
    g = math.gcd(up, down)
    return signal.resample_poly(x, up // g, down // g).astype(np.float32)


def degrade(clip, rng):
    """The same for every class: a band limit (70 % of the clips, 2.5 to 7.8 kHz), hiss (50 %, 25 to 50 dB under the clip), a gain."""
    y = clip.astype(np.float64)
    if rng.random() < 0.7:
        fc = rng.uniform(2500, 7800)
        sos = signal.butter(6, fc / (RATE / 2), 'low', output='sos')
        y = signal.sosfilt(sos, y)
    rms = np.sqrt(np.mean(y * y)) + 1e-9
    if rng.random() < 0.5:
        snr = rng.uniform(25, 50)
        b, a = signal.butter(1, 400 / (RATE / 2), 'high')
        y = y + signal.lfilter(b, a, rng.standard_normal(len(y))) * rms / 10 ** (snr / 20)
    y = y / (np.max(np.abs(y)) + 1e-9) * rng.uniform(0.1, 0.9)
    return y.astype(np.float32)


def windows(y, hop, min_rms=0.003):
    """Starts of the 1 s windows of y with sound in them (every hop samples)."""
    out = []
    for s in range(0, len(y) - CLIP + 1, hop):
        w = y[s:s + CLIP]
        if np.sqrt(np.mean(w * w)) > min_rms:
            out.append(s)
    return out


def speech_split(seed=11):
    """The 40 LibriSpeech speakers (one clip each): 28 train, 6 val, 6 test, by speaker. LJ Speech (one speaker): train."""
    files = sorted(f for f in os.listdir(SPEECH) if f.startswith('clip') and f.endswith('.wav'))
    order = np.random.default_rng(seed).permutation(len(files))
    split = {}
    for rank, i in enumerate(order):
        split['speech/' + files[i]] = 'test' if rank < 6 else 'val' if rank < 12 else 'train'
    lj = os.path.join(SPEECH, 'LJSpeech', 'original16k')
    for f in sorted(os.listdir(lj)):
        if f.endswith('.wav'):
            split['lj/' + f] = 'train'
    return split


def path_of(key):
    if key.startswith('speech/'):
        return os.path.join(SPEECH, key[len('speech/'):])
    if key.startswith('lj/'):
        return os.path.join(SPEECH, 'LJSpeech', 'original16k', key[len('lj/'):])
    return os.path.join(CORPUS, key[len('music/'):])


def music_split():
    """The split of the pieces of the Tape Irregularity Classifier (Test/Data/Music/dataset/split.json): the same pieces never heard in training."""
    s = json.load(open(os.path.join(ROOT, 'Test', 'Data', 'Music', 'dataset', 'split.json'), encoding='utf-8'))
    return {'music/' + k: which for which in ('train', 'val', 'test') for k in s[which]}
