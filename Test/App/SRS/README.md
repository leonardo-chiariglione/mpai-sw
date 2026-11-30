# Files of Speech Restoration System (SRS)

What the App needs to be tried, ready (D:\AI\Test\App\SRS): its dialogs open in this folder. All the speech is of ONE speaker, the reader of LJ Speech (public domain).

| File | What it is |
|---|---|
| `voice-LJ002-0217.wav` ... `voice-LJ008-0078.wav` | Speech of the speaker, to make the model of the voice from: select all four. |
| `damaged-LJ010-0313.wav` | The recording that is damaged: "the sum total amounting to some one hundred seventy thousand pounds, with a declaration in his own handwriting to the following effect", with two sections lost under noise. |

When the App asks, type:

- where it is damaged: `0.56-1.88,6.41-7.84`
- what was said there: `total amounting | own handwriting`
