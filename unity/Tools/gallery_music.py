"""Render an original eight-bar chamber waltz for the 18-second gallery broadcast."""
from pathlib import Path
import wave

import numpy as np

rate = 22050
beat = 0.75
mix = np.zeros(18 * rate)


def note(start, beats, pitch, gain, string=False):
    begin = round(start * beat * rate)
    count = min(round(beats * beat * rate), len(mix) - begin)
    t = np.arange(count) / rate
    phase = 2 * np.pi * 440 * 2 ** ((pitch - 69) / 12) * t
    if string:
        phase += 0.038 * np.sin(2 * np.pi * 4.6 * t)
    tone = np.sin(phase) + 0.27 * np.sin(2 * phase) + 0.13 * np.sin(3 * phase)
    attack = 0.11 if string else 0.014
    envelope = np.minimum(t / attack, 1) * np.minimum((count / rate - t) / 0.14, 1)
    mix[begin:begin+count] += gain * envelope * np.exp(-t * (0.7 if string else 2.6)) * tone


chords = [(50, 57, 62), (47, 54, 62), (43, 55, 59), (45, 57, 61),
          (50, 54, 62), (43, 55, 59), (45, 55, 61), (50, 54, 62)]
melody = [(66, 69, 71), (69, 66, 62), (67, 71, 74), (73, 69, 64),
          (66, 69, 74), (71, 67, 62), (64, 67, 61), (62,)]
for bar, ((bass, third, fifth), phrase) in enumerate(zip(chords, melody)):
    start = 3 * bar
    note(start, 2.7, bass, 0.18)
    for offset in (1, 2):
        note(start+offset, 0.86, third, 0.09)
        note(start+offset+0.04, 0.8, fifth, 0.08)
    for offset, pitch in enumerate(phrase):
        note(start+offset, 2.8 if len(phrase)==1 else 0.98, pitch, 0.19, string=True)

path = Path(__file__).resolve().parents[1] / "Assets/Resources/GalleryWaltz.wav"
with wave.open(str(path), "wb") as audio:
    audio.setparams((1, 2, rate, 0, "NONE", "not compressed"))
    audio.writeframes((mix * 28000).astype("<i2").tobytes())
