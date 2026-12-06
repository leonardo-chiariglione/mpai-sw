"""The tapes of Test/App/ARP for N-76 (2026-12-06), made from music in Test/Data/Music (public domain), mono 16-bit 48 kHz:

  tape-wrong-speed.wav            Haydn, Symphony No. 104, 1st movement (London Philharmonic Orchestra; corpus, public domain): the first orchestra piece of the TEST split
                                  (never heard in training), 120 s to its end at 173.9 s (what the whole-recording test did not use): 53.9 s written at 3.75 ips, the whole tape
                                  digitised at 7.5 ips -> 27.0 s, twice too fast from start to end.
  tape-wrong-speed.expected-access-copy.wav   the music as it was before the tape (53.9 s, mono).
  (A first try, 10 s of Mozart K595 -> a tape of 5 s, was judged x2 0.52 / x4 0.48 by the model: too short to be sure; not kept.)
Run with the Python of Support/Python/pyannote-venv, -I.
"""
import math
import os

import numpy as np
import soundfile as sf
from scipy import signal

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
MUSIC = os.path.join(ROOT, 'Test', 'Data', 'Music')
OUT = os.path.join(ROOT, 'Test', 'App', 'ARP')
RATE = 48000


def mono(name):
    x, rate = sf.read(os.path.join(MUSIC, name), dtype='float64', always_2d=True)
    assert rate == RATE
    return x.mean(axis=1)


def played(x, r):
    """x as heard from a tape played r times the speed it was written at (sampled at RATE)."""
    up, down = int(round(RATE / r)), RATE
    g = math.gcd(up, down)
    return signal.resample_poly(x, up // g, down // g)


def write(name, x):
    sf.write(os.path.join(OUT, name), np.clip(np.round(x * 32767), -32768, 32767).astype(np.int16), RATE, subtype='PCM_16')
    print(name, round(len(x) / RATE, 3), 's')


HAYDN = os.path.join('corpus', 'orchestra')


def main():
    import glob
    path = sorted(glob.glob(os.path.join(MUSIC, HAYDN, 'London_Philharmonic_Orchestra_-_Symphony_No._104*')))[0]
    x, rate = sf.read(path, dtype='float64', always_2d=True)
    x = x.mean(axis=1)
    if rate != RATE:
        g = math.gcd(rate, RATE); x = signal.resample_poly(x, RATE // g, rate // g)
    m = x[120 * RATE:180 * RATE]
    m = m / np.max(np.abs(m)) * 0.9
    write('tape-wrong-speed.expected-access-copy.wav', m)
    write('tape-wrong-speed.wav', played(m, 2.0))


if __name__ == '__main__':
    main()
