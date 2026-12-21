"""Build the Quest starter song from an original score, without external samples."""

from array import array
from io import BytesIO
from math import exp, pi, sin
from random import Random
import sys
import wave
from zipfile import ZipFile, ZIP_DEFLATED

RATE = 22050
# Each character spans half a beat at 120 BPM. The opening bar counts in.
EASY = """
00000000
10001000 10002000 10001000 20002000
10101000 20102000 10101010 20002000
10002000 10002000 10102000 20201000
10101010 20202020 10102020 10000000
"""
NORMAL = """
00000000
10102010 10102020 10102010 20112000
10112010 20102020 10112011 20221000
10201020 10221020 10102011 20201010
10112011 20221022 11221122 10000000
"""
MELODY = [
    (74, 76, 81, 0, 78, 0, 76, 0), (74, 0, 71, 74, 76, 0, 69, 0),
    (71, 74, 76, 0, 81, 0, 83, 81), (78, 0, 76, 0, 74, 0, 0, 0),
    (81, 0, 83, 81, 78, 0, 74, 0), (76, 78, 81, 0, 83, 0, 81, 0),
    (78, 76, 74, 71, 69, 71, 74, 76), (74, 0, 0, 0, 0, 0, 0, 0),
]


def audio():
    samples = array('f', [0]) * (35 * RATE)
    noise = Random(120)

    def note(step, midi, duration, gain, bass=False):
        start = round(step * RATE / 4)
        freq = 440 * 2 ** ((midi - 69) / 12)
        for i in range(int(duration * RATE)):
            t = i / RATE
            phase = 2 * pi * freq * t
            tone = sin(phase) + .35 * sin(2 * phase)
            if not bass:
                tone += .25 * sin(3.01 * phase) * exp(-12 * t)
            samples[start+i] += gain * tone * min(1, 500*t) * exp(-7*t/duration)

    for step in range(0, 8, 2):
        note(step, 88 if step == 0 else 81, .15, .31)
    for bar in range(16):
        beat = 8 * (bar + 1)
        root = (38, 35, 31, 33, 35, 31, 33, 38)[bar % 8]
        for n, pitch in enumerate(MELODY[bar % 8]):
            if pitch:
                note(beat+n, pitch, .8, .22)
                if bar >= 8:
                    note(beat+n, pitch-12, .7, .11)
            if bar == 15 and n:
                break
            if n in (0, 3, 4, 6):
                note(beat+n, root + (12 if n == 3 else 0), .72, .24, bass=True)
            start = round((beat+n)*RATE/4)
            for i in range(RATE//5):
                t = i/RATE
                drum = noise.uniform(-1, 1) * exp(-55*t) * (.24 if n%4 == 2 else .055)
                if n%4 == 0:
                    drum += .42 * sin(2*pi*55*t + 12*(1-exp(-42*t))) * exp(-24*t)
                samples[start+i] += drum

    max_peak = max(map(abs, samples))
    pcm = array('h', (round(30000*x/max_peak) for x in samples))
    if sys.byteorder == 'big':
        pcm.byteswap()
    out = BytesIO()
    with wave.open(out, 'wb') as wav:
        wav.setparams((1, 2, RATE, 0, 'NONE', 'NONE'))
        wav.writeframes(pcm.tobytes())
    return out.getvalue()


def chart(course, level, bars):
    return f'COURSE:{course}\nLEVEL:{level}\n#START\n' + ''.join(bar+',\n' for bar in bars.split()) + '#END\n'


if __name__ == '__main__':
    tja = 'TITLE:Rooftop\nBPM:120\nWAVE:Rooftop.wav\nOFFSET:0\nDEMOSTART:2\n'
    tja += chart('Easy', 2, EASY) + '\n' + chart('Normal', 4, NORMAL)
    with ZipFile(sys.argv[1], 'w', ZIP_DEFLATED) as songs:
        songs.writestr('Rooftop/Rooftop.tja', tja)
        songs.writestr('Rooftop/Rooftop.wav', audio())
