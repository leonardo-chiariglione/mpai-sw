# Files of Audio Recording Preservation (ARP)

What the App needs to be tried, ready (D:\AI\Test\App\ARP): the dialog of ARP opens in this folder.

| File | What it is | What to answer | What you hear |
|---|---|---|---|
| `tape-read-too-fast.wav` | **The case where the restoration is heard.** 10 s of Beethoven's Sonata Op. 101 for piano, as a tape written at 7.5 ips and digitised at 15 ips: it plays twice too fast, an octave too high, in 5 s. | Yes to "Do you know how the tape was read and how it was written?"; read: `15,IEC1`; written: `7.5,IEC1`. | The Preservation Master keeps the tape as digitised (5 s, too fast and too high). The Access Copy is the music as it was recorded: 10 s, at its right speed and pitch. |
| `tape-beethoven-op101.wav` | The same music read correctly, with three irregularities a worn tape has: a dropout from 3.5 s to 4.5 s and two clicks, at 6.0 s and at 8.0 s. | No to the standards (nothing was read wrongly). | ARP finds the three irregularities and records them in the Master (`irregularities.json`). A dropout or a click is documented, not repaired: the Access Copy is the same as the tape. |

The music: `Test/Data/Music/piano-beethoven-op101.wav`. There is no film of the playback head here: answer No when ARP asks for one.
