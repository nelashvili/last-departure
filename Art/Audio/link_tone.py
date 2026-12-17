"""Original Veyra private-channel three-note pickup cue. Run with Python + NumPy."""
from pathlib import Path
import wave
import numpy as np

rate = 48000
frames = int(.570 * rate)
time = np.arange(frames) / rate
signal = np.zeros((frames, 2))
# A4 - E5 - D5. Slightly inharmonic, damped upper modes on a resonant glass body.
for onset, freq, amplitude, pan, ring in [
    (.002, 440., .86, -.14, .072),
    (.086, 659.255, .69, .14, .064),
    (.188, 587.330, 1., 0, .120),
]:
    t = np.maximum(time - onset, 0)
    tone = np.zeros(frames)
    for ratio, gain, damping in [(1., 1., 1.), (2.006, .24, 1.45),
                                 (3.027, .10, 2.1), (4.819, .085, 3.1),
                                 (6.118, .025, 5.3)]:
        phase = 2 * np.pi * ratio * freq * (t + .000085 * (1 - np.exp(-t / .006)))
        tone += gain * np.sin(phase) * np.exp(-damping * t / ring)
    tone *= amplitude * (1 - np.exp(-t / .0017))
    signal += tone[:, None] * np.sqrt([1-pan, 1+pan])

# Low-level reflections, no external recordings.
dry = signal.copy()
for delay, amount, side in [(.021, .092, 0), (.035, .081, 1),
                            (.071, .04, 1), (.083, .043, 0), (.132, .023, 1)]:
    offset = int(delay * rate)
    signal[offset:, side] += dry[:-offset, 1-side] * amount
signal *= (.5 - .5 * np.cos(np.pi * np.clip((.570-time)/.085, 0, 1)))[:, None]
signal *= 10**(-14/20) / np.abs(signal).max()
with wave.open(str(Path(__file__).with_name("Link.wav")), "wb") as output:
    output.setparams((2, 2, rate, 0, "NONE", ""))
    output.writeframes(np.round(signal*32767).astype("<i2").tobytes())
