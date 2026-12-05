# Recordings of a microphone array

Each folder holds `room.wav` (one channel for each microphone) and `array.json` (the Microphone Array Geometry), as Enhanced Audioconference Experience takes them. Thalia-web offers these folders to choose from.

The recordings are simulated: real voices placed around an array of six microphones in a noisy room, brought to a similar level, made with `EaeApp --demo <folder> --speech <clips>`.

| Folder | Voices (LibriSpeech clips of `Test/Data/Speech`) |
|---|---|
| two voices 1 | clip1272, clip1462 |
| two voices 2 | clip174, clip2086 |
| three voices | clip3536, clip2412, clip2902 |

The speech is from LibriSpeech (https://www.openslr.org/12), licence CC BY 4.0. It has been mixed with noise and placed in a simulated room.
