# Files of the SME App

Offered by the MAS Service with the App (GET /Apps/SME/Files/...), fetched by the client when the person picks one.

- `emotionless/reading-1.wav` to `reading-6.wav`: read speech with no particular emotion, 7 s to 11 s, LibriSpeech clips (`Test/Data/Speech/clip251.wav`, `clip1993.wav`, `clip3000.wav`, `clip2086.wav`, `clip3081.wav`, `clip2428.wav`; CC BY 4.0), at 16 kHz. They are the emotionless speech the person may pick.
- `models/anger.wav`, `sadness.wav`, `happiness.wav`, `fear.wav`: the same sentence ("It's eleven o'clock") spoken by one actor (1074) with four emotions, from CREMA-D (`Test/Data/Speech/CREMA-D`, Open Database License). They are the model utterances the person may pick.
