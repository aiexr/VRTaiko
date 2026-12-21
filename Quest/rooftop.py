"""Build the Quest starter songs from original scores, without external samples."""

from array import array
from io import BytesIO
from math import exp, pi, sin
from random import Random
from pathlib import Path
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


# Pitch and drum patterns use the same eighth-note grid.
EXPRESS = [
    (64, 67, 71, 76, 0, 74, 71, 67), (69, 0, 72, 69, 0, 71, 67, 64),
    (62, 66, 69, 74, 0, 72, 69, 66), (67, 0, 71, 67, 0, 69, 66, 62),
    (64, 67, 71, 76, 79, 0, 78, 76), (72, 69, 72, 76, 81, 0, 79, 76),
    (71, 74, 78, 74, 71, 69, 67, 66), (64, 0, 0, 0, 67, 0, 71, 0),
]
UNDERTOW = [
    (69, 0, 0, 72, 0, 76, 0, 0), (79, 0, 0, 76, 0, 72, 74, 0),
    (67, 0, 0, 71, 0, 74, 0, 0), (76, 0, 0, 74, 0, 71, 72, 0),
    (65, 0, 0, 69, 0, 72, 0, 0), (74, 0, 0, 72, 0, 69, 67, 0),
    (64, 0, 0, 68, 0, 71, 0, 0), (69, 0, 0, 0, 0, 64, 0, 0),
]


def audio(bpm, melody, roots, rhythm):
    step_samples = RATE * 30 / bpm
    samples = array('f', [0]) * (round(136 * step_samples) + RATE)
    noise = Random(bpm)

    def note(step, midi, duration, gain, bass=False):
        start = round(step * step_samples)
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
        root = roots[bar % 8]
        for n, pitch in enumerate(melody[bar % 8]):
            if pitch:
                note(beat+n, pitch, .8 * 120/bpm, .22)
                if bar >= 8:
                    note(beat+n, pitch-12, .7, .11)
            if bar == 15 and n:
                break
            if n in rhythm:
                note(beat+n, root + (12 if n == 3 else 0), .72, .24, bass=True)
            start = round((beat+n)*step_samples)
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


def add_song(songs, title, bpm, melody, roots, rhythm, easy, normal):
    tja = f'TITLE:{title}\nBPM:{bpm}\nWAVE:{title}.wav\nPREIMAGE:cover.png\nOFFSET:0\nDEMOSTART:{240/bpm:.3f}\n'
    tja += chart('Easy', 2, easy) + '\n' + chart('Normal', 4, normal)
    songs.writestr(f'{title}/{title}.tja', tja)
    songs.writestr(f'{title}/{title}.wav', audio(bpm, melody, roots, rhythm))
    songs.write(Path(__file__).parent/'covers'/(title+'.png'), f'{title}/cover.png')


if __name__ == '__main__':
    with ZipFile(sys.argv[1], 'w', ZIP_DEFLATED) as songs:
        add_song(songs, 'Rooftop', 120, MELODY, (38,35,31,33,35,31,33,38), (0,3,4,6), EASY, NORMAL)
        add_song(songs, 'Express', 144, EXPRESS, (40,33,38,31,40,33,35,40), (0,2,4,6),
                 '00000000 ' + '10102000 10002000 10102000 20001010 ' * 3 + '10102010 20102010 10201020 10000000',
                 '00000000 ' + '10112010 20102011 10112010 20201020 ' * 3 + '11221020 11221020 20112011 10000000')
        add_song(songs, 'Undertow', 96, UNDERTOW, (33,33,31,31,29,29,28,33), (0,3,5),
                 '00000000 ' + '10010000 20010000 10010000 20000200 ' * 3 + '10010100 20010200 10010120 10000000',
                 '00000000 ' + '10020100 10020120 20010200 20010120 ' * 3 + '10020110 20010220 10020120 10000000')
