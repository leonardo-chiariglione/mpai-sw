"""The voice engine of Neural Emotion Insertion: IndexTTS 2.5 (bilibili Model Use License), run from the C# AIM as a process.

One request a line on standard input, one answer a line on standard output, both JSON:
  {"wav": "in.wav", "text": "the words", "emotion": [8 numbers], "out": "out.wav"}  ->  {"ok": true} or {"ok": false, "error": "..."}
In place of "emotion", "model": "model.wav" and "alpha": 0..1 take the emotion from a recording.
The emotion is happy, angry, sad, afraid, disgusted, melancholic, surprised, calm. The model is loaded at the first request. With no request for IdleSeconds (argument 2)
the process ends and the graphics card is free again; the next request starts it anew. Argument 1: the folder of IndexTTS (code and checkpoints).
"""
import json, os, sys, threading

home = sys.argv[1]
idle = float(sys.argv[2]) if len(sys.argv) > 2 else 120.0
answers = sys.stdout
sys.stdout = sys.stderr                                   # what the model prints is not an answer
os.chdir(home)
sys.path.insert(0, home)

timer = None


def rest():
    global timer
    timer = threading.Timer(idle, lambda: os._exit(0))
    timer.daemon = True
    timer.start()


model = None
rest()
for line in sys.stdin:
    timer.cancel()
    try:
        request = json.loads(line)
        if model is None:
            from indextts.infer_v2_5 import IndexTTS2
            model = IndexTTS2(cfg_path="checkpoints/config.yaml", model_dir="checkpoints", use_bf16=True)
        model.infer(spk_audio_prompt=request["wav"], text=request["text"], lang="EN", output_path=request["out"], use_random=False,
                    **({"emo_audio_prompt": request["model"], "emo_alpha": request["alpha"]} if "model" in request else {"emo_vector": request["emotion"]}))
        answer = {"ok": os.path.isfile(request["out"]), "error": "no speech was made"}
    except Exception as e:
        answer = {"ok": False, "error": f"{type(e).__name__}: {e}"}
    answers.write(json.dumps(answer) + "\n")
    answers.flush()
    rest()
