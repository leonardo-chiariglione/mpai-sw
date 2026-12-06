# Files of Audio Recording Preservation (ARP)

What the App needs to be tried, ready (D:\AI\Test\App\ARP): the dialog of ARP opens in this folder. ARP asks nothing about the tape: it finds the irregularities itself (Audio Analysis for Preservation says where, Tape Irregularity Classification says what they are), and restores what Tape Audio Restoration can correct.

| File | What it is | What you hear |
|---|---|---|
| `tape-speed-change.wav` | **The case where the restoration is heard.** A tape whose recording speed changes: 10 s of Beethoven's Sonata Op. 101 for piano, the first 5 s recorded at 7.5 ips, the other 5 s at 3.75 ips, and the whole tape digitised at 7.5 ips. After 5 s it plays twice too fast, an octave too high: 7.5 s in all. | The Preservation Master keeps the tape as digitised (7.5 s, the jump at 5 s). The Access Copy is the music as it was played: 10 s, at one speed and pitch from start to end. |
| `tape-wrong-speed.wav` | **A tape wrong from start to end** (N-76, 2026-12-06). 54 s of Haydn's Symphony No. 104, first movement (London Philharmonic Orchestra), written at 3.75 ips and the whole tape digitised at 7.5 ips: it plays twice too fast and an octave too high from the first second to the last, 27 s in all. There is no instant where the sound changes. | The Preservation Master keeps the tape as digitised (27 s). The Access Copy is the music as it was played: 54 s. The spectral speed detector of Audio Analysis for Preservation judges every second of the tape and finds it twice too fast. |
| `tape-beethoven-op101.wav` | The same music recorded and read at one speed, with three irregularities a worn tape has: a dropout from 3.5 s to 4.5 s and two clicks, at 6.0 s and at 8.0 s. | ARP finds the irregularities and records them in the Master (`irregularities.json`). **The clicks are repaired in the Access Copy**: listen to the tape and to `access-copy.wav` at 6 s and at 8 s (the Master keeps them). The dropout is documented, not repaired. |

## What ARP should find in tape-speed-change.wav

The tape was made here, so what it holds is known. These files are that known answer, to compare with what ARP gives (in Downloads\MPAI USC\ARP\<date and time>):

| File | Compare it with |
|---|---|
| `tape-speed-change.expected-irregularity-file.json` | `master\irregularities.json`: one irregularity, at 5.0 s, IrregularityType `ssv` (a variation of the speed standard), read at 7.5 ips, written at 3.75 ips. |
| `tape-speed-change.expected-editing-list.json` | `master\editing-list.json`: one restoration, from 5.0 s to 7.5 s of the tape, sampling frequency 24000 Hz applied (the speed it was written at). |
| `tape-speed-change.expected-access-copy.wav` | `access-copy.wav`: the music before it was put on the tape (mono). |

The identifiers in the expected files are fixed; ARP gives new ones each time, and its times may differ by some hundredths of a second.

What the analysis hears is the ratio of the two speeds (the sound moves up an octave: twice as fast). The speed the tape was digitised at is not in the audio: Tape Irregularity Classification takes it as 7.5 ips.

The music: `Test/Data/Music/piano-beethoven-op101.wav` (Wikimedia Commons, public domain). There is no film of the playback head here: answer No when ARP asks for one.

## What ARP should find in tape-wrong-speed.wav (N-76)

| File | Compare it with |
|---|---|
| `tape-wrong-speed.expected-irregularity-file.json` | `master\irregularities.json`: one irregularity at 0.0 s, IrregularityType `ssv`, read at 7.5 ips, written at 3.75 ips. Audio Analysis for Preservation gives it (it is the only AIM that hears the whole tape) and Tape Irregularity Classification keeps it. |
| `tape-wrong-speed.expected-editing-list.json` | `master\editing-list.json`: one restoration, from 0.0 s to 27.0 s of the tape, sampling frequency 24000 Hz applied. |
| `tape-wrong-speed.expected-access-copy.wav` | `access-copy.wav`: the music before it was put on the tape (mono, 54 s). |

The detector says only the RATIO of the speeds (twice, half, four times, a quarter); the speed of the digitisation is taken as 7.5 ips, as for a change of speed. It was TRAINED ON SIMULATED SPEED ERRORS of music and speech (`Test/Tools/TapeSpeed`), never on a real tape, and this Haydn recording is a piece of its TEST set, never heard in training (the minute after 120 s, which its tests did not use either). The tape was made by `Test/Tools/TapeSpeed/make_app_tapes.py` from `Test/Data/Music/corpus` (Wikimedia Commons, public domain; see the corpus manifest). A shorter tape is not judged surely: 10 s of Mozart made a tape of 5 s that the detector split between twice and four times too fast (0.52 / 0.48) - Audio Analysis for Preservation then gives nothing (it needs 0.9).

REPAIRING CLICKS IS AN EXTRA of this implementation: in CAE-USC V2.5 Tape Audio Restoration corrects speed, equalisation and reading backwards only. Here it also repairs each click (a damaged-tape irregularity, da, of 20 ms or less) for the Access Copy: the damaged samples are replaced by what the sound before and after them predicts. In the Editing List the repair is a restoration at the sampling frequency of the tape, a few milliseconds long.
