#!/usr/bin/env python3
"""Synthesises every sound of the game (effects and four cheerful music loops) into WAV files.
Usage: pip3 install --target .pylibs numpy; PYTHONPATH=.pylibs python3 tools/make_audio.py"""
import os, wave
import numpy as np

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = os.path.join(ROOT, 'Assets/Resources/Audio')
os.makedirs(OUT, exist_ok=True)
SR = 44100
rng = np.random.default_rng(7)


def write(name, x, stereo=False):
    x = np.asarray(x, dtype=np.float64)
    peak = np.max(np.abs(x)) or 1
    x = x / peak * .89
    data = (x * 32767).astype('<i2')
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(2 if stereo else 1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def t_(sec):
    return np.arange(int(sec * SR)) / SR


def env(n, a=.005, d=.2, s=0.0, sustain_t=0.0):
    t = np.arange(n) / SR
    e = np.minimum(1, t / max(a, 1e-4))
    rel = np.exp(-np.maximum(0, t - a - sustain_t) / max(d, 1e-4))
    return e * np.where(t < a + sustain_t, 1, rel) * (1 - s) + s * e


def note(f, sec, kind='pluck', vol=1.0):
    t = t_(sec)
    n = len(t)
    if kind == 'pluck':      # marimba-like
        x = np.sin(2 * np.pi * f * t) + .35 * np.sin(2 * np.pi * f * 4 * t) * np.exp(-t * 18)
        x *= env(n, .003, .28)
    elif kind == 'bell':
        x = np.sin(2 * np.pi * f * t) + .5 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t * 6) + .25 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-t * 10)
        x *= env(n, .002, .5)
    elif kind == 'bass':
        x = np.sin(2 * np.pi * f * t) + .3 * np.sin(2 * np.pi * f * 2 * t)
        x *= env(n, .01, .35)
    elif kind == 'pad':
        x = sum(np.sin(2 * np.pi * f * k * t + k) / k for k in (1, 2, 3)) * np.minimum(1, t / .08) * np.exp(-t * 1.2)
    elif kind == 'square':
        x = np.sign(np.sin(2 * np.pi * f * t)) * .4 * env(n, .002, .12)
    else:
        x = np.sin(2 * np.pi * f * t) * env(n, .005, .2)
    return x * vol


def mix(total, parts):
    out = np.zeros(int(total * SR) + SR)
    for start, x in parts:
        i = int(start * SR)
        out[i:i + len(x)] += x[:max(0, len(out) - i)]
    return out[:int(total * SR)]


def hz(m):
    return 440 * 2 ** ((m - 69) / 12)


# ---------------------------------------------------------------- effects
def effects():
    t = t_(.12)
    write('click', np.sin(2 * np.pi * 900 * t) * np.exp(-t * 60) + .3 * np.sin(2 * np.pi * 1800 * t) * np.exp(-t * 80))
    t = t_(.06)
    write('tick', np.sin(2 * np.pi * 1400 * t) * np.exp(-t * 90))
    t = t_(.25)
    noise = rng.standard_normal(len(t))
    write('pop', noise * np.exp(-t * 40) * .6 + np.sin(2 * np.pi * (300 + 900 * np.exp(-t * 30)) * t) * np.exp(-t * 18))
    write('collect', mix(.7, [(0, note(hz(76), .5, 'bell')), (.08, note(hz(79), .5, 'bell')), (.16, note(hz(84), .5, 'bell'))]))
    parts = [(i * .035, note(hz(84 + (i * 5) % 12), .25, 'bell', .5)) for i in range(10)]
    write('sparkle', mix(.7, parts))
    fan = [(0, note(hz(72), .3, 'square')), (.12, note(hz(76), .3, 'square')), (.24, note(hz(79), .3, 'square')), (.36, note(hz(84), .9, 'bell'))]
    fan += [(.36, note(hz(72), .9, 'pad', .5)), (.36, note(hz(76), .9, 'pad', .5))]
    write('success', mix(1.4, fan))
    write('coin', mix(.5, [(0, note(hz(83), .1, 'square')), (.07, note(hz(88), .4, 'square'))]))
    t = t_(.4)
    write('whoosh', rng.standard_normal(len(t)) * np.sin(np.pi * t / .4) ** 2 * .5)
    write('star', mix(.8, [(0, note(hz(88), .7, 'bell')), (.05, note(hz(95), .6, 'bell', .6))]))
    t = t_(.6)
    write('confetti', rng.standard_normal(len(t)) * np.exp(-t * 7) * .5 + mix(.6, [(0, note(hz(79), .4, 'bell', .5)), (.1, note(hz(84), .4, 'bell', .5))]))
    t = t_(.45)
    write('boing', np.sin(2 * np.pi * np.cumsum(220 + 380 * np.sin(np.pi * t / .45)) / SR) * np.exp(-t * 5))
    t = t_(1.0)
    write('tone', np.sin(2 * np.pi * 330 * t) * .7 + .3 * np.sin(2 * np.pi * 660 * t))   # loops cleanly at 330 Hz
    write('chest', mix(1.6, [(i * .1, note(hz(72 + s), .8, 'bell', .8)) for i, s in enumerate([0, 4, 7, 12, 16, 19])]))
    t = t_(.3)
    write('bump', np.sin(2 * np.pi * 110 * t) * np.exp(-t * 14) + rng.standard_normal(len(t)) * np.exp(-t * 30) * .2)
    write('ding', note(hz(91), .9, 'bell'))
    t = t_(.2)
    write('puff', rng.standard_normal(len(t)) * np.exp(-t * 25) * .5)
    write('connect', mix(.9, [(0, note(hz(67), .4, 'bell')), (.12, note(hz(74), .4, 'bell')), (.24, note(hz(79), .6, 'bell'))]))
    # engine: a warm hum with a soft flutter, loops cleanly over one second
    t = t_(1.0)
    hum = sum(np.sin(2 * np.pi * f * t) / (k + 1) for k, f in enumerate([80, 160, 240, 320, 400]))
    write('engine', hum * (1 + .25 * np.sin(2 * np.pi * 20 * t)) * .6)
    write('sticker', mix(1.2, [(0, note(hz(79), .4, 'bell')), (.1, note(hz(83), .4, 'bell')), (.2, note(hz(86), .4, 'bell')), (.3, note(hz(91), .8, 'bell'))]))


# ---------------------------------------------------------------- music loops: chords, bass, a melody, soft drums
PROG = {'menu': [(60, 'maj'), (67, 'maj'), (69, 'min'), (65, 'maj')],
        'garden': [(65, 'maj'), (60, 'maj'), (62, 'min'), (70, 'maj')],
        'road': [(62, 'maj'), (69, 'maj'), (71, 'min'), (67, 'maj')],
        'fair': [(67, 'maj'), (64, 'min'), (60, 'maj'), (62, 'maj')]}


def chord(root, q):
    return [root, root + (4 if q == 'maj' else 3), root + 7]


def song(name, bpm, seed, kind='pluck'):
    r = np.random.default_rng(seed)
    beat = 60 / bpm
    bars = 8
    total = bars * 4 * beat
    parts = []
    prog = PROG[name]
    scale = [0, 2, 4, 7, 9]
    for b in range(bars):
        root, q = prog[b % 4]
        cs = chord(root, q)
        t0 = b * 4 * beat
        for k in range(4):
            parts.append((t0 + k * beat, note(hz(root - 24), beat * .9, 'bass', .55)))
            for i, m in enumerate(cs):
                parts.append((t0 + k * beat + beat * .5, note(hz(m - 12 + (12 if i == 0 else 0)), beat * .45, 'pluck', .18)))
        # melody: two-bar phrases, repeated with a variation
        phrase = b % 2
        for k in range(8):
            if r.random() < .25 and k % 2:
                continue
            deg = scale[(k * 2 + phrase * 3 + int(r.integers(0, 3))) % 5]
            m = root + 12 + deg
            parts.append((t0 + k * beat * .5, note(hz(m), beat * .6, kind, .42)))
        # soft drums
        for k in range(4):
            tt = t_(.12)
            kick = np.sin(2 * np.pi * (60 + 80 * np.exp(-tt * 40)) * tt) * np.exp(-tt * 25) * .5
            parts.append((t0 + k * beat, kick))
            hat = rng.standard_normal(int(.04 * SR)) * np.exp(-np.arange(int(.04 * SR)) / SR * 90) * .08
            parts.append((t0 + k * beat + beat / 2, hat))
    x = mix(total, parts)
    # loop seam: let the tail wrap round to the start
    tail = int(.4 * SR)
    x[:tail] += np.concatenate([np.zeros(0), x[-tail:]]) * 0
    fade = np.ones(len(x)); fade[-int(.02 * SR):] = np.linspace(1, 0, int(.02 * SR)); fade[:int(.02 * SR)] = np.linspace(0, 1, int(.02 * SR))
    write('m_' + name, x * fade)


def main():
    # since 1.2 the effects and music are Kenney and OpenGameArt CC0 files (tools/fetch_assets.sh);
    # only the two continuous tones are made here: the trigger tone and the car engine
    t = t_(1.0)
    write('tone', np.sin(2 * np.pi * 330 * t) * .8 + .2 * np.sin(2 * np.pi * 660 * t))
    hum = sum(np.sin(2 * np.pi * f * t) / (k + 1) for k, f in enumerate([80, 160, 240, 320, 400]))
    write('engine', hum * (1 + .25 * np.sin(2 * np.pi * 20 * t)) * .6)


if __name__ == '__main__':
    main()
