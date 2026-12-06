# Spectral speed detector of Audio Recording Preservation (CAE-USC V2.5, CAE-AAP) - night request N-76

**The detector is trained and tested on SIMULATED speed errors (resampling) of music and speech, not on real tapes.** A result here says how well it learned that simulation.

The recording speed of a tape is in practice not written down. A tape digitised at a speed other than the one it was written at sounds too high and too fast (or too low and too slow)
from start to end, with no instant where the sound changes. This detector judges the speed from the spectrum, after the Audio Analyzer of "From Tape to Code" (Bosi, Canazza, Pretto
et al., IEEE Access manuscript, <https://www.research.unipd.it/bitstream/11577/3542755/2/IEEE_Access-min.pdf>): a CNN on the spectrogram of 1 s, five answers - right (`x1`), twice as
fast (`x2`), half (`x0.5`), four times (`x4`), a quarter (`x0.25`). Their figures: over 98 % on validation, about 85 % on test.

| File | What it does |
|---|---|
| `speed_sim.py` | the simulation (a tape played r times too fast = the audio resampled), the band limit and hiss given to every clip whatever its class, the split |
| `make_speed_dataset.py` | the clips of 1 s (train, val, test) and the whole-recording test (excerpts of 30 s of the test pieces, the whole clips of the test speakers, at each speed) -> `Test/Data/Music/speed-dataset` (git-ignored) |
| `train_speed.py` | the network (the spectrogram is in the ONNX graph), the training, the report `speed-report.json`, the export `TapeSpeedClassifier.onnx`, the golden clips for the C# test |
| `make_app_tapes.py` | the tape of `Test/App/ARP` wrong from start to end (`tape-wrong-speed.wav`) and its known answer |

Run with the Python of `Support/Python/pyannote-venv` (numpy, scipy, soundfile, torch), always `-I`:

    python -I make_speed_dataset.py
    python -I train_speed.py --epochs 24
    python -I make_app_tapes.py

Then copy `TapeSpeedClassifier.onnx` to `Access/CAE` and put its SHA-256 in the `AccessSources` of `AIMs/AMDs/1CAE-AAP-V2.5-I01.json` (Setting `SpeedModel`), and
`speed-golden.json` to `Test/Data/Music/speed-golden` (the test `CaeUscV25ArpSpeedTests` compares the ONNX model with it).

## Data and split

- Music: `Test/Data/Music/corpus` (78 public-domain / CC0 pieces), the split BY PIECE of the Tape Irregularity Classifier (`Test/Data/Music/dataset/split.json`): a test piece is never heard in training.
- Speech: the 40 LibriSpeech speakers of `Test/Data/Speech` (one clip each, CC BY 4.0): 28 train, 6 val, 6 test, BY SPEAKER; the 20 LJ Speech clips (one speaker, public domain): train.
- The speed of each clip is also off by up to 3 % (tape speeds are never exact). Every clip, whatever its class, may be band-limited (70 %, 2.5-7.8 kHz) and given hiss (50 %): a
  tape written at a low speed has little treble even when it is played right, so the bandwidth alone must not tell the class.

## How a whole recording is judged

Every second of it (the last one ends at the end); the seconds quieter than RMS 0.003 are left out; the log-probabilities of the seconds are added and the largest sum is the answer
(`judge_recording` here, `TapeSpeedModel.Judge` in C#). Audio Analysis for Preservation gives a tape judged wrong (probability 0.9 or more, Setting `SpeedMinProbability`) one
irregularity at 0 s, IrregularityType `ssv`, read at 7.5 ips, written at 7.5 / the ratio; Tape Audio Restoration corrects it from 0 s to the next ssv or the end.

## Results

See `Test/Data/Music/speed-dataset/speed-report.json` and the night report of 2026-12-06 (N-76 in `Night/TODO.md`).
