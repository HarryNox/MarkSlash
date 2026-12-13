#!/usr/bin/env python3
"""Builds every sound effect and music loop of MarkSlash from scratch.

    python3 tools/sound/make_sounds.py              # all files into Assets/MarkSlash/Audio
    python3 tools/sound/make_sounds.py defeat_single stage_bgm
    python3 tools/sound/make_sounds.py --out /some/dir

Everything is synthesized here (oscillators, noise, envelopes, filters,
delay and reverb), so there are no third-party samples. Each sound draws its
noise from a generator seeded by its own name, so the same command always
writes the same files.

Needs Python 3, numpy, scipy and ffmpeg built with libvorbis.
"""

import argparse
import shutil
import subprocess
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile
from scipy.ndimage import minimum_filter1d, uniform_filter1d

SR = 44100
ROOT = Path(__file__).resolve().parents[2]
DEFAULT_OUT = ROOT / "Assets" / "MarkSlash" / "Audio"

# Loudness targets. One-shot effects share one level so that none jumps out;
# the drawing hiss is meant to sit far underneath everything else.
SFX_LUFS = -16.0        # max momentary loudness (400 ms window)
UI_LUFS = -22.0        # small, frequent cues sit lower
STROKE_LOOP_LUFS = -32.0
MUSIC_LUFS = -20.0      # integrated loudness
PEAK_CEILING_DB = -1.0  # true peak
OGG_QUALITY = "7"


# ---------------------------------------------------------------- basics

def n_of(seconds):
    return int(round(seconds * SR))


def times(n):
    return np.arange(n) / SR


def rng_for(name):
    return np.random.default_rng(zlib.crc32(name.encode("utf-8")))


def db(x):
    return 20.0 * np.log10(np.maximum(x, 1e-12))


def undb(d):
    return 10.0 ** (d / 20.0)


NOTE_INDEX = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(name):
    letter = name[0]
    rest = name[1:]
    shift = 0
    while rest and rest[0] in "#b":
        shift += 1 if rest[0] == "#" else -1
        rest = rest[1:]
    return 12 * (int(rest) + 1) + NOTE_INDEX[letter] + shift


def hz(note):
    m = midi(note) if isinstance(note, str) else note
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def at(sig, seconds, total=None):
    """Delays a signal by padding silence in front of it."""
    out = np.concatenate([np.zeros(n_of(seconds)), sig])
    if total is not None:
        out = fit(out, n_of(total))
    return out


def fit(sig, n):
    if len(sig) >= n:
        return sig[:n]
    return np.concatenate([sig, np.zeros(n - len(sig))])


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += fade(p, fade_out=0.008)
    return out


# ---------------------------------------------------------------- oscillators

def _blep(t, dt):
    out = np.zeros_like(t)
    m = t < dt
    x = t[m] / dt[m]
    out[m] = x + x - x * x - 1.0
    m = t > 1.0 - dt
    x = (t[m] - 1.0) / dt[m]
    out[m] = x * x + x + x + 1.0
    return out


def osc(shape, freq, n, phase=0.0):
    """Band-limited oscillator. freq may be a number or a per-sample array."""
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,)).astype(float)
    p = phase + np.concatenate([[0.0], np.cumsum(f[:-1])]) / SR
    if shape == "sine":
        return np.sin(2.0 * np.pi * p)
    t = p % 1.0
    dt = np.clip(np.abs(f) / SR, 1e-9, 0.5)
    if shape == "saw":
        return 2.0 * t - 1.0 - _blep(t, dt)
    if shape == "square":
        sq = np.where(t < 0.5, 1.0, -1.0)
        return sq + _blep(t, dt) - _blep((t + 0.5) % 1.0, dt)
    if shape == "tri":
        return 4.0 * np.abs(t - 0.5) - 1.0
    raise ValueError(shape)


def glide(f0, f1, n, tau):
    """Exponential pitch move from f0 towards f1."""
    t = times(n)
    return f1 + (f0 - f1) * np.exp(-t / tau)


def sweep_exp(f0, f1, n):
    return f0 * (f1 / f0) ** np.linspace(0.0, 1.0, n)


def fm_bell(freq, n, ratio=2.0, index=3.0, index_tau=0.15):
    t = times(n)
    idx = 0.4 + index * np.exp(-t / index_tau)
    mod = np.sin(2 * np.pi * freq * ratio * t)
    return np.sin(2 * np.pi * freq * t + idx * mod)


def supersaw(freq, n, rng, voices=5, detune_cents=14.0):
    out = np.zeros(n)
    spread = np.linspace(-1.0, 1.0, voices)
    for s in spread:
        f = freq * 2.0 ** (s * detune_cents / 1200.0)
        out += osc("saw", f, n, phase=rng.random())
    return out / np.sqrt(voices)


# ---------------------------------------------------------------- envelopes

def env_exp(n, tau, attack=0.001):
    t = times(n)
    e = np.exp(-t / tau)
    if attack > 0:
        e *= np.minimum(1.0, t / attack)
    return e


def adsr(n, a, d, s, r, gate):
    t = times(n)
    held = np.where(t < a, t / max(a, 1e-6), s + (1.0 - s) * np.exp(-(t - a) / max(d, 1e-6)))
    if gate < a:
        g_level = gate / max(a, 1e-6)
    else:
        g_level = s + (1.0 - s) * np.exp(-(gate - a) / max(d, 1e-6))
    rel = t >= gate
    held[rel] = g_level * np.exp(-(t[rel] - gate) / max(r, 1e-6))
    return held


def fade(sig, fade_in=0.0, fade_out=0.004):
    sig = np.array(sig, dtype=float, copy=True)
    n = sig.shape[-1]
    a = min(n_of(fade_in), n)
    if a > 0:
        sig[..., :a] *= np.linspace(0.0, 1.0, a)
    b = min(n_of(fade_out), n)
    if b > 0:
        sig[..., -b:] *= np.linspace(1.0, 0.0, b)
    return sig


# ---------------------------------------------------------------- filters

def filt(x, kind, fc, order=2):
    sos = signal.butter(order, fc, btype=kind, fs=SR, output="sos")
    return signal.sosfilt(sos, x, axis=-1)


def _biquad(kind, fc, q):
    w = 2.0 * np.pi * fc / SR
    c, s = np.cos(w), np.sin(w)
    alpha = s / (2.0 * q)
    if kind == "lp":
        b = [(1 - c) / 2, 1 - c, (1 - c) / 2]
    elif kind == "hp":
        b = [(1 + c) / 2, -(1 + c), (1 + c) / 2]
    elif kind == "bp":
        b = [alpha, 0.0, -alpha]
    else:
        raise ValueError(kind)
    a = [1 + alpha, -2 * c, 1 - alpha]
    return np.array(b) / a[0], np.array(a) / a[0]


def vfilt(x, kind, fc, q=0.707, stages=1, block=64):
    """Biquad whose cutoff follows a per-sample curve (updated every block)."""
    n = x.shape[-1]
    fc = np.clip(np.broadcast_to(np.asarray(fc, dtype=float), (n,)), 20.0, SR * 0.45)
    y = np.array(x, dtype=float, copy=True)
    for _ in range(stages):
        src = y
        y = np.empty_like(src)
        zi = np.zeros(src.shape[:-1] + (2,))
        for i in range(0, n, block):
            b, a = _biquad(kind, fc[i], q)
            y[..., i:i + block], zi = signal.lfilter(b, a, src[..., i:i + block], axis=-1, zi=zi)
    return y


def noise(n, rng):
    return rng.standard_normal(n)


# ---------------------------------------------------------------- effects

def reverb_ir(seconds, rng, damp_hz=3000.0, predelay=0.012):
    n = n_of(seconds)
    t = times(n)
    rt = seconds * 0.8
    lo = filt(noise(n, rng), "lowpass", damp_hz) * np.exp(-6.9 * t / rt)
    hi = filt(noise(n, rng), "highpass", damp_hz) * np.exp(-6.9 * t / (rt * 0.45))
    ir = (lo + 0.6 * hi) * np.minimum(1.0, t / 0.004)
    for _ in range(6):
        k = rng.integers(n_of(0.004), n_of(0.045))
        ir[k] += rng.choice([-1.0, 1.0]) * rng.uniform(0.6, 1.4) * 6.0
    ir = np.concatenate([np.zeros(n_of(predelay)), ir])
    return ir / np.sqrt(np.sum(ir ** 2))


def reverb(x, seconds, mix_amt, rng, damp_hz=3000.0):
    ir = reverb_ir(seconds, rng, damp_hz)
    wet = signal.fftconvolve(x, ir)
    return mix(x, wet * mix_amt)


def echo(x, delay, feedback, count, lp_hz=4000.0):
    d = n_of(delay)
    out = np.concatenate([x, np.zeros(d * count)])
    tap = x
    for k in range(1, count + 1):
        tap = filt(tap, "lowpass", lp_hz, order=1) * feedback
        out[d * k:d * k + len(tap)] += tap
    return out


def drive(x, amount):
    return np.tanh(x * amount) / np.tanh(amount)


def crush(x, hold):
    """Sample-and-hold for a short digital glitch."""
    idx = (np.arange(len(x)) // hold) * hold
    return x[idx]


# ---------------------------------------------------------------- loudness

def _k_weight(x):
    # ITU-R BS.1770 pre-filter, rebuilt for 44.1 kHz.
    f0, g, q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    k = np.tan(np.pi * f0 / SR)
    vh = 10 ** (g / 20)
    vb = vh ** 0.4996667741545416
    a0 = 1 + k / q + k * k
    b = [(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0]
    a = [1.0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]
    y = signal.lfilter(b, a, x, axis=-1)
    f0, q = 38.13547087602444, 0.5003270373238773
    k = np.tan(np.pi * f0 / SR)
    a0 = 1 + k / q + k * k
    b = [1.0, -2.0, 1.0]
    a = [1.0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]
    return signal.lfilter(b, a, y, axis=-1)


def _block_powers(x, block, step):
    x = np.atleast_2d(x)
    y = _k_weight(x)
    n = y.shape[-1]
    if n < block:
        y = np.pad(y, ((0, 0), (0, block - n)))
        n = block
    sq = np.concatenate([np.zeros((y.shape[0], 1)), np.cumsum(y ** 2, axis=-1)], axis=-1)
    starts = np.arange(0, n - block + 1, step)
    p = (sq[:, starts + block] - sq[:, starts]) / block
    return p.sum(axis=0)


def lufs_integrated(x):
    p = _block_powers(x, n_of(0.4), n_of(0.1))
    lk = -0.691 + 10 * np.log10(np.maximum(p, 1e-20))
    p = p[lk > -70]
    if len(p) == 0:
        return -np.inf
    rel = -0.691 + 10 * np.log10(p.mean()) - 10
    lk = -0.691 + 10 * np.log10(p)
    p = p[lk > rel]
    return -0.691 + 10 * np.log10(p.mean())


def lufs_momentary_max(x):
    p = _block_powers(x, n_of(0.4), n_of(0.01))
    return -0.691 + 10 * np.log10(max(p.max(), 1e-20))


def true_peak(x):
    up = signal.resample_poly(np.atleast_2d(x), 4, 1, axis=-1)
    return max(np.abs(up).max(), np.abs(x).max())


def limit(x, ceiling, lookahead=0.003):
    """Brick-wall gain riding so that |x| never goes over the ceiling."""
    la = max(1, n_of(lookahead))
    level = np.max(np.abs(np.atleast_2d(x)), axis=0)
    need = np.minimum(1.0, ceiling / np.maximum(level, 1e-12))
    g = minimum_filter1d(need, size=2 * la + 1, mode="nearest")
    g = uniform_filter1d(g, size=la, mode="nearest")
    return x * g, db(g.min())


def finish_sfx(x, target, trim_db=-62.0):
    """Removes DC, sets loudness, keeps the true peak under the ceiling."""
    x = filt(x, "highpass", 25.0)
    ceiling = undb(PEAK_CEILING_DB)
    gain = undb(target - lufs_momentary_max(x))
    for _ in range(8):
        y = x * gain
        reduction = 0.0
        if true_peak(y) > ceiling:
            y, reduction = limit(y, ceiling * 0.94)
        error = target - lufs_momentary_max(y)
        if abs(error) < 0.05:
            break
        gain *= undb(error)
    tp = true_peak(y)
    if tp > ceiling:
        y *= ceiling / tp
    x = y
    loud = np.nonzero(np.abs(x) > undb(trim_db))[0]
    end = min(len(x), (loud[-1] + n_of(0.01)) if len(loud) else len(x))
    x = fade(x[:end], fade_out=0.006)
    return x, reduction


# ---------------------------------------------------------------- effect parts

def tick(rng, dur=0.004, hp=2500.0):
    n = n_of(dur + 0.01)
    return filt(noise(n, rng), "highpass", hp) * env_exp(n, dur / 3.0, attack=0.0002)


def sparkle(rng, dur, count, lo, hi, tau=0.05, start=0.0):
    """Many short high pings that fade out: the sound of light shards."""
    n = n_of(start + dur + 0.25)
    out = np.zeros(n)
    for i in range(count):
        when = start + dur * (rng.random() ** 1.8)
        f = rng.uniform(lo, hi)
        m = n_of(tau * 5)
        ping = osc("sine", glide(f * 1.08, f, m, 0.01), m) * env_exp(m, tau * rng.uniform(0.6, 1.4), attack=0.0006)
        ping += 0.3 * osc("sine", f * 2.01, m) * env_exp(m, tau * 0.4, attack=0.0006)
        amp = (1.0 - when / (start + dur + 1e-9)) ** 1.2 * rng.uniform(0.5, 1.0)
        k = n_of(when)
        out[k:k + m] += amp * fade(ping, fade_out=0.01)[:n - k]
    return out


def thump(f0, f1, tau_pitch, tau_amp, dur):
    n = n_of(max(dur, tau_amp * 7))
    return fade(osc("sine", glide(f0, f1, n, tau_pitch), n) * env_exp(n, tau_amp, attack=0.0008), fade_out=0.02)


def zap(rng, f0, f1, dur, tau, shape="saw", bright=9000.0):
    n = n_of(dur)
    f = glide(f0, f1, n, dur / 3.5)
    body = 0.6 * osc(shape, f, n) + 0.4 * osc(shape, f * 1.007, n, phase=0.3)
    body = vfilt(body, "lp", glide(bright, 900.0, n, dur / 3.0), q=1.2)
    return fade(body * env_exp(n, tau, attack=0.0008), fade_out=0.02)


def crack(rng, dur, lo, hi, tau):
    n = n_of(max(dur, tau * 7))
    return fade(filt(noise(n, rng), "bandpass", (lo, hi)) * env_exp(n, tau, attack=0.0003), fade_out=0.01)


def metal(rng, f, dur, tau, partials=(1.0, 2.76, 5.40, 8.93), bright=1.0):
    n = n_of(max(dur, tau * 8))
    out = np.zeros(n)
    for i, r in enumerate(partials):
        amp = (0.8 ** i) * (bright if i else 1.0)
        out += amp * osc("sine", f * r * (1 + 0.002 * rng.standard_normal()), n, phase=rng.random()) \
            * env_exp(n, tau / (1 + 0.6 * i), attack=0.0005)
    return fade(out, fade_out=0.02)


def chime(f, dur, tau=0.35, ratio=2.0, index=2.5):
    n = n_of(max(dur, tau * 8))
    body = fm_bell(f, n, ratio=ratio, index=index, index_tau=0.08)
    body += 0.25 * osc("sine", f * 2.0, n) * env_exp(n, tau * 0.4)
    return fade(body * env_exp(n, tau, attack=0.001), fade_out=0.02)


def pluck_tone(f, dur, rng, tau=0.2, bright=5000.0):
    n = n_of(max(dur, tau * 7))
    body = osc("saw", f, n, phase=rng.random()) + osc("saw", f * 1.004, n, phase=rng.random())
    body = vfilt(body, "lp", 300 + bright * env_exp(n, tau * 0.5, attack=0.0), q=0.9)
    return fade(0.5 * body * env_exp(n, tau, attack=0.002), fade_out=0.02)


# ---------------------------------------------------------------- effects list

def sfx_stroke_start(rng):
    n = n_of(0.18)
    ping = osc("sine", glide(2600, 2200, n, 0.02), n) * env_exp(n, 0.018, attack=0.0008)
    air = filt(noise(n, rng), "bandpass", (3000, 9000)) * env_exp(n, 0.035, attack=0.004)
    return mix(0.7 * ping, 0.5 * air, 0.2 * tick(rng, 0.002, 5000))


def sfx_stroke_loop(rng):
    # Two seconds that wrap around: every LFO completes whole cycles.
    n = n_of(2.0)
    t = times(n)
    base = noise(n, rng)
    twice = np.concatenate([base, base])
    band = filt(twice, "bandpass", (2500, 7000))[n:]
    shimmer = 0.75 + 0.25 * np.sin(2 * np.pi * 3.0 * t) * np.sin(2 * np.pi * 0.5 * t + 1.0)
    hum = 0.15 * (np.sin(2 * np.pi * 880 * t) + 0.6 * np.sin(2 * np.pi * 1320 * t)) \
        * (0.6 + 0.4 * np.sin(2 * np.pi * 2.0 * t))
    return band * shimmer + hum


def sfx_recognize_success(rng):
    a = chime(hz("E6"), 0.25, tau=0.05, index=1.2)
    b = chime(hz("B6"), 0.45, tau=0.12, index=1.2)
    s = mix(0.8 * a, at(0.9 * b, 0.055))
    s = mix(s, 0.25 * sparkle(rng, 0.15, 6, 5000, 9000, tau=0.03, start=0.05))
    return reverb(s, 0.6, 0.18, rng)


def sfx_recognize_fail(rng):
    n = n_of(0.16)
    out = np.zeros(n_of(0.4))
    for i, f in enumerate((196.0, 165.0)):
        body = osc("square", f, n) + 0.5 * osc("saw", f * 1.01, n)
        body = fade(filt(body, "lowpass", 1400) * adsr(n, 0.004, 0.05, 0.6, 0.015, 0.09), fade_out=0.01)
        k = n_of(0.12 * i)
        out[k:k + n] += body
    return drive(out * 1.5, 1.5)


def defeat_core(rng, weight):
    """Shared hit: click, falling zap, sub punch, crunch and a spray of shards."""
    zap_len = 0.16 + 0.08 * weight
    parts = [
        1.0 * tick(rng, 0.003, 3000),
        0.9 * zap(rng, 1700, 160, zap_len, 0.05 + 0.03 * weight, shape="square"),
        0.6 * zap(rng, 2550, 240, zap_len, 0.04 + 0.02 * weight, shape="saw"),
        (0.9 + 0.3 * weight) * thump(190, 48, 0.025, 0.07 + 0.05 * weight, 0.4),
        0.55 * crack(rng, 0.15, 2500, 9000, 0.025 + 0.02 * weight),
        0.45 * sparkle(rng, 0.25 + 0.25 * weight, int(10 + 16 * weight), 3000, 9500,
                       tau=0.04, start=0.01),
    ]
    return drive(mix(*parts), 1.3)


def sfx_defeat_single(rng):
    return reverb(defeat_core(rng, 0.0), 0.7, 0.14, rng)


def sfx_defeat_multi(rng):
    core = defeat_core(rng, 1.0)
    second = defeat_core(rng, 0.4)
    boom = 0.7 * filt(noise(n_of(0.6), rng), "lowpass", 900) * env_exp(n_of(0.6), 0.12, attack=0.002)
    s = mix(core, at(0.6 * second, 0.045), boom)
    return reverb(s, 1.1, 0.2, rng)


COMBO_STEPS = ["C5", "D5", "E5", "G5", "A5", "C6", "D6", "E6"]


def sfx_combo(step):
    def make(rng):
        f = hz(COMBO_STEPS[step])
        lift = step / (len(COMBO_STEPS) - 1)
        bell = chime(f, 0.7, tau=0.18 + 0.08 * lift, ratio=2.0, index=2.0)
        pl = pluck_tone(f, 0.5, rng, tau=0.12, bright=6000)
        parts = [bell, 0.5 * pl, 0.3 * tick(rng, 0.002, 4000)]
        if step >= 3:
            parts.append(0.35 * at(chime(f * 1.5, 0.6, tau=0.15, index=1.5), 0.03))
        if step >= 5:
            parts.append(0.3 * at(chime(f * 2.0, 0.6, tau=0.15, index=1.2), 0.06))
        parts.append((0.15 + 0.2 * lift) * sparkle(rng, 0.2 + 0.2 * lift, int(4 + 10 * lift),
                                                   5000, 10000, tau=0.03, start=0.02))
        s = mix(*parts)
        return echo(reverb(s, 0.8, 0.15, rng), 0.11, 0.25, 2, lp_hz=5000)
    return make


def sfx_armor_break(stage):
    def make(rng):
        base = (620.0, 820.0, 1040.0)[stage]
        parts = [
            0.9 * tick(rng, 0.002, 3500),
            0.9 * metal(rng, base, 0.6, 0.16 + 0.04 * stage, bright=0.6 + 0.2 * stage),
            0.7 * crack(rng, 0.12, 1800, 7000, 0.02 + 0.006 * stage),
            0.55 * thump(260, 90, 0.015, 0.05, 0.25),
        ]
        if stage >= 1:
            for i in range(2 + 3 * stage):
                parts.append(0.4 * at(tick(rng, 0.002, 2500), 0.012 + 0.018 * i * rng.uniform(0.6, 1.3)))
        if stage == 2:
            parts.append(0.6 * sparkle(rng, 0.45, 28, 2500, 9500, tau=0.05, start=0.02))
            parts.append(0.6 * thump(140, 50, 0.02, 0.12, 0.45))
        return reverb(drive(mix(*parts), 1.4), 0.6 + 0.2 * stage, 0.14, rng)
    return make


def sfx_damage(rng):
    n = n_of(0.9)
    buzz = 0.6 * osc("saw", glide(320, 70, n, 0.12), n) + 0.4 * osc("square", glide(330, 72, n, 0.12), n)
    buzz = filt(buzz, "lowpass", 2600) * env_exp(n, 0.13, attack=0.001)
    # Crushed for the first 0.22 s, then eased back to the clean signal.
    blend = np.clip((times(n) - 0.2) / 0.04, 0, 1)
    buzz = crush(buzz, 9) * (1 - blend) + buzz * blend
    s = mix(
        0.8 * tick(rng, 0.003, 1500),
        1.0 * thump(150, 38, 0.03, 0.14, 0.5),
        0.7 * fade(buzz, fade_out=0.02),
        0.5 * filt(noise(n_of(0.3), rng), "lowpass", 3200) * env_exp(n_of(0.3), 0.06, attack=0.001),
    )
    return reverb(drive(s, 2.2), 0.5, 0.1, rng)


def sfx_boss_appear(rng):
    total = 5.0
    n = n_of(total)
    t = times(n)
    drone = supersaw(hz("A1"), n, rng, voices=5, detune_cents=18) \
        + 0.7 * supersaw(hz("E2"), n, rng, voices=5, detune_cents=18) \
        + 0.5 * osc("sine", hz("A0"), n)
    cutoff = 150 + 2800 * np.clip(t / 2.3, 0, 1) ** 2
    drone = vfilt(drone, "lp", cutoff, q=2.0, stages=2)
    swell = np.clip(t / 2.3, 0, 1) ** 1.5
    after = np.exp(-np.clip(t - 2.3, 0, None) / 0.5)
    drone = fade(drone * swell * after * 0.6, fade_out=0.05)
    alarm = np.zeros(n)
    for i in range(6):
        m = n_of(0.16)
        f = 880.0 if i % 2 == 0 else 698.5
        beep = osc("square", f, m) * adsr(m, 0.005, 0.05, 0.7, 0.02, 0.14)
        k = n_of(0.2 + 0.3 * i)
        alarm[k:k + m] += fade(filt(beep, "lowpass", 3500), fade_out=0.01) * (0.35 + 0.08 * i)
    riser = filt(noise(n, rng), "bandpass", (800, 6000)) * np.clip(t / 2.3, 0, 1) ** 3 \
        * np.clip((2.3 - t) / 0.02, 0, 1) * 0.5
    hit_at = 2.3
    impact = mix(
        1.0 * tick(rng, 0.004, 1200),
        1.4 * thump(110, 32, 0.05, 0.5, 1.3),
        0.8 * filt(noise(n_of(1.2), rng), "lowpass", 2500) * env_exp(n_of(1.2), 0.25, attack=0.002),
        0.5 * metal(rng, 110.0, 1.3, 0.6, bright=0.8),
    )
    s = mix(drone, alarm, riser, at(drive(impact, 1.8), hit_at))
    return reverb(s, 2.2, 0.25, rng)


def sfx_boss_hit(rng):
    s = mix(
        1.0 * tick(rng, 0.003, 2000),
        0.9 * metal(rng, 180.0, 0.7, 0.22, bright=0.9),
        1.1 * thump(130, 42, 0.03, 0.12, 0.5),
        0.6 * crack(rng, 0.2, 900, 5000, 0.04),
        0.5 * zap(rng, 900, 120, 0.25, 0.08, shape="square", bright=5000),
        0.3 * sparkle(rng, 0.2, 8, 2500, 7000, tau=0.04),
    )
    return reverb(drive(s, 1.6), 0.9, 0.16, rng)


def sfx_boss_defeat(rng):
    n = n_of(2.4)
    t = times(n)
    rumble = fade(vfilt(noise(n, rng), "lp", 200 + 7000 * np.exp(-t / 0.35), q=0.8, stages=2)
                  * env_exp(n, 0.7, attack=0.002), fade_out=0.3)
    blasts = [mix(1.2 * thump(120, 28, 0.06, 0.6, 1.8), 1.2 * rumble)]
    for when, size in ((0.22, 0.6), (0.45, 0.5), (0.72, 0.45)):
        blasts.append(at(size * defeat_core(rng, 1.0), when))
    # A bright chord rising out of the smoke.
    chord = np.zeros(n_of(4.5))
    for i, note in enumerate(("E5", "G#5", "B5", "E6", "G#6", "B6")):
        c = chime(hz(note), 2.0, tau=0.7, index=1.4)
        k = n_of(0.9 + 0.07 * i)
        chord[k:k + len(c)] += 0.32 * fade(c[: len(chord) - k], fade_out=0.05)
    pad = supersaw(hz("E4"), n_of(2.4), rng) + supersaw(hz("B4"), n_of(2.4), rng)
    pad = filt(pad, "lowpass", 2500) * adsr(n_of(2.4), 0.4, 0.5, 0.8, 0.6, 1.5) * 0.12
    s = mix(drive(mix(*blasts), 1.8), chord, at(pad, 0.9),
            0.5 * sparkle(rng, 1.4, 60, 3000, 10000, tau=0.06, start=0.9))
    return reverb(s, 2.6, 0.3, rng)


def sfx_stage_clear(rng):
    step = 0.085
    notes = ("C5", "E5", "G5", "C6", "E6")
    s = np.zeros(n_of(3.0))
    for i, note in enumerate(notes):
        p = mix(pluck_tone(hz(note), 0.4, rng, tau=0.12, bright=7000), 0.6 * chime(hz(note), 0.4, tau=0.1, index=1.5))
        k = n_of(step * i)
        s[k:k + len(p)] += 0.6 * fade(p, fade_out=0.02)[: len(s) - k]
    hit_at = step * len(notes)
    m = n_of(2.2)
    pad = sum(supersaw(hz(x), m, rng) for x in ("C4", "G4", "C5", "D5", "E5"))
    pad = vfilt(pad, "lp", 900 + 3500 * env_exp(m, 0.4, attack=0.0), q=1.0) \
        * adsr(m, 0.01, 0.5, 0.6, 0.6, 1.2) * 0.12
    bells = sum(chime(hz(x), 2.0, tau=0.6, index=1.6) for x in ("C6", "E6", "G6")) * 0.3
    s = mix(s, at(mix(pad, bells, 0.5 * tick(rng, 0.003, 3000)), hit_at),
            0.35 * sparkle(rng, 0.9, 30, 4000, 10000, tau=0.05, start=hit_at))
    return echo(reverb(s, 1.6, 0.22, rng), 0.19, 0.22, 3, lp_hz=5000)


def sfx_star(index):
    def make(rng):
        root = ("C6", "E6", "G6")[index]
        f = hz(root)
        parts = [chime(f, 1.2, tau=0.35, index=2.2), 0.5 * pluck_tone(f, 0.5, rng, tau=0.1, bright=8000),
                 0.4 * tick(rng, 0.002, 4000)]
        if index >= 1:
            parts.append(0.45 * at(chime(f * 1.5, 1.0, tau=0.3, index=1.4), 0.07))
        if index >= 2:
            parts.append(0.4 * at(chime(f * 2.0, 1.0, tau=0.35, index=1.2), 0.14))
            parts.append(0.3 * at(chime(f * 2.52, 1.0, tau=0.35, index=1.0), 0.21))
        parts.append((0.2 + 0.15 * index) * sparkle(rng, 0.4 + 0.3 * index, 10 + 15 * index,
                                                    5000, 11000, tau=0.05, start=0.02))
        return echo(reverb(mix(*parts), 1.2, 0.2, rng), 0.15, 0.25, 3, lp_hz=6000)
    return make


def sfx_game_over(rng):
    notes = (("E5", 0.0, 0.3), ("C5", 0.28, 0.3), ("A4", 0.56, 0.3), ("F4", 0.84, 1.9))
    s = np.zeros(n_of(4.2))
    for i, (note, when, dur) in enumerate(notes):
        m = n_of(dur + 1.2)
        f = np.full(m, hz(note))
        if i == len(notes) - 1:
            # The last note sags like a tape slowing to a stop.
            tt = times(m)
            f = hz(note) * 2.0 ** (-np.clip(tt - 0.5, 0, None) ** 1.6 * 0.9)
        v = osc("saw", f, m, phase=rng.random()) + osc("saw", f * 1.006, m, phase=rng.random()) \
            + 0.5 * osc("square", f * 0.5, m)
        cutoff = 3000 * np.exp(-times(m) / (0.4 if i < 3 else 1.0)) + 250
        v = vfilt(v, "lp", cutoff, q=1.5) * adsr(m, 0.01, 0.2, 0.7, 0.3, dur)
        k = n_of(when)
        s[k:k + m] += 0.4 * fade(v, fade_out=0.05)[: len(s) - k]
    m = n_of(4.0)
    pad = (supersaw(hz("A3"), m, rng) + supersaw(hz("C4"), m, rng) + supersaw(hz("E4"), m, rng))
    pad = filt(pad, "lowpass", 1200) * adsr(m, 0.3, 1.0, 0.6, 0.8, 2.0) * 0.08
    s = mix(s, pad, 0.6 * thump(90, 35, 0.05, 0.4, 1.2))
    return reverb(s, 2.0, 0.28, rng)


def sfx_ui_button(rng):
    n = n_of(0.12)
    blip = osc("sine", glide(1050, 1560, n, 0.012), n) + 0.25 * osc("tri", glide(2100, 3120, n, 0.012), n)
    return mix(0.8 * blip * env_exp(n, 0.03, attack=0.0008), 0.25 * tick(rng, 0.0015, 4000))


def sfx_ui_back(rng):
    n = n_of(0.14)
    blip = osc("sine", glide(1400, 900, n, 0.02), n) + 0.25 * osc("tri", glide(2800, 1800, n, 0.02), n)
    return mix(0.8 * blip * env_exp(n, 0.035, attack=0.0008), 0.25 * tick(rng, 0.0015, 4000))


def sfx_transition(rng):
    n = n_of(0.75)
    t = times(n)
    shape = np.sin(np.pi * np.clip(t / 0.7, 0, 1)) ** 1.5
    centre = 400 * (16.0 ** np.sin(np.pi * 0.5 * np.clip(t / 0.45, 0, 1)))
    air = vfilt(noise(n, rng), "bp", centre, q=1.6, stages=2) * shape
    tone = osc("sine", 300 * 2 ** (2.5 * np.clip(t / 0.45, 0, 1)), n) * shape * 0.15
    return reverb(air + tone, 0.8, 0.15, rng)


def sfx_stage_start(rng):
    n = n_of(0.9)
    t = times(n)
    riser = vfilt(noise(n, rng), "bp", 500 * 16 ** (t / 0.9), q=2.0) * (t / 0.9) ** 2 * 0.5
    up = osc("saw", 220 * 4 ** (t / 0.9), n) * (t / 0.9) ** 3 * 0.15
    up = filt(up, "lowpass", 5000)
    hit = mix(defeat_core(rng, 0.3), 0.5 * chime(hz("E5"), 1.0, tau=0.3), 0.4 * chime(hz("B5"), 1.0, tau=0.3))
    return reverb(mix(riser + up, at(hit, 0.9)), 1.2, 0.2, rng)


SFX = {
    "stroke_start": (sfx_stroke_start, UI_LUFS),
    "stroke_loop": (sfx_stroke_loop, STROKE_LOOP_LUFS),
    "recognize_success": (sfx_recognize_success, SFX_LUFS),
    "recognize_fail": (sfx_recognize_fail, SFX_LUFS),
    "defeat_single": (sfx_defeat_single, SFX_LUFS),
    "defeat_multi": (sfx_defeat_multi, SFX_LUFS),
    **{f"combo_{i + 1:02d}": (sfx_combo(i), SFX_LUFS) for i in range(len(COMBO_STEPS))},
    **{f"armor_break_{i + 1}": (sfx_armor_break(i), SFX_LUFS) for i in range(3)},
    "damage": (sfx_damage, SFX_LUFS),
    "boss_appear": (sfx_boss_appear, SFX_LUFS),
    "boss_hit": (sfx_boss_hit, SFX_LUFS),
    "boss_defeat": (sfx_boss_defeat, SFX_LUFS),
    "stage_start": (sfx_stage_start, SFX_LUFS),
    "stage_clear": (sfx_stage_clear, SFX_LUFS),
    **{f"star_{i + 1}": (sfx_star(i), SFX_LUFS) for i in range(3)},
    "game_over": (sfx_game_over, SFX_LUFS),
    "ui_button": (sfx_ui_button, UI_LUFS),
    "ui_back": (sfx_ui_back, UI_LUFS),
    "transition": (sfx_transition, UI_LUFS),
}

LOOPING_SFX = {"stroke_loop"}


# ---------------------------------------------------------------- music

# Tempo and length in bars. Each tempo gives a whole number of samples per beat.
MUSIC_TEMPO = {
    "title_bgm": (100, 32),
    "stage_bgm": (126, 40),
    "boss_bgm": (150, 48),
}


class Song:
    """A loop of whole bars. Anything placed past the end wraps to the start,
    and the delay and reverb work on the loop as a circle, so the last sample
    leads straight into the first."""

    def __init__(self, name):
        bpm, bars = MUSIC_TEMPO[name]
        beat = SR * 60.0 / bpm
        assert abs(beat - round(beat)) < 1e-9, "pick a tempo with a whole number of samples per beat"
        self.name = name
        self.bpm = bpm
        self.beat = int(round(beat))
        self.bars = bars
        self.length = self.beat * 4 * bars
        self.rng = rng_for(name)
        self.buses = {}
        self.kicks = []

    def sec(self, beats):
        return beats * self.beat / SR

    def bus(self, name):
        if name not in self.buses:
            self.buses[name] = np.zeros((2, self.length))
        return self.buses[name]

    def put(self, bus, beat, sig, pan=0.0, gain=1.0):
        buf = self.bus(bus)
        sig = np.atleast_2d(sig)
        if sig.shape[0] == 1:
            left = np.cos((pan + 1) * np.pi / 4)
            right = np.sin((pan + 1) * np.pi / 4)
            sig = np.vstack([sig[0] * left, sig[0] * right]) * np.sqrt(2)
        sig = fade(sig * gain, fade_out=0.01)
        start = int(round(beat * self.beat)) % self.length
        pos = 0
        while pos < sig.shape[1]:
            k = (start + pos) % self.length
            take = min(self.length - k, sig.shape[1] - pos)
            buf[:, k:k + take] += sig[:, pos:pos + take]
            pos += take


def circular(fn, x, copies=2):
    """Runs a stateful process on the loop as if it had been playing forever."""
    n = x.shape[-1]
    tiled = np.concatenate([x] * copies, axis=-1)
    return fn(tiled)[..., (copies - 1) * n:copies * n]


def circ_reverb(x, seconds, rng, damp_hz=3500.0):
    n = x.shape[-1]
    out = np.empty_like(x)
    for ch in range(x.shape[0]):
        ir = reverb_ir(seconds, rng, damp_hz, predelay=0.02)
        assert len(ir) < n
        out[ch] = np.fft.irfft(np.fft.rfft(x[ch], n) * np.fft.rfft(ir, n), n)
    return out


def circ_echo(x, delay_samples, feedback, count, lp_hz=3500.0, pingpong=True):
    out = x.copy()
    tap = x
    for k in range(1, count + 1):
        tap = circular(lambda y: filt(y, "lowpass", lp_hz, order=1), tap) * feedback
        if pingpong:
            tap = tap[::-1]
        out += np.roll(tap, delay_samples * k, axis=-1)
    return out


def duck_curve(song, depth=0.55, release=0.16):
    n = song.length
    impulses = np.zeros(n)
    for b in song.kicks:
        impulses[int(round(b * song.beat)) % n] = 1.0
    m = n_of(release * 6)
    t = times(m)
    kernel = np.minimum(1.0, t / 0.004) * np.exp(-t / release)
    amount = np.fft.irfft(np.fft.rfft(impulses) * np.fft.rfft(kernel, n), n)
    return 1.0 - depth * np.clip(amount, 0.0, 1.0)


# --- instruments (mono, one note each)

def i_kick(rng, punch=1.0):
    n = n_of(0.42)
    t = times(n)
    f = 46 + 120 * np.exp(-t / 0.028)
    body = osc("sine", f, n) * (np.exp(-t / 0.2) * np.minimum(1, t / 0.0015))
    click = filt(noise(n_of(0.01), rng), "highpass", 3000) * env_exp(n_of(0.01), 0.0015, attack=0.0002)
    return drive(mix(body, 0.35 * punch * click), 1.6)


def i_snare(rng):
    n = n_of(0.32)
    tone = osc("sine", glide(240, 185, n, 0.03), n) * env_exp(n, 0.07, attack=0.0008)
    nz = filt(noise(n, rng), "bandpass", (1500, 9500)) * env_exp(n, 0.11, attack=0.0008)
    return drive(mix(0.7 * tone, 0.9 * nz), 1.4)


def i_clap(rng):
    n = n_of(0.35)
    t = times(n)
    nz = filt(noise(n, rng), "bandpass", (900, 5000))
    e = np.zeros(n)
    for k in range(3):
        e += np.exp(-np.clip(t - 0.011 * k, 0, None) / 0.006) * (t >= 0.011 * k)
    e += 0.6 * np.exp(-np.clip(t - 0.033, 0, None) / 0.1) * (t >= 0.033)
    return nz * e * 0.8


def i_hat(rng, open_=False):
    n = n_of(0.35 if open_ else 0.08)
    metal_ = sum(osc("square", f, n) for f in (3527, 4130, 5236, 6113, 7362, 8219)) / 6
    nz = filt(noise(n, rng) + 0.6 * metal_, "highpass", 7000)
    return nz * env_exp(n, 0.12 if open_ else 0.018, attack=0.0005) * 0.6


def i_crash(rng):
    n = n_of(4.5)
    nz = filt(noise(n, rng), "highpass", 4000) + 0.3 * filt(noise(n, rng), "bandpass", (1500, 4000))
    return nz * env_exp(n, 0.7, attack=0.002) * 0.45


def i_tom(rng, f):
    n = n_of(0.4)
    return osc("sine", glide(f * 1.6, f, n, 0.04), n) * env_exp(n, 0.14, attack=0.001) \
        + 0.15 * filt(noise(n, rng), "bandpass", (300, 3000)) * env_exp(n, 0.03)


def i_bass(rng, f, dur, bright=1.0, dist=1.0):
    n = n_of(dur + 0.06)
    body = osc("saw", f, n, phase=rng.random()) + 0.6 * osc("square", f * 0.5, n) \
        + 0.4 * osc("sine", f * 0.5, n)
    cutoff = 180 + bright * 1600 * env_exp(n, 0.07, attack=0.0)
    body = vfilt(body, "lp", cutoff, q=1.1, stages=2)
    body = drive(body * dist, max(dist, 1.0)) if dist > 1.0 else body
    return body * adsr(n, 0.003, 0.12, 0.75, 0.03, dur) * 0.6


def i_pluck(rng, f, dur, bright=1.0):
    n = n_of(dur + 0.35)
    body = osc("saw", f, n, phase=rng.random()) + osc("saw", f * 1.005, n, phase=rng.random()) \
        + 0.4 * osc("square", f * 2.0, n)
    cutoff = 450 + bright * 4500 * env_exp(n, 0.06, attack=0.0)
    body = vfilt(body, "lp", cutoff, q=1.4)
    return body * env_exp(n, 0.18, attack=0.002) * 0.4


def i_pad(rng, freqs, dur, cutoff=2200.0, attack=0.25, release=0.6):
    n = n_of(dur + release * 3)
    left = np.zeros(n)
    right = np.zeros(n)
    for f in freqs:
        for v, s in enumerate(np.linspace(-1, 1, 6)):
            w = osc("saw", f * 2 ** (s * 13 / 1200), n, phase=rng.random())
            if v % 2:
                left += w
            else:
                right += w
    env = adsr(n, attack, 0.6, 0.8, release, dur)
    st = np.vstack([left, right]) / np.sqrt(6 * len(freqs))
    st = filt(st, "lowpass", cutoff, order=2)
    return st * env * 0.5


def i_lead(rng, f, dur, bright=1.0):
    n = n_of(dur + 0.25)
    t = times(n)
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.clip((t - 0.18) / 0.2, 0, 1)
    body = osc("saw", f * vib, n, phase=rng.random()) + 0.7 * osc("square", f * vib * 1.003, n, phase=rng.random())
    cutoff = 1400 + bright * 3000 * (0.5 + 0.5 * env_exp(n, 0.15, attack=0.0))
    body = vfilt(body, "lp", cutoff, q=1.0)
    return body * adsr(n, 0.008, 0.25, 0.7, 0.12, dur) * 0.35


def i_bell(rng, f, dur):
    n = n_of(dur + 1.0)
    return chime(f, (n / SR), tau=0.5 + 0.3 * dur, index=1.8) * 0.4


def i_stab(rng, freqs, dur):
    n = n_of(dur + 0.15)
    body = sum(osc("saw", f, n, phase=rng.random()) + osc("saw", f * 1.008, n, phase=rng.random())
               for f in freqs)
    body = vfilt(body, "lp", 500 + 3800 * env_exp(n, 0.05, attack=0.0), q=1.3)
    return drive(body * 0.5, 1.8) * adsr(n, 0.002, 0.06, 0.4, 0.05, dur) * 0.4


def i_riser(rng, seconds):
    n = n_of(seconds)
    t = times(n) / seconds
    nz = vfilt(noise(n, rng), "bp", 400 * 25 ** t, q=1.8)
    # Ends a moment before the downbeat so the crash takes over cleanly.
    return fade(nz * t ** 2.2 * 0.5, fade_out=0.04)


def chord_notes(names):
    return [hz(x) for x in names.split()]


# --- songs

def arp_line(song, bus, start_bar, bars, chords, pattern, octave_up, gain, bright=1.0, every=0.25):
    for bar in range(start_bar, start_bar + bars):
        tones = chords[bar % len(chords)]
        steps = int(4 / every)
        for i in range(steps):
            idx = pattern[i % len(pattern)]
            f = tones[idx % len(tones)] * (2 ** (octave_up + idx // len(tones)))
            vel = 1.0 if i % 4 == 0 else 0.75
            song.put(bus, bar * 4 + i * every, i_pluck(song.rng, f, every * 0.9 * song.sec(1), bright),
                     pan=0.35 * np.sin(i * 0.9), gain=gain * vel)


def melody(song, bus, start_beat, notes, instrument, gain, pan=0.0, transpose=0):
    for beat, length, name in notes:
        f = hz(midi(name) + transpose)
        song.put(bus, start_beat + beat, instrument(song.rng, f, song.sec(length)), pan=pan, gain=gain)


def drums_bar(song, bar, kick=True, snare=True, hats="8", open_hat=False, clap=False, vel=1.0):
    r = song.rng
    b0 = bar * 4
    if kick:
        for q in range(4):
            song.put("drums", b0 + q, i_kick(r), gain=0.9 * vel)
            song.kicks.append(b0 + q)
    if snare:
        for q in (1, 3):
            song.put("drums", b0 + q, i_snare(r), gain=0.55 * vel)
            song.put("verb_send", b0 + q, i_snare(r), gain=0.25 * vel)
            if clap:
                song.put("drums", b0 + q, i_clap(r), gain=0.45 * vel)
    if hats == "8":
        for e in range(8):
            if e % 2:
                song.put("drums", b0 + e * 0.5, i_hat(r), pan=0.2, gain=0.45 * vel)
    elif hats == "16":
        for s in range(16):
            g = 0.42 if s % 4 == 2 else 0.2 + 0.05 * r.random()
            song.put("drums", b0 + s * 0.25, i_hat(r), pan=0.2, gain=g * vel)
    if open_hat:
        song.put("drums", b0 + 3.5, i_hat(r, open_=True), pan=-0.15, gain=0.35 * vel)


def snare_roll(song, start_beat, beats, steps_per_beat=4, start_gain=0.15, end_gain=0.6):
    count = int(beats * steps_per_beat)
    for i in range(count):
        g = start_gain + (end_gain - start_gain) * i / max(count - 1, 1)
        song.put("drums", start_beat + i / steps_per_beat, i_snare(song.rng), gain=g)


def master(song, buses, target=MUSIC_LUFS):
    mixdown = sum(buses)
    mixdown = circular(lambda y: filt(y, "highpass", 28.0), mixdown)
    mixdown = mixdown * undb(target - lufs_integrated(mixdown))
    ceiling = undb(PEAK_CEILING_DB)
    tp = true_peak(mixdown)
    if tp > ceiling:
        mixdown = circular(lambda y: limit(y, ceiling * 0.97)[0], mixdown, copies=3)
    tp = true_peak(mixdown)
    if tp > ceiling:
        mixdown *= ceiling / tp * 0.99
    return mixdown


def song_title():
    s = Song("title_bgm")
    r = s.rng
    voicings = ["A3 C4 E4 B4", "F3 A3 C4 E4", "C4 E4 G4 D5", "G3 B3 D4 A4"]
    roots = ["A1", "F1", "C2", "G1"]
    chords = []
    for v in voicings:
        chords += [chord_notes(v)] * 2
    for bar in range(32):
        c = bar // 2 % 4
        if bar % 2 == 0:
            cutoff = 1500 if bar < 8 or bar >= 24 else 2600
            s.put("pad", bar * 4, i_pad(r, chord_notes(voicings[c]), s.sec(8), cutoff=cutoff, attack=0.8, release=1.2),
                  gain=0.55)
        if 8 <= bar < 24:
            for q in range(4):
                s.put("bass", bar * 4 + q, i_bass(r, hz(roots[c]) * 2, s.sec(0.9), bright=0.4), gain=0.6)
            drums_bar(s, bar, kick=False, snare=False, hats="16")
            for q in (0, 2.5):
                s.put("drums", bar * 4 + q, i_kick(r, punch=0.6), gain=0.8)
                s.kicks.append(bar * 4 + q)
            for q in (1, 3):
                s.put("drums", bar * 4 + q, i_clap(r), gain=0.35)
                s.put("verb_send", bar * 4 + q, i_clap(r), gain=0.5)
        elif bar >= 24:
            for e in range(8):
                if e % 2:
                    s.put("drums", bar * 4 + e * 0.5, i_hat(r), gain=0.3)
            if bar >= 28:
                s.put("bass", bar * 4, i_bass(r, hz(roots[c]) * 2, s.sec(3.8), bright=0.2), gain=0.5)
        else:
            s.put("bass", bar * 4, i_bass(r, hz(roots[c]), s.sec(7.8) if bar % 2 == 0 else 0.01, bright=0.15),
                  gain=0.45 if bar % 2 == 0 else 0.0)
    arp_line(s, "arp", 0, 32, chords, [0, 1, 2, 3, 2, 1, 2, 3], 1, 0.28, bright=0.6)
    phrase1 = [(0, 3, "E5"), (3, 1, "D5"), (4, 2, "C5"), (6, 2, "B4"),
               (8, 3, "A4"), (11, 1, "C5"), (12, 4, "F5"),
               (16, 3, "E5"), (19, 1, "G5"), (20, 2, "E5"), (22, 2, "D5"),
               (24, 4, "D5"), (28, 2, "B4"), (30, 2, "G4")]
    phrase2 = [(0, 2, "E5"), (2, 2, "A5"), (4, 2, "G5"), (6, 2, "E5"),
               (8, 3, "F5"), (11, 1, "E5"), (12, 4, "C5"),
               (16, 2, "E5"), (18, 2, "G5"), (20, 3, "C6"), (23, 1, "B5"),
               (24, 2, "G5"), (26, 2, "D5"), (28, 4, "B4")]
    melody(s, "lead", 64, phrase1, lambda rr, f, d: i_lead(rr, f, d, bright=0.4), 0.42, pan=-0.05)
    melody(s, "lead", 64 + 32, phrase2, i_bell, 0.6, pan=0.1)
    melody(s, "lead", 32, phrase2, i_bell, 0.35, pan=-0.1, transpose=-12)
    s.put("drums", 0, i_crash(r), gain=0.35)
    s.put("fx", 31 * 4, i_riser(r, s.sec(4)), gain=0.35)

    duck = duck_curve(s, depth=0.35, release=0.25)
    pad = s.bus("pad") * duck
    bass = s.bus("bass") * duck
    arp = circ_echo(s.bus("arp"), int(s.beat * 0.75), 0.4, 5)
    lead = circ_echo(s.bus("lead"), int(s.beat * 0.75), 0.3, 4)
    send = s.bus("verb_send") + 0.5 * pad + 0.6 * arp + 0.6 * lead
    wet = circ_reverb(send, 3.0, r, damp_hz=3000)
    return s, master(s, [s.bus("drums"), bass, pad, arp, lead, s.bus("fx"), 0.45 * wet])


def song_stage():
    s = Song("stage_bgm")
    r = s.rng
    voicings = ["E3 G3 B3 D4", "C3 E3 G3 B3", "G3 B3 D4 F#4", "D3 F#3 A3 E4"]
    roots = ["E2", "C2", "G2", "D2"]
    chords = [chord_notes(v) for v in voicings]
    for bar in range(40):
        c = bar % 4
        breakdown = 32 <= bar < 36
        build = 36 <= bar < 40
        cutoff = 3000 if 8 <= bar < 32 else (1600 if not build else 1600 + 600 * (bar - 35))
        s.put("pad", bar * 4, i_pad(r, chords[c], s.sec(4), cutoff=cutoff, attack=0.05, release=0.3), gain=0.42)
        if not breakdown:
            for e in range(8):
                f = hz(roots[c]) * (2 if e % 2 else 1)
                s.put("bass", bar * 4 + e * 0.5, i_bass(r, f, s.sec(0.45), bright=1.0 if not build else 0.6), gain=0.55)
        if breakdown:
            if bar == 32:
                s.put("bass", bar * 4, i_bass(r, hz(roots[c]), s.sec(15.5), bright=0.15), gain=0.45)
            continue
        if build:
            for q in range(4):
                s.put("drums", bar * 4 + q, i_kick(r), gain=0.85)
                s.kicks.append(bar * 4 + q)
            continue
        drums_bar(s, bar, hats="16" if bar >= 16 else "8", open_hat=True, clap=bar >= 8)
    snare_roll(s, 36 * 4, 8, steps_per_beat=2, start_gain=0.08, end_gain=0.3)
    snare_roll(s, 38 * 4, 8, steps_per_beat=4, start_gain=0.2, end_gain=0.6)
    s.put("fx", 36 * 4, i_riser(r, s.sec(16)), gain=0.5)
    arp_line(s, "arp", 8, 32, chords, [0, 2, 1, 3, 2, 4, 3, 1], 1, 0.26)
    phrase_a = [(0, 0.5, "B4"), (0.5, 0.5, "E5"), (1, 1, "G5"), (2, 0.5, "F#5"), (2.5, 1.5, "E5"),
                (4, 1, "G5"), (5, 0.5, "E5"), (5.5, 1, "C5"), (6.5, 1.5, "E5"),
                (8, 0.5, "D5"), (8.5, 0.5, "G5"), (9, 1, "B5"), (10, 0.5, "A5"), (10.5, 1.5, "G5"),
                (12, 1, "F#5"), (13, 1, "A5"), (14, 1, "D6"), (15, 1, "A5"),
                (16, 1.5, "B5"), (17.5, 0.5, "G5"), (18, 2, "E5"),
                (20, 0.5, "E5"), (20.5, 0.5, "G5"), (21, 1, "C6"), (22, 1, "B5"), (23, 1, "G5"),
                (24, 1, "B5"), (25, 1, "D6"), (26, 0.5, "B5"), (26.5, 0.5, "A5"), (27, 1, "G5"),
                (28, 2, "A5"), (30, 1, "F#5"), (31, 1, "D5")]
    phrase_b = phrase_a[:24] + [(24, 1, "D6"), (25, 1, "E6"), (26, 1, "F#6"), (27, 1, "D6"),
                                (28, 3, "E6"), (31, 1, "B5")]
    lead = lambda rr, f, d: i_lead(rr, f, d, bright=0.9)
    melody(s, "lead", 16 * 4, phrase_a, lead, 0.45)
    melody(s, "lead", 24 * 4, phrase_b, lead, 0.45)
    melody(s, "lead", 24 * 4, phrase_b, i_bell, 0.25, transpose=12, pan=0.25)
    s.put("drums", 0, i_crash(r), gain=0.45)
    s.put("drums", 16 * 4, i_crash(r), gain=0.35)
    s.put("drums", 32 * 4, i_crash(r), gain=0.4)

    duck = duck_curve(s, depth=0.55, release=0.14)
    pad = s.bus("pad") * duck
    bass = s.bus("bass") * duck
    arp = circ_echo(s.bus("arp"), int(s.beat * 0.75), 0.35, 4)
    lead_bus = circ_echo(s.bus("lead"), int(s.beat * 0.75), 0.25, 3)
    send = s.bus("verb_send") + 0.4 * pad + 0.4 * arp + 0.5 * lead_bus
    wet = circ_reverb(send, 2.0, r)
    return s, master(s, [s.bus("drums"), bass, pad, arp * duck, lead_bus, s.bus("fx"), 0.35 * wet])


def song_boss():
    s = Song("boss_bgm")
    r = s.rng
    names = ["D3 F3 A3", "D3 F3 A3", "Bb2 D3 F3", "A2 C#3 E3", "D3 F3 A3", "D3 F3 A3", "G2 Bb2 D3", "A2 C#3 E3"]
    roots = ["D2", "D2", "Bb1", "A1", "D2", "D2", "G1", "A1"]
    chords = [chord_notes(v) for v in names]
    gallop = [1, 0, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1]
    for bar in range(48):
        c = bar % 8
        heavy = 32 <= bar < 40
        build = 40 <= bar < 48
        root = hz(roots[c])
        pad_freqs = [f * 2 for f in chords[c]]
        s.put("pad", bar * 4, i_pad(r, pad_freqs, s.sec(4), cutoff=1800 if not heavy else 1200,
                                    attack=0.03, release=0.25), gain=0.35)
        if heavy:
            s.put("bass", bar * 4, i_bass(r, root, s.sec(1.9), bright=0.8, dist=3.0), gain=0.6)
            s.put("bass", bar * 4 + 2, i_bass(r, root, s.sec(1.9), bright=0.6, dist=3.0), gain=0.55)
            s.put("drums", bar * 4, i_kick(r), gain=1.0)
            s.kicks.append(bar * 4)
            s.put("drums", bar * 4 + 2, i_snare(r), gain=0.7)
            s.put("verb_send", bar * 4 + 2, i_snare(r), gain=0.5)
            for e in range(8):
                s.put("drums", bar * 4 + e * 0.5, i_hat(r), gain=0.3)
            if bar % 2 == 0:
                for i, f in enumerate((880.0, 830.6)):
                    m = n_of(s.sec(1))
                    beep = filt(osc("square", f, m), "lowpass", 3000) * adsr(m, 0.01, 0.2, 0.6, 0.1, s.sec(0.9))
                    s.put("fx", bar * 4 + 1 + 2 * i, beep, pan=0.4 * (1 - 2 * i), gain=0.12)
            continue
        for st in range(16):
            if gallop[st]:
                f = root * (2 if st in (6, 14) else 1)
                s.put("bass", bar * 4 + st * 0.25, i_bass(r, f, s.sec(0.22), bright=1.2, dist=2.5),
                      gain=0.5 if st % 4 == 0 else 0.4)
        for q in range(4):
            s.put("stab", bar * 4 + q + 0.5, i_stab(r, pad_freqs, s.sec(0.2)), pan=0.3 * (1 - 2 * (q % 2)),
                  gain=0.3)
        drums_bar(s, bar, hats="16", open_hat=bar % 2 == 1, clap=True)
        if bar % 4 == 3:
            s.put("drums", bar * 4 + 2.75, i_kick(r), gain=0.6)
        if bar % 8 == 7 and not build:
            for i, f in enumerate((220, 196, 165, 147, 131, 110)):
                s.put("drums", bar * 4 + 2.5 + i * 0.25, i_tom(r, f), pan=0.5 - 0.2 * i, gain=0.5)
    snare_roll(s, 46 * 4, 8, steps_per_beat=4, start_gain=0.15, end_gain=0.65)
    s.put("fx", 44 * 4, i_riser(r, s.sec(16)), gain=0.5)
    arp_line(s, "arp", 8, 24, chords, [0, 1, 2, 3, 2, 1, 0, 2], 2, 0.2)
    arp_line(s, "arp", 40, 8, chords, [0, 1, 2, 3, 4, 5, 4, 3], 1, 0.24)
    riff_a = [(0, 0.5, "D5"), (0.5, 0.5, "F5"), (1, 0.5, "A5"), (1.5, 0.5, "D6"), (2, 0.5, "C#6"), (2.5, 0.5, "A5"),
              (3, 0.5, "F5"), (3.5, 0.5, "E5"),
              (4, 0.5, "D5"), (4.5, 0.5, "F5"), (5, 0.5, "A5"), (5.5, 0.5, "F5"), (6, 0.5, "G5"), (6.5, 0.5, "A5"),
              (7, 0.5, "Bb5"), (7.5, 0.5, "A5"),
              (8, 2, "Bb5"), (10, 1, "A5"), (11, 1, "F5"),
              (12, 1, "E5"), (13, 1, "C#5"), (14, 1, "E5"), (15, 1, "A5"),
              (16, 2, "D6"), (18, 1, "A5"), (19, 1, "F5"),
              (20, 1, "E5"), (21, 1, "F5"), (22, 1, "G5"), (23, 1, "A5"),
              (24, 2, "Bb5"), (26, 1, "G5"), (27, 1, "D5"),
              (28, 2, "C#6"), (30, 1, "E6"), (31, 1, "A5")]
    lead = lambda rr, f, d: drive(i_lead(rr, f, d, bright=1.2) * 2.0, 1.5) * 0.6
    melody(s, "lead", 16 * 4, riff_a, lead, 0.42)
    melody(s, "lead", 24 * 4, riff_a, lead, 0.36, transpose=12)
    melody(s, "lead", 24 * 4, riff_a, lead, 0.24)
    for b in (0, 16 * 4, 40 * 4):
        s.put("drums", b, i_crash(r), gain=0.45)

    duck = duck_curve(s, depth=0.45, release=0.12)
    pad = s.bus("pad") * duck
    bass = s.bus("bass") * duck
    arp = circ_echo(s.bus("arp"), int(s.beat * 0.75), 0.3, 3)
    lead_bus = circ_echo(s.bus("lead"), int(s.beat * 0.5), 0.2, 2)
    send = s.bus("verb_send") + 0.3 * pad + 0.3 * arp + 0.4 * lead_bus + 0.3 * s.bus("stab") + 0.5 * s.bus("fx")
    wet = circ_reverb(send, 1.8, r)
    return s, master(s, [s.bus("drums"), bass, pad, s.bus("stab") * duck, arp * duck, lead_bus,
                         s.bus("fx"), 0.3 * wet])


MUSIC = {
    "title_bgm": song_title,
    "stage_bgm": song_stage,
    "boss_bgm": song_boss,
}


# ---------------------------------------------------------------- output

def write_wav(path, x):
    pcm = np.round(np.clip(x, -1.0, 1.0) * 32767.0).astype("<i2")
    wavfile.write(path, SR, pcm)


def write_ogg(path, stereo):
    ffmpeg = shutil.which("ffmpeg")
    if ffmpeg is None:
        sys.exit("ffmpeg is needed to write ogg files")
    raw = np.ascontiguousarray(stereo.T.astype("<f4")).tobytes()
    cmd = [ffmpeg, "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-",
           "-c:a", "libvorbis", "-q:a", OGG_QUALITY, "-map_metadata", "-1",
           "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)]
    subprocess.run(cmd, input=raw, check=True)


def build_sfx(name, out_dir):
    fn, target = SFX[name]
    rng = rng_for(name)
    x = fn(rng)
    if name in LOOPING_SFX:
        x = circular(lambda y: filt(y, "highpass", 25.0), x)
        x = x * undb(target - lufs_momentary_max(np.concatenate([x, x])))
        gr = 0.0
    else:
        x, gr = finish_sfx(x, target)
    path = out_dir / "Sfx" / f"{name}.wav"
    write_wav(path, x)
    return path, gr


def build_music(name, out_dir):
    song, stereo = MUSIC[name]()
    path = out_dir / "Music" / f"{name}.ogg"
    write_ogg(path, stereo)
    return path, song


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("names", nargs="*", help="only these sounds (default: all)")
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--list", action="store_true", help="print the sound names and exit")
    args = ap.parse_args()
    if args.list:
        print("\n".join(list(SFX) + list(MUSIC)))
        return
    names = args.names or list(SFX) + list(MUSIC)
    unknown = [n for n in names if n not in SFX and n not in MUSIC]
    if unknown:
        sys.exit("unknown sound: " + ", ".join(unknown))
    (args.out / "Sfx").mkdir(parents=True, exist_ok=True)
    (args.out / "Music").mkdir(parents=True, exist_ok=True)
    for name in names:
        if name in SFX:
            path, gr = build_sfx(name, args.out)
            note = f"  (limiter {gr:.1f} dB)" if gr < -0.05 else ""
            print(f"{path.relative_to(args.out)}{note}")
        else:
            path, song = build_music(name, args.out)
            print(f"{path.relative_to(args.out)}  {song.bpm} BPM, {song.bars} bars, {song.length / SR:.2f} s")


if __name__ == "__main__":
    main()
