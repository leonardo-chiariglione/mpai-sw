"""The spectral speed detector of CAE-ARP (N-76): a CNN on the spectrogram of 1 s, after the Audio Analyzer of "From Tape to Code" (Bosi, Canazza,
Pretto et al., IEEE Access): spectrograms of 1 s (here 256 frequency bins x 124 frames), the classes right, double, half, four times, a quarter.
One network with five outputs (the paper first decides right or not, then which: here "right or not" is the first output against the four others).

  waveform 1 s, 16 kHz [B, 16000]
  -> DFT as a convolution (Hann 510 samples, hop 125) -> power, 256 bins (0-8 kHz, linear) x 124 frames -> log, the mean of the clip taken away
  -> 4 convolution blocks (16, 32, 64, 128 channels; 3x3, batch norm, ReLU, max-pool 2) -> mean over time -> 128 x 16 frequency bands
  -> dropout -> 128 -> 5 logits

The front end is in the ONNX graph: the C# side gives samples only. A WHOLE RECORDING is judged by adding the log-probabilities of its seconds
(the seconds with sound in them) - judge_recording() below, the same rule as TapeSpeedModel.Judge in C#.

Writes Test/Data/Music/speed-dataset/: speed.pt, TapeSpeedClassifier.onnx, speed-report.json, speed-train.log, speed-golden.json.
"""
import argparse
import json
import os
import sys
import time

import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import speed_sim as ss                      # noqa: E402

WIN, HOP = 510, 125
BINS = WIN // 2 + 1                         # 256
MIN_RMS = 0.003                             # a second quieter than this is not judged


class Frontend(nn.Module):
    def __init__(self):
        super().__init__()
        n = np.arange(WIN)
        window = 0.5 - 0.5 * np.cos(2 * np.pi * n / WIN)
        k = np.arange(BINS)[:, None]
        cos = np.cos(2 * np.pi * k * n / WIN) * window
        sin = -np.sin(2 * np.pi * k * n / WIN) * window
        self.register_buffer('kernel', torch.tensor(np.concatenate([cos, sin]), dtype=torch.float32).unsqueeze(1))

    def forward(self, wave):
        spec = F.conv1d(wave.unsqueeze(1), self.kernel, stride=HOP)
        re, im = spec[:, :BINS], spec[:, BINS:]
        logp = torch.log(re * re + im * im + 1e-6)
        logp = logp - logp.mean(dim=(1, 2), keepdim=True)
        return logp.unsqueeze(1)                                      # [B, 1, 256, 124]


def block(i, o):
    return nn.Sequential(nn.Conv2d(i, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(), nn.MaxPool2d(2))


class Speed(nn.Module):
    def __init__(self):
        super().__init__()
        self.front = Frontend()
        self.blocks = nn.Sequential(block(1, 16), block(16, 32), block(32, 64), block(64, 128))
        self.head = nn.Sequential(nn.Flatten(), nn.Dropout(0.3), nn.Linear(128 * 16, 128), nn.ReLU(), nn.Linear(128, len(ss.CLASSES)))

    def forward(self, wave):
        x = self.blocks(self.front(wave))                             # [B, 128, 16, 7]
        return self.head(x.mean(dim=3))


def logits_of(model, clips, batch=256):
    model.eval()
    out = []
    with torch.no_grad():
        for i in range(0, len(clips), batch):
            out.append(model(torch.tensor(clips[i:i + batch].astype(np.float32))).numpy())
    return np.concatenate(out)


def confusion(truth, pred, n=len(ss.CLASSES)):
    m = np.zeros((n, n), int)
    for t, p in zip(truth, pred):
        m[t, p] += 1
    return m


def judge_recording(model, wave):
    """The class of a whole recording: the seconds with sound (hop 1 s; the last second ends at the end), their log-probabilities added."""
    starts = [s for s in range(0, len(wave) - ss.CLIP + 1, ss.CLIP)]
    if len(wave) >= ss.CLIP and (len(wave) - ss.CLIP) % ss.CLIP:
        starts.append(len(wave) - ss.CLIP)
    clips = np.stack([wave[s:s + ss.CLIP] for s in starts]).astype(np.float32)
    loud = np.sqrt((clips ** 2).mean(axis=1)) > MIN_RMS
    if loud.any():
        clips = clips[loud]
    lg = logits_of(model, clips)
    logp = lg - np.log(np.exp(lg - lg.max(axis=1, keepdims=True)).sum(axis=1, keepdims=True)) - lg.max(axis=1, keepdims=True)
    total = logp.sum(axis=0)
    p = np.exp(total - total.max()); p /= p.sum()
    return int(np.argmax(total)), p, len(clips)


def summary(truth, pred, meta=None):
    m = confusion(truth, pred)
    out = {'n': int(len(truth)), 'accuracy': float(np.mean(np.array(truth) == np.array(pred))),
           'right_or_not_accuracy': float(np.mean((np.array(truth) == 0) == (np.array(pred) == 0))),
           'confusion_rows_truth_cols_answer': {ss.CLASSES[i]: {ss.CLASSES[j]: int(m[i, j]) for j in range(len(ss.CLASSES))} for i in range(len(ss.CLASSES))}}
    if meta is not None:
        for kind in ('music', 'speech'):
            idx = [i for i, x in enumerate(meta) if x['kind'] == kind]
            if idx:
                out['accuracy_' + kind] = float(np.mean([truth[i] == pred[i] for i in idx])); out['n_' + kind] = len(idx)
    return out


def export_onnx(model, path):
    """As train_tic.py: the package onnx is not installed in this venv and nothing is downloaded; the step of the exporter that needs it is skipped."""
    from torch.onnx._internal.torchscript_exporter import onnx_proto_utils
    onnx_proto_utils._add_onnxscript_fn = lambda proto, custom_opsets: proto
    model.eval()
    torch.onnx.export(model, torch.zeros(1, ss.CLIP), path, input_names=['waveform'], output_names=['logits'],
                      dynamic_axes={'waveform': {0: 'batch'}, 'logits': {0: 'batch'}}, opset_version=17, dynamo=False)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--epochs', type=int, default=24)
    ap.add_argument('--export-only', action='store_true')
    a = ap.parse_args()
    torch.manual_seed(20261206); np.random.seed(20261206)
    torch.set_num_threads(10)
    log = open(os.path.join(ss.OUT, 'speed-train.log'), 'a', encoding='utf-8')

    def say(*x):
        line = ' '.join(str(v) for v in x); print(line, flush=True); log.write(line + '\n'); log.flush()

    model = Speed()
    pt = os.path.join(ss.OUT, 'speed.pt')
    if not a.export_only:
        X = np.load(os.path.join(ss.OUT, 'train.npy')); M = json.load(open(os.path.join(ss.OUT, 'train.json'), encoding='utf-8'))
        V = np.load(os.path.join(ss.OUT, 'val.npy')); VM = json.load(open(os.path.join(ss.OUT, 'val.json'), encoding='utf-8'))
        y = np.array([m['cls'] for m in M]); vy = np.array([m['cls'] for m in VM])
        # speech is about a tenth of the clips: each speech clip is shown three times an epoch
        index = np.concatenate([np.arange(len(M))] + [np.array([i for i, m in enumerate(M) if m['kind'] == 'speech'])] * 2)
        say(f'--- {time.strftime("%Y-%m-%d %H:%M")} train {len(M)} clips ({len(index)} shown an epoch), val {len(VM)}; {sum(p.numel() for p in model.parameters())} parameters')
        opt = torch.optim.AdamW(model.parameters(), lr=1e-3, weight_decay=1e-3)
        steps = a.epochs * (len(index) // 64)
        sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=2e-3, total_steps=steps)
        best = -1
        for epoch in range(a.epochs):
            model.train(); t0 = time.time(); order = np.random.permutation(index); loss_sum = 0
            for b in range(len(order) // 64):
                ids = order[b * 64:(b + 1) * 64]
                xb = torch.tensor(X[ids].astype(np.float32)) * torch.empty(len(ids), 1).uniform_(0.5, 1.5)
                loss = F.cross_entropy(model(xb), torch.tensor(y[ids]), label_smoothing=0.05)
                opt.zero_grad(); loss.backward(); opt.step(); sched.step(); loss_sum += loss.item()
            vp = logits_of(model, V).argmax(axis=1); acc = float(np.mean(vp == vy))
            say(f'epoch {epoch + 1}/{a.epochs} loss {loss_sum / (len(order) // 64):.4f} val {acc:.4f} {time.time() - t0:.0f} s')
            if acc > best:
                best = acc; torch.save(model.state_dict(), pt)
        say(f'best val {best:.4f}')
    model.load_state_dict(torch.load(pt)); model.eval()

    report = {'classes': ss.CLASSES, 'factors': ss.FACTORS, 'note': 'TRAINED AND TESTED ON SIMULATED SPEED ERRORS (resampling) OF PUBLIC-DOMAIN/CC0 MUSIC AND OF SPEECH; NO REAL TAPE WAS USED.'}
    for which in ('val', 'test'):
        C = np.load(os.path.join(ss.OUT, which + '.npy')); CM = json.load(open(os.path.join(ss.OUT, which + '.json'), encoding='utf-8'))
        truth = [m['cls'] for m in CM]; pred = list(logits_of(model, C).argmax(axis=1))
        report['per_second_' + which] = summary(truth, pred, CM)
        say(which, 'per second', json.dumps({k: v for k, v in report['per_second_' + which].items() if 'confusion' not in k}))
    R = np.load(os.path.join(ss.OUT, 'recordings.npz')); RM = json.load(open(os.path.join(ss.OUT, 'recordings.json'), encoding='utf-8'))
    truth, pred, details = [], [], []
    for i, m in enumerate(RM):
        c, p, n = judge_recording(model, R[f'arr_{i}'].astype(np.float32))
        truth.append(m['cls']); pred.append(c)
        details.append({**m, 'answer': ss.CLASSES[c], 'probability': round(float(p[c]), 4), 'seconds_judged': n})
    report['whole_recording_test'] = summary(truth, pred, RM)
    report['whole_recording_test']['wrong'] = [d for d, t, q in zip(details, truth, pred) if t != q]
    say('whole recordings', json.dumps({k: v for k, v in report['whole_recording_test'].items() if k not in ('confusion_rows_truth_cols_answer', 'wrong')}))
    json.dump(report, open(os.path.join(ss.OUT, 'speed-report.json'), 'w', encoding='utf-8'), indent=1)

    onnx_path = os.path.join(ss.OUT, 'TapeSpeedClassifier.onnx')
    export_onnx(model, onnx_path)
    # golden clips for the C# test: one per class from the test set, with the logits PyTorch gives
    C = np.load(os.path.join(ss.OUT, 'test.npy')); CM = json.load(open(os.path.join(ss.OUT, 'test.json'), encoding='utf-8'))
    gold = []
    for c in range(len(ss.CLASSES)):
        i = next(k for k, m in enumerate(CM) if m['cls'] == c and m['kind'] == 'music')
        clip = np.clip(np.round(C[i].astype(np.float32) * 32768), -32768, 32767).astype(np.int16)
        lg = logits_of(model, (clip.astype(np.float32) / 32768)[None])[0]
        gold.append({'class': ss.CLASSES[c], 'samples': clip.tolist(), 'logits': [float(v) for v in lg]})
    json.dump(gold, open(os.path.join(ss.OUT, 'speed-golden.json'), 'w', encoding='utf-8'))
    say('exported', onnx_path, os.path.getsize(onnx_path), 'bytes')


if __name__ == '__main__':
    main()
