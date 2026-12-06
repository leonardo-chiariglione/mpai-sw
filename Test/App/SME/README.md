# Files of Speak Model with Emotion (SME)

What the App needs to be tried, ready (D:\AI\Test\App\SME): the list of files starts here, in two folders, one for each thing the App asks for.

| Folder | File | What it is |
|---|---|---|
| `Emotionless speech` | `speech-emotionless.wav` | Read speech with no particular emotion: a LibriSpeech clip (`Test/Data/Speech/clip251.wav`, CC BY 4.0). Choose it when the App asks for the emotionless speech. |
| `Emotionless speech` | `speech-emotionless-2.wav` to `speech-emotionless-6.wav` | Five more read-speech clips of 7 s to 11 s (`Test/Data/Speech/clip1993.wav`, `clip3000.wav`, `clip2086.wav`, `clip3081.wav`, `clip2428.wav`, LibriSpeech, CC BY 4.0). The speech with emotion is as long as the speech you give: use these, not the short CREMA-D sentence, to hear what is said. |
| `Emotionless speech` | `cremad-1074-neutral.wav` | The same sentence ("It's eleven o'clock") spoken by the same actor with no emotion, from CREMA-D (`Test/Data/Speech/CREMA-D`, Open Database License): with the model utterances of the other folder it is the like-for-like emotionless speech, but it lasts only 2 s. |
| `Model utterances` | `model-anger.wav`, `model-sadness.wav`, `model-happiness.wav`, `model-fear.wav` | The same sentence ("It's eleven o'clock") spoken by one actor with four emotions, from CREMA-D (`Test/Data/Speech/CREMA-D`, Open Database License). Choose one when the App asks for the model whose prosody gives the emotion. |
