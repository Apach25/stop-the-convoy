#!/usr/bin/env python3
"""Stop the Convoy sound design, fully synthesized (no third-party samples) -> Assets/Audio/*.wav.

SFX are mono 44.1 kHz; music layers are stereo, sample-exact loops (tails wrap around the loop point,
reverb is a circular convolution, so the loop is seamless). Deterministic: fixed seeds per variant.
Run: Tools/.venv/bin/python Tools/sfx.py [out_dir]
"""
import os, sys, wave
import numpy as np
from scipy import signal

SR = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Assets", "Audio")


# ------------------------------------------------------------------ building blocks

def t_axis(dur):
    return np.arange(int(dur * SR)) / SR

def env_exp(n, decay, attack=0.001):
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-5), 0, 1)
    return a * np.exp(-t / decay)

def noise(n, rng):
    return rng.standard_normal(n)

def brown(n, rng):
    b = np.cumsum(rng.standard_normal(n))
    b = signal.sosfilt(signal.butter(1, 20, "hp", fs=SR, output="sos"), b)
    return b / (np.max(np.abs(b)) + 1e-9)

def filt(x, kind, f, order=2):
    return signal.sosfilt(signal.butter(order, f, kind, fs=SR, output="sos"), x)

def sweep_lp(x, f0, f1, curve=3.0):
    """One-pole low-pass whose cutoff glides exponentially f0 -> f1 (time-varying, so a plain loop)."""
    n = len(x)
    k = np.linspace(0, 1, n) ** (1 / curve)
    fc = f0 * (f1 / f0) ** k
    a = 1 - np.exp(-2 * np.pi * fc / SR)
    y = np.empty(n); s = 0.0
    for i in range(n):
        s += a[i] * (x[i] - s)
        y[i] = s
    return y

def sine_sweep(dur, f0, f1, curve=4.0):
    n = int(dur * SR)
    k = np.linspace(0, 1, n)
    f = f1 + (f0 - f1) * np.exp(-k * curve)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)

def saw(f, n, phase=0.0):
    """Band-limited-ish saw (PolyBLEP) for a constant or per-sample frequency."""
    f = np.broadcast_to(np.asarray(f, float), (n,))
    dt = f / SR
    p = (phase + np.cumsum(dt)) % 1.0
    y = 2 * p - 1
    m = p < dt
    t = p[m] / dt[m]; y[m] -= t + t - t * t - 1
    m = p > 1 - dt
    t = (p[m] - 1) / dt[m]; y[m] -= t * t + t + t + 1
    return y

def square(f, n, duty=0.5):
    f = np.broadcast_to(np.asarray(f, float), (n,))
    p = np.cumsum(f / SR) % 1.0
    return np.where(p < duty, 1.0, -1.0)

def modal(n, freqs, decays, amps, rng=None):
    t = np.arange(n) / SR
    y = np.zeros(n)
    for f, d, a in zip(freqs, decays, amps):
        ph = rng.uniform(0, 2 * np.pi) if rng is not None else 0
        y += a * np.sin(2 * np.pi * f * t + ph) * np.exp(-t / d)
    return y

def place(dst, src, at):
    at = int(at)
    end = min(len(dst), at + len(src))
    if end > at: dst[at:end] += src[: end - at]

def fit(x, dur):
    n = int(dur * SR)
    return np.pad(x, (0, max(0, n - len(x))))[:n]

def fade_out(x, dur):
    n = min(len(x), int(dur * SR))
    x[-n:] *= np.linspace(1, 0, n) ** 2
    return x

def finish(x, peak_db=-1.0, drive=1.0, tail=0.01):
    if drive != 1.0:
        x = np.tanh(x / np.max(np.abs(x)) * drive)
    x = x - np.mean(x)
    x = fade_out(x, tail)
    x[: 16] *= np.linspace(0, 1, 16)
    return x / (np.max(np.abs(x)) + 1e-9) * 10 ** (peak_db / 20)

def write(name, x):
    x = np.asarray(x)
    stereo = x.ndim == 2
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(2 if stereo else 1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((data if not stereo else data.reshape(-1)).tobytes())
    print(f"{name:16s} {len(x)/SR:5.2f}s {'stereo' if stereo else 'mono'}")


# ------------------------------------------------------------------ weapons

def shot(seed):
    """Autocannon shot: transient crack + bandpassed blast + pitched thump + mechanical clack + short tail."""
    rng = np.random.default_rng(100 + seed)
    dur = 0.22; n = int(dur * SR); x = np.zeros(n)
    crack = filt(noise(n, rng), "hp", 2500) * env_exp(n, 0.004, 0.0003)
    blast = filt(noise(n, rng), "bandpass", [700 + 120 * seed, 3200], 2) * env_exp(n, 0.028, 0.0008)
    thump = sine_sweep(dur, 260 - 15 * seed, 85, 30) * env_exp(n, 0.05, 0.001)
    body = filt(noise(n, rng), "bandpass", [320, 950]) * env_exp(n, 0.035, 0.001)
    tail = filt(noise(n, rng), "lp", 520) * env_exp(n, 0.09, 0.004)
    x += 0.9 * crack + 1.4 * blast + 1.0 * thump + 1.3 * body + 0.7 * tail
    clack = modal(int(0.05 * SR), [3100 + 200 * seed, 4700, 6900], [0.012, 0.008, 0.005], [0.5, 0.35, 0.2], rng)
    place(x, clack, 0.028 * SR)
    return finish(x, -1.0, drive=2.2)

def hit(seed):
    """Bullet on vehicle armour: noise crack + inharmonic metal ring (different plate per variant)."""
    rng = np.random.default_rng(200 + seed)
    dur = 0.2; n = int(dur * SR)
    base = [1350, 1720, 1180][seed]
    ring = modal(n, [base, base * 2.31, base * 3.62, base * 5.1], [0.06, 0.035, 0.022, 0.012], [1, 0.6, 0.4, 0.25], rng)
    crack = filt(noise(n, rng), "bandpass", [1800, 9000]) * env_exp(n, 0.006, 0.0003)
    thud = sine_sweep(dur, 400, 120, 25) * env_exp(n, 0.02)
    return finish(0.7 * ring + 1.2 * crack + 0.6 * thud, -1.0, drive=1.6)

def casing(seed):
    """Brass casing bouncing on the deck: two little pings."""
    rng = np.random.default_rng(300 + seed)
    n = int(0.16 * SR); x = np.zeros(n)
    f = 5200 + 600 * seed
    for i, (at, a) in enumerate([(0.0, 1.0), (0.055 + 0.01 * seed, 0.45)]):
        p = modal(int(0.06 * SR), [f * (1 + 0.03 * i), f * 2.7], [0.018, 0.008], [1, 0.4], rng) * a
        place(x, p, at * SR)
    return finish(x, -3.0)


# ------------------------------------------------------------------ explosions

def explosion(seed):
    """Vehicle explosion: crack, sub boom, rumbling noise with closing filter, debris crackle. 4 sizes/flavours."""
    rng = np.random.default_rng(400 + seed)
    size = [1.0, 1.15, 0.9, 1.3][seed]
    dur = 1.5 * size + 0.3; n = int(dur * SR); x = np.zeros(n)
    crack = filt(noise(n, rng), "hp", 900) * env_exp(n, 0.012, 0.0005)
    boom = sine_sweep(dur, 95 / size, 30, 6) * env_exp(n, 0.35 * size, 0.002)
    body = sweep_lp(noise(n, rng), 5000, 180 / size, 2.2) * env_exp(n, 0.45 * size, 0.004)
    rumble = filt(brown(n, rng), "lp", 260) * env_exp(n, 0.8 * size, 0.03)
    crunch = filt(noise(n, rng), "bandpass", [260, 1400]) * env_exp(n, 0.16 * size, 0.003)
    x += 1.0 * crack + 1.4 * boom + 1.6 * body + 1.2 * rumble + 1.5 * crunch
    # Debris and crackle: sparse little impulses fading over the first second.
    for _ in range(int(26 * size)):
        at = rng.exponential(0.25 * size) + 0.04
        if at > dur - 0.1: continue
        m = int(rng.uniform(0.01, 0.04) * SR)
        f = rng.uniform(900, 4500)
        g = 0.5 * np.exp(-at / (0.5 * size)) * rng.uniform(0.3, 1)
        pop = modal(m, [f, f * 1.7], [0.006, 0.004], [1, 0.5], rng) + 0.6 * filt(noise(m, rng), "hp", 1500) * env_exp(m, 0.004)
        place(x, pop * g, at * SR)
    if seed == 3:   # the big one: secondary blast (fuel tank)
        place(x, 0.8 * sine_sweep(0.8, 70, 28, 5) * env_exp(int(0.8 * SR), 0.25), 0.22 * SR)
        place(x, 0.7 * sweep_lp(noise(int(0.8 * SR), rng), 3000, 200) * env_exp(int(0.8 * SR), 0.2), 0.22 * SR)
    return finish(x, -0.8, drive=2.6, tail=0.25)


# ------------------------------------------------------------------ core / alerts / UI

def core_hit():
    """Reactor takes damage: heavy metal impact + electric zap + falling power hum."""
    rng = np.random.default_rng(500)
    dur = 1.1; n = int(dur * SR); x = np.zeros(n)
    impact = modal(n, [144, 227, 350, 566, 915], [0.4, 0.3, 0.22, 0.15, 0.09], [1, 0.8, 0.6, 0.45, 0.3], rng)
    boom = sine_sweep(dur, 120, 38, 8) * env_exp(n, 0.25)
    crack = filt(noise(n, rng), "hp", 1200) * env_exp(n, 0.01, 0.0005)
    t = t_axis(dur)
    fz = 1800 * np.exp(-t * 6) + 90
    zap = np.sign(np.sin(2 * np.pi * np.cumsum(fz + 400 * np.sin(2 * np.pi * 47 * t)) / SR))
    gate = (rng.random(n // 300 + 1) > 0.35).repeat(300)[:n]
    zap = filt(zap * gate, "bandpass", [300, 5000]) * env_exp(n, 0.25, 0.004)
    hum = saw(np.linspace(120, 55, n), n) * env_exp(n, 0.5, 0.05)
    x += 1.4 * impact + 1.5 * boom + 0.8 * crack + 0.55 * zap + 0.25 * filt(hum, "lp", 900)
    return finish(x, -0.8, drive=2.0, tail=0.2)

def alarm():
    """Seamless 0.96 s loop: two-tone warning beep (A5 / E5), starts and ends in silence."""
    dur = 0.96; n = int(dur * SR); x = np.zeros(n)
    for i, (f, at) in enumerate([(880, 0.0), (659.25, 0.24)]):
        m = int(0.2 * SR)
        tone = square(f, m, 0.5) * 0.6 + np.sin(2 * np.pi * f * np.arange(m) / SR)
        e = np.minimum(1, np.arange(m) / (0.005 * SR)) * np.minimum(1, (m - np.arange(m)) / (0.02 * SR))
        place(x, filt(tone, "lp", 3500) * e, at * SR)
    return x / np.max(np.abs(x)) * 10 ** (-3 / 20)

def wave_horn():
    """Wave incoming: rising detuned brass swell + whoosh."""
    rng = np.random.default_rng(600)
    dur = 1.2; n = int(dur * SR); t = t_axis(dur)
    bend = 1 - 0.06 * np.exp(-t * 7)
    x = np.zeros(n)
    for f in (110, 164.81, 220, 277.18):   # A major-ish spread
        for d in (-0.4, 0.4):
            x += saw(f * bend * 2 ** (d / 12 / 4), n, rng.random())
    x = sweep_lp(x, 300, 4200, 0.6) * (np.minimum(1, t / 0.35) * np.exp(-np.maximum(0, t - 0.55) / 0.25))
    whoosh = sweep_lp(noise(n, rng), 200, 6000, 0.5) * np.sin(np.pi * np.clip(t / dur, 0, 1)) * 0.25
    return finish(x + whoosh, -2.0, drive=1.4, tail=0.1)

def click():
    n = int(0.09 * SR)
    t = np.arange(n) / SR
    x = np.sin(2 * np.pi * (1500 * t - 3000 * t * t)) * env_exp(n, 0.02, 0.0005)
    x += 0.4 * np.sin(2 * np.pi * 3000 * t) * env_exp(n, 0.008)
    return finish(x, -3.0)

def note_f(semi):   # semitones from A4
    return 440.0 * 2 ** (semi / 12)

def pluck(f, dur, bright=3500, decay=0.25, rng=None, kind="saw"):
    n = int(dur * SR)
    osc = saw(f, n, rng.random() if rng is not None else 0) if kind == "saw" else square(f, n, 0.3)
    return sweep_lp(osc, bright, f * 1.5, 1.5) * env_exp(n, decay, 0.002)

def win():
    """Victory stinger: rising A-major arpeggio into a bright held chord with sparkles (key of the music)."""
    rng = np.random.default_rng(700)
    dur = 3.0; n = int(dur * SR); x = np.zeros(n)
    arp = [0, 4, 7, 12, 16]   # A C# E A C#
    for i, s in enumerate(arp):
        place(x, 0.5 * pluck(note_f(s), 0.5, 5000, 0.18, rng), i * 0.09 * SR)
    chord_at = 0.48; m = n - int(chord_at * SR); t = np.arange(m) / SR
    ch = np.zeros(m)
    for s in (-12, 0, 4, 7, 12, 16, 19):
        for d in (-0.08, 0.08):
            ch += saw(note_f(s) * 2 ** (d / 12), m, rng.random())
    ch = filt(ch, "lp", 4500) * np.minimum(1, t / 0.03) * np.exp(-t / 1.1)
    place(x, 0.22 * ch, chord_at * SR)
    for i in range(14):   # sparkles
        at = chord_at + rng.uniform(0, 1.6)
        f = note_f(rng.choice([24, 28, 31, 36]))
        place(x, 0.15 * modal(int(0.4 * SR), [f, f * 2.01], [0.15, 0.06], [1, 0.3], rng), at * SR)
    kick = sine_sweep(0.4, 160, 45, 20) * env_exp(int(0.4 * SR), 0.12)
    place(x, 0.8 * kick, chord_at * SR)
    x = reverb_mono(x, 1.4, 0.25)
    return finish(x, -1.5, tail=0.4)

def lose():
    """Defeat stinger: A-minor chord that powers down (pitch + filter falling), final low boom."""
    rng = np.random.default_rng(800)
    dur = 3.0; n = int(dur * SR); t = t_axis(dur)
    drop = 2 ** (-np.clip(t - 0.5, 0, None) * 9 / 12 / 1.5)   # down ~9 semitones over the tail
    x = np.zeros(n)
    for s in (-24, -12, -9, -5, 0, 3):
        for d in (-0.12, 0.12):
            x += saw(note_f(s) * drop * 2 ** (d / 12), n, rng.random())
    x = sweep_lp(x, 3000, 160, 1.3) * np.minimum(1, t / 0.02) * np.exp(-t / 1.4)
    boom = np.zeros(n)
    place(boom, sine_sweep(1.6, 70, 25, 4) * env_exp(int(1.6 * SR), 0.6), 0.9 * SR)
    x = 0.25 * x + 0.9 * boom
    x = reverb_mono(x, 1.8, 0.3)
    return finish(x, -1.5, drive=1.3, tail=0.4)


# ------------------------------------------------------------------ reverb

def reverb_ir(seconds, rng, stereo=True):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    chans = []
    for c in range(2 if stereo else 1):
        ir = rng.standard_normal(n) * np.exp(-t * 6.9 / seconds)
        ir = filt(ir, "lp", 6000)
        ir[: int(0.012 * SR)] = 0   # pre-delay
        chans.append(ir / np.sqrt(np.sum(ir ** 2)))
    return chans

def reverb_mono(x, seconds, wet):
    rng = np.random.default_rng(9)
    ir = reverb_ir(seconds, rng, stereo=False)[0]
    y = signal.fftconvolve(x, ir)[: len(x)]
    return x + wet * y

def reverb_circular(x, seconds, wet, rng):
    """x: (n, 2). Circular convolution so the loop's reverb tail wraps into its start (seamless loop)."""
    n = len(x)
    out = x.copy()
    irs = reverb_ir(seconds, rng)
    for c in range(2):
        h = np.zeros(n); h[: len(irs[c])] = irs[c]
        out[:, c] += wet * np.real(np.fft.ifft(np.fft.fft(x[:, c]) * np.fft.fft(h)))
    return out


# ------------------------------------------------------------------ music

BPM = 124
BEAT = 60 / BPM
BARS = 16
LOOP_N = int(round(BARS * 4 * BEAT * SR))
# i - VI - III - VII in A minor, 2 bars each, twice: Am F C G | Am F C E(major V for lift)
PROG = [(0, "m"), (-4, "M"), (3, "M"), (-2, "M"), (0, "m"), (-4, "M"), (3, "M"), (-5, "M")]

def chord_tones(root, q):
    return [root, root + (3 if q == "m" else 4), root + 7]

def add_wrap(buf, src, at, pan=0.0):
    """Mix a mono src into the stereo loop buffer at sample `at`, wrapping past the end."""
    at = int(at) % LOOP_N
    gl, gr = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    i = 0
    while i < len(src):
        k = min(len(src) - i, LOOP_N - at)
        buf[at:at + k, 0] += src[i:i + k] * gl
        buf[at:at + k, 1] += src[i:i + k] * gr
        i += k; at = 0

def beat_pos(bar, beat):
    return (bar * 4 + beat) * BEAT * SR

def kick(rng):
    n = int(0.35 * SR)
    x = sine_sweep(0.35, 150, 46, 22) * env_exp(n, 0.16, 0.001)
    x += 0.4 * filt(noise(n, rng), "hp", 3000) * env_exp(n, 0.003)
    return np.tanh(x * 1.8)

def snare(rng):
    n = int(0.25 * SR)
    body = modal(n, [190, 330], [0.06, 0.04], [1, 0.6], rng)
    sn = filt(noise(n, rng), "bandpass", [1500, 9000]) * env_exp(n, 0.07, 0.001)
    return 0.6 * body + 1.0 * sn

def hat(rng, open_=False):
    n = int((0.25 if open_ else 0.06) * SR)
    return filt(noise(n, rng), "hp", 7500) * env_exp(n, 0.08 if open_ else 0.014, 0.0005)

def bass_note(semi, dur, rng):
    f = note_f(semi - 24)   # A2 region
    n = int(dur * SR)
    osc = saw(f, n, 0) + 0.5 * square(f / 2, n)
    y = sweep_lp(osc, 1400, 220, 1.2) * np.minimum(1, np.arange(n) / (0.003 * SR)) * np.minimum(1, (n - np.arange(n)) / (0.01 * SR))
    return np.tanh(y * 1.5)

def pad_chord(tones, dur, rng):
    n = int(dur * SR); t = np.arange(n) / SR
    l = np.zeros(n); r = np.zeros(n)
    for s in tones:
        for d, side in ((-0.1, 0), (0.1, 1), (0.0, 2)):
            v = saw(note_f(s - 12) * 2 ** (d / 12), n, rng.random())
            if side == 0: l += v
            elif side == 1: r += v
            else: l += 0.5 * v; r += 0.5 * v
    e = np.minimum(1, t / 0.4) * np.minimum(1, (dur - t) / 0.3)
    return filt(l, "lp", 1600) * e, filt(r, "lp", 1600) * e

def music():
    rng = np.random.default_rng(1000)
    base = np.zeros((LOOP_N, 2)); hot = np.zeros((LOOP_N, 2))
    k, sn = kick(rng), snare(rng)
    for bar in range(BARS):
        root, q = PROG[(bar // 2) % len(PROG)]
        tones = chord_tones(root, q)
        for b in range(4):
            add_wrap(base, 0.9 * k, beat_pos(bar, b))
            add_wrap(base, 0.22 * hat(rng), beat_pos(bar, b + 0.5), 0.3)
            if b in (1, 3): add_wrap(hot, 0.55 * sn, beat_pos(bar, b), -0.05)
            for s16 in (0.25, 0.75):
                add_wrap(hot, 0.12 * hat(rng), beat_pos(bar, b + s16), -0.35)
        if bar % 4 == 3: add_wrap(hot, 0.2 * hat(rng, True), beat_pos(bar, 3.5), 0.2)
        # Bass: driving 8ths on the root, octave jump on the last 8th of each bar.
        for e in range(8):
            semi = root + (12 if e == 7 else 0)
            add_wrap(base, 0.42 * bass_note(semi, BEAT * 0.45, rng), beat_pos(bar, e * 0.5))
        # Pad: one chord per 2 bars.
        if bar % 2 == 0:
            pl, pr = pad_chord(tones, BEAT * 8, rng)
            at = int(beat_pos(bar, 0))
            add_wrap(base, 0.07 * pl, at, -1); add_wrap(base, 0.07 * pr, at, 1)
        # Hot layer: 16th arp over the chord (up-down), pluck square.
        pattern = [0, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 1, 0, 2, 1, 3]
        notes = tones + [tones[0] + 12]
        for s in range(16):
            semi = notes[pattern[s]] + 12
            p = pluck(note_f(semi), BEAT * 0.5, 4200, 0.09, rng, "square")
            add_wrap(hot, 0.12 * p, beat_pos(bar, s * 0.25), 0.4 if s % 2 else -0.4)
        # Hot layer lead stab on beat 1 every 2 bars.
        if bar % 2 == 0:
            for s in tones:
                add_wrap(hot, 0.06 * pluck(note_f(s + 12), BEAT * 1.5, 2600, 0.35, rng), beat_pos(bar, 0), 0)
    base = reverb_circular(base, 1.2, 0.18, rng)
    hot = reverb_circular(hot, 1.5, 0.3, rng)
    # Shared gain so the two layers keep their relative balance; soft limit.
    g = 10 ** (-3 / 20) / max(np.max(np.abs(base + hot)), 1e-9)
    hot = hot * 1.7
    g = 10 ** (-1 / 20) / max(np.max(np.abs(base + hot)), 1e-9)
    return np.tanh(base * g * 1.1) / 1.1, np.tanh(hot * g * 1.1) / 1.1


if __name__ == "__main__":
    for i in range(3): write(f"shot_{i+1}", shot(i))
    for i in range(3): write(f"hit_{i+1}", hit(i))
    for i in range(2): write(f"casing_{i+1}", casing(i))
    for i in range(4): write(f"explosion_{i+1}", explosion(i))
    write("core_hit", core_hit())
    write("alarm_loop", alarm())
    write("wave_horn", wave_horn())
    write("ui_click", click())
    write("stinger_win", win())
    write("stinger_lose", lose())
    b, h = music()
    write("music_base", b)
    write("music_hot", h)
    print(f"music loop: {LOOP_N} samples = {LOOP_N/SR:.3f}s @ {BPM} BPM")
