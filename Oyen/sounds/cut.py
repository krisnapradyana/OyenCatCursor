# Cuts single key presses out of two recordings of typing, and evens out their loudness.
# Usage: python cut.py first.wav second.wav   (44100 Hz, mono, 16 bit; made from the mp3 files with ffmpeg)
import array, math, os, sys, wave
R = 44100
# Start and latest end of each press in milliseconds. Each has quiet before it and ends before the next one.
CUTS = {'real-a': [(1576, 1742), (1750, 1920), (2203, 2395), (2961, 3150), (4612, 4800), (5015, 5200), (7204, 7390)],
        'real-b': [(114, 216), (629, 742), (808, 960), (968, 1145), (1153, 1269), (1804, 1942), (2161, 2243)]}
LOUD, TOP = 0.11, 0.90  # loudness of the loudest 50 ms, and the highest peak

def read(path):
    w = wave.open(path); assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (R, 1, 2)
    a = array.array('h'); a.frombytes(w.readframes(w.getnframes())); return [v / 32768 for v in a]

def cut(x, start, end):
    at, stop = int(start * R / 1000), int(end * R / 1000)
    look = x[at - 176:at + 1764]; edge = 0.12 * max(map(abs, look))
    at += next(i for i, v in enumerate(look) if abs(v) > edge) - 176 - 66  # 1.5 ms before the sound begins
    s = x[at:stop]
    k = math.exp(-2 * math.pi * 70 / R); low = s[0]; out = []               # rumble below 70 Hz goes
    for v in s: low = k * low + (1 - k) * v; out.append(v - low)
    fade = int(0.030 * R); n = len(out)
    out = [v * min(1, i / 44) * min(1, (n - 1 - i) / fade) for i, v in enumerate(out)]
    w = int(0.05 * R); total = best = sum(v * v for v in out[:w])
    for i in range(w, n): total += out[i] ** 2 - out[i - w] ** 2; best = max(best, total)
    gain = LOUD / math.sqrt(best / w); raw = max(map(abs, out)) * gain
    bend = lambda v: v if abs(v) < 0.6 else math.copysign(0.6 + (TOP - 0.6) * math.tanh((abs(v) - 0.6) / (TOP - 0.6)), v)
    return [bend(v * gain) for v in out], gain, raw

for name, path in zip(CUTS, sys.argv[1:]):
    x = read(path)
    for i, (start, end) in enumerate(CUTS[name]):
        s, gain, raw = cut(x, start, end)
        with wave.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), f'{name}-{i + 1}.wav'), 'wb') as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
            w.writeframes(array.array('h', [int(v * 32767) for v in s]).tobytes())
        first = [max(map(abs, s[j:j + 221])) for j in range(0, len(s), 221)]
        print(f'{name}-{i+1} {len(s)/R*1000:.0f} ms gain {gain:.2f} peak before limiting {raw:.2f} | ' + ' '.join(f'{v:.1f}'.lstrip('0') for v in first))
