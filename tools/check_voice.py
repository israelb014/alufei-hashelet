#!/usr/bin/env python3
"""Transcribes the voice lines the phone's text to speech produced (tools: adb pull of files/tts) with whisper,
and lists how close each one is to the intended Hebrew. Usage: PYTHONPATH=.pylibs python3 tools/check_voice.py <dir>"""
import sys, os, re, difflib, wave
import numpy as np
from faster_whisper import WhisperModel
d = sys.argv[1]
lines = dict(l.rstrip('\n').split('\t', 1) for l in open(os.path.join(d, 'index.txt'), encoding='utf8') if '\t' in l)
model = WhisperModel(sys.argv[2] if len(sys.argv) > 2 else 'small', device='cpu', compute_type='int8')
norm = lambda s: re.sub(r'[^א-ת ]', '', s).replace('  ', ' ').strip()
for k in sorted(lines):
    f = os.path.join(d, k + '.wav')
    if not os.path.exists(f) or os.path.getsize(f) < 2000: print(k, 'MISSING', lines[k]); continue
    with wave.open(f) as w:
        rate, ch = w.getframerate(), w.getnchannels()
        a = np.frombuffer(w.readframes(w.getnframes()), dtype='<i2').astype(np.float32) / 32768
    if ch > 1: a = a.reshape(-1, ch).mean(axis=1)
    a = np.interp(np.arange(0, len(a), rate / 16000), np.arange(len(a)), a).astype(np.float32)
    segs, _ = model.transcribe(a, language='he', beam_size=5)
    heard = ' '.join(s.text for s in segs)
    r = difflib.SequenceMatcher(None, norm(lines[k]), norm(heard)).ratio()
    print(f"{k} {r:.2f} | {lines[k]} | heard: {heard.strip()}")
