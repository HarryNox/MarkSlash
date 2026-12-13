#!/usr/bin/env python3
"""Measures the files written by make_sounds.py and draws spectrograms.

    python3 tools/sound/check_sounds.py --plots /tmp/sound-plots

Prints a Markdown table (length, peaks, loudness) and the checks below, and
exits with status 1 if any check fails:
  - no file reaches 0 dBFS (sample peak) or the true-peak ceiling
  - the music loops have no step where the end wraps to the start
  - the defeat hits reach their peak within a few milliseconds
  - the combo steps rise in pitch one after another
  - the music tempo matches the tempo it was written at
Needs numpy, scipy, matplotlib (only for --plots) and ffmpeg.
"""

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

sys.dont_write_bytecode = True
import make_sounds as ms  # noqa: E402

SR = ms.SR


def load_wav(path):
    rate, data = wavfile.read(path)
    assert rate == SR, f"{path}: {rate} Hz"
    return data.astype(float) / 32768.0


def load_ogg(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype="<f4").astype(float).reshape(-1, 2).T


def attack_ms(x):
    """Time from the first audible sample until the 5 ms RMS envelope comes
    within 6 dB of its loudest point."""
    win = ms.n_of(0.005)
    env = np.sqrt(np.convolve(x ** 2, np.ones(win) / win, mode="same"))
    top = env.max()
    onset = int(np.nonzero(env > top * ms.undb(-30))[0][0])
    loud = int(np.nonzero(env >= top * ms.undb(-6))[0][0])
    return (loud - onset) / SR * 1000.0


def pitch_hz(x, lo=400.0, hi=1600.0):
    """Fundamental of a held tone, from the strongest spectral peak in range."""
    seg = x[ms.n_of(0.03): ms.n_of(0.25)]
    seg = seg * np.hanning(len(seg))
    spec = np.abs(np.fft.rfft(seg, 1 << 17))
    freqs = np.fft.rfftfreq(1 << 17, 1 / SR)
    band = (freqs >= lo) & (freqs <= hi)
    return freqs[band][np.argmax(spec[band])]


def tempo_bpm(x, lo=90.0, hi=180.0):
    """Tempo from the onset envelope. Each candidate beat length is scored by
    how well the music repeats after 1, 2 and 4 beats, which keeps dotted
    rhythms and echoes from winning. The range is one octave wide so that
    half and double time cannot both fit."""
    mono = x.mean(axis=0)
    hop = 441
    spec = np.abs(signal.stft(mono, SR, nperseg=2048, noverlap=2048 - hop)[2])
    flux = np.maximum(np.diff(spec, axis=1), 0).sum(axis=0)
    flux -= flux.mean()
    ac = signal.fftconvolve(flux, flux[::-1])[len(flux) - 1:]
    ac /= ac[0]
    fps = SR / hop
    lags_axis = np.arange(len(ac))
    bpms = np.arange(lo, hi, 0.01)
    lag = 60.0 * fps / bpms
    score = sum(np.interp(lag * k, lags_axis, ac) for k in (1, 2, 4))
    return bpms[np.argmax(score)]


def seam_report(x):
    """A click is a single step much larger than the steps around it. Joins
    the end of the loop to its start and ranks the step across the join
    among all steps within 20 ms on either side."""
    w = ms.n_of(0.02)
    joined = np.concatenate([x[:, -w:], x[:, :w]], axis=1)
    steps = np.abs(np.diff(joined, axis=1))
    wrap = steps[:, w - 1]
    others = np.delete(steps, w - 1, axis=1)
    ratio = wrap / others.max(axis=1)
    pct = (others < wrap[:, None]).mean(axis=1) * 100.0
    return wrap, ratio, pct


def spectrogram_png(path, x, title, beats=None, dur=None):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    mono = x if x.ndim == 1 else x.mean(axis=0)
    if dur is not None:
        mono = mono[: ms.n_of(dur)]
    fig, (ax0, ax1) = plt.subplots(2, 1, figsize=(10, 6), sharex=True, gridspec_kw={"height_ratios": [1, 3]})
    t = np.arange(len(mono)) / SR
    ax0.plot(t, mono, lw=0.4, color="#2a6fb0")
    ax0.set_ylim(-1, 1)
    ax0.set_ylabel("amp")
    nper = 1024 if len(mono) > SR else 512
    f, tt, S = signal.spectrogram(mono, SR, nperseg=nper, noverlap=nper * 7 // 8)
    ax1.pcolormesh(tt, f, 10 * np.log10(S + 1e-12), shading="auto", vmin=-120, vmax=-30, cmap="magma")
    ax1.set_yscale("symlog", linthresh=500)
    ax1.set_ylim(40, 20000)
    ax1.set_ylabel("Hz")
    ax1.set_xlabel("s")
    if beats is not None:
        for b in beats:
            ax0.axvline(b, color="#d33", lw=0.5, alpha=0.6)
    ax0.set_title(title)
    fig.tight_layout()
    fig.savefig(path, dpi=90)
    plt.close(fig)


def seam_png(path, x, title):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    w = ms.n_of(0.02)
    joined = np.concatenate([x[:, -w:], x[:, :w]], axis=1)
    t = (np.arange(2 * w) - w) / SR * 1000
    fig, axes = plt.subplots(3, 1, figsize=(10, 6))
    for ch, name in enumerate(("L", "R")):
        axes[ch].plot(t, joined[ch], lw=0.8)
        axes[ch].axvline(0, color="#d33", lw=0.8)
        axes[ch].set_ylabel(name)
    zoom = ms.n_of(0.0015)
    tz = (np.arange(2 * zoom) - zoom) / SR * 1000
    axes[2].plot(tz, np.concatenate([x[0, -zoom:], x[0, :zoom]]), marker=".", lw=0.8)
    axes[2].axvline(0, color="#d33", lw=0.8)
    axes[2].set_xlabel("ms from the loop point (end | start)")
    axes[0].set_title(title)
    fig.tight_layout()
    fig.savefig(path, dpi=90)
    plt.close(fig)


def pitch_png(path, rows):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, ax = plt.subplots(figsize=(7, 3.5))
    steps = np.arange(1, len(rows) + 1)
    ax.plot(steps, [r[1] for r in rows], "o-", label="expected")
    ax.plot(steps, [r[2] for r in rows], "x--", label="measured")
    ax.set_yscale("log")
    ax.set_xlabel("combo step")
    ax.set_ylabel("Hz")
    ax.legend()
    fig.tight_layout()
    fig.savefig(path, dpi=90)
    plt.close(fig)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dir", type=Path, default=ms.DEFAULT_OUT)
    ap.add_argument("--plots", type=Path, help="write spectrogram images here")
    ap.add_argument("--fast", action="store_true", help="skip rendering the music again to compare with the ogg files")
    args = ap.parse_args()
    if args.plots:
        args.plots.mkdir(parents=True, exist_ok=True)

    failures = []
    rows = []
    total_bytes = 0
    ceiling = ms.undb(ms.PEAK_CEILING_DB)
    for name in ms.SFX:
        path = args.dir / "Sfx" / f"{name}.wav"
        x = load_wav(path)
        total_bytes += path.stat().st_size
        rows.append((path.name, x, "mono"))
    music = {}
    for name in ms.MUSIC:
        path = args.dir / "Music" / f"{name}.ogg"
        x = load_ogg(path)
        total_bytes += path.stat().st_size
        rows.append((path.name, x, "stereo"))
        music[name] = x

    print("| file | ch | length (s) | sample peak (dBFS) | true peak (dBTP) | loudness (LUFS) | attack (ms) |")
    print("| --- | --- | --- | --- | --- | --- | --- |")
    for fname, x, ch in rows:
        peak = np.abs(x).max()
        tp = ms.true_peak(x)
        if ch == "stereo" or fname.startswith("stroke_loop"):
            loud = f"{ms.lufs_integrated(x):.1f} I"
        else:
            loud = f"{ms.lufs_momentary_max(x):.1f} M"
        atk = f"{attack_ms(x):.1f}" if ch == "mono" else ""
        print(f"| {fname} | {ch} | {x.shape[-1] / SR:.2f} | {ms.db(peak):.1f} | {ms.db(tp):.1f} | {loud} | {atk} |")
        if peak >= 1.0 or tp > ceiling * 1.001:
            failures.append(f"{fname}: peak {ms.db(peak):.2f} dBFS / {ms.db(tp):.2f} dBTP")
        if args.plots:
            spectrogram_png(args.plots / (fname.rsplit(".", 1)[0] + ".png"), x, fname,
                            dur=12.0 if ch == "stereo" else None)
    print(f"\ntotal size: {total_bytes / 1e6:.2f} MB")

    print("\nattack of the hits (onset to peak):")
    for name in ("defeat_single", "defeat_multi", "armor_break_1", "armor_break_2", "armor_break_3",
                 "boss_hit", "combo_01"):
        a = attack_ms(load_wav(args.dir / "Sfx" / f"{name}.wav"))
        print(f"  {name}: {a:.1f} ms")
        if a > 10.0:
            failures.append(f"{name}: attack {a:.1f} ms")

    print("\ncombo steps:")
    pitch_rows = []
    last = 0.0
    for i, note in enumerate(ms.COMBO_STEPS):
        x = load_wav(args.dir / "Sfx" / f"combo_{i + 1:02d}.wav")
        expect = ms.hz(note)
        got = pitch_hz(x, expect / 1.3, expect * 1.3)
        cents = 1200 * np.log2(got / expect)
        pitch_rows.append((note, expect, got))
        print(f"  combo_{i + 1:02d}: {note} expected {expect:.1f} Hz, measured {got:.1f} Hz ({cents:+.0f} cents)")
        if abs(cents) > 30 or got <= last:
            failures.append(f"combo_{i + 1:02d}: pitch {got:.1f} Hz")
        last = got
    if args.plots:
        pitch_png(args.plots / "combo_pitch.png", pitch_rows)

    reference = {}
    if not args.fast:
        for name in ms.MUSIC:
            reference[name] = ms.MUSIC[name]()[1]

    print("\nmusic loops:")
    for name in ms.MUSIC:
        x = music[name]
        bpm, bars = ms.MUSIC_TEMPO[name]
        beat = SR * 60 / bpm
        expected_len = int(round(beat * 4 * bars))
        wrap, ratio, pct = seam_report(x)
        measured = tempo_bpm(x)
        print(f"  {name}: {x.shape[1]} samples (expected {expected_len}), {x.shape[1] / SR:.2f} s, "
              f"tempo {measured:.2f} BPM (written {bpm})")
        print(f"    step across the wrap L/R: {wrap[0]:.5f} / {wrap[1]:.5f}; "
              f"{ratio[0]:.2f}x / {ratio[1]:.2f}x the largest other step within 20 ms "
              f"(larger than {pct[0]:.0f}% / {pct[1]:.0f}% of them)")
        if x.shape[1] != expected_len:
            failures.append(f"{name}: length {x.shape[1]} != {expected_len}")
        if ratio.max() > 1.0:
            failures.append(f"{name}: the step across the loop point is the largest around it")
        if abs(measured - bpm) > 0.5:
            failures.append(f"{name}: tempo {measured:.2f}")
        ref = reference.get(name)
        if ref is not None:
            # Encode the same loop turned half way round, so the loop point sits in
            # the middle of the stream, and compare how well both versions keep
            # the 20 ms around it. Equal numbers mean the file edges add nothing.
            n = x.shape[1]
            with tempfile.TemporaryDirectory() as tmp:
                rolled_path = Path(tmp) / "rolled.ogg"
                ms.write_ogg(rolled_path, np.roll(ref, n // 2, axis=1))
                rolled = np.roll(load_ogg(rolled_path), -(n // 2), axis=1)
            w = ms.n_of(0.01)
            def snr_at_wrap(y):
                e = np.concatenate([(y - ref)[:, -w:], (y - ref)[:, :w]], axis=1)
                r = np.concatenate([ref[:, -w:], ref[:, :w]], axis=1)
                return ms.db(np.sqrt(np.mean(r ** 2) / np.mean(e ** 2)))
            edge, middle = snr_at_wrap(x), snr_at_wrap(rolled)
            print(f"    signal-to-coding-error in the 20 ms around the wrap: {edge:.1f} dB as shipped, "
                  f"{middle:.1f} dB when the wrap is encoded mid-stream")
            if edge < middle - 1.0:
                failures.append(f"{name}: the encoder added an artifact at the loop point")
        if args.plots:
            seam_png(args.plots / f"{name}_seam.png", x, f"{name}: end -> start")
            beats = np.arange(0, 12.0, 60.0 / bpm)
            spectrogram_png(args.plots / f"{name}_beats.png", x, f"{name} first 12 s, red = written beats",
                            beats=beats, dur=12.0)

    if failures:
        print("\nFAILED:")
        for f in failures:
            print("  " + f)
        sys.exit(1)
    print("\nall checks passed")


if __name__ == "__main__":
    main()
