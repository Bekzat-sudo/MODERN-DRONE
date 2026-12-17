"""The bench's handling sounds, cut from real recordings.

Every take is a CC0 recording from freesound.org: public domain, so nothing has to be credited and nothing
constrains the build. The ids below are the sounds themselves; the script fetches each one, finds its loudest
window, cuts the response short, levels it and writes a 48 kHz mono WAV into Resources/Audio/Menu, where
UI/MenuSounds.cs loads it by name.

Freesound serves the master file only to a signed-in client, so what is fetched is the public 128 kbit/s preview.
For a tick of a fifth of a second that is beyond hearing; re-cut from the masters if a take is ever extended.

    python Tools/Audio/menu_sfx.py          # needs numpy and ffmpeg on PATH

Takes chosen 18 December 2026, against three candidates each. The ones passed over are in CANDIDATES, so a take
can be swapped without searching again.
"""
import os, re, subprocess, sys, urllib.request, wave
import numpy as np

SR = 48000
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', '_Project', 'Resources', 'Audio', 'Menu'))
CACHE = os.path.join(HERE, '.cache')

# object -> (freesound id, uploader id, length of the take in seconds, what it is)
TAKES = {
    'map':         (731484, 10194618, 0.50, 'paper_rustling_03 - the topo sheet dragged over the boards'),
    'log':         (860360, 19004943, 0.40, 'Page Turn - a thicker, shorter page'),
    'wrench':      (543692, 11635935, 0.35, 'WrenchHit - steel meeting wood'),
    'goggles':     (556261,  9250976, 0.45, 'Foley object pick up - foam and a plastic shell'),
    'transmitter': (755835, 16303724, 0.22, 'Arcade stick shaft - a stick let go against its stop'),
    'radio':       (842480, 10196790, 0.25, 'Switch-090 - a detent on the tuning knob'),
    'switch':      (556636, 10713160, 0.30, 'Toggle switch On Off - the toggle thrown'),
    'drone':       (802605,  3501916, 0.40, 'Plastic bottle bonks - a carbon frame tapped'),
    'select':      (452621,   612689, 0.30, 'Finger tap table wood - the knock of leaving the bench'),
}

CANDIDATES = {  # passed over, kept so a take can be swapped without searching again
    'map':         [(181774, 3153523, 'rustling paper'), (447931, 9159316, 'Unfold a map')],
    'log':         [(811255, 16272804, 'PageTurn'), (144110, 401105, 'Page Turn 1')],
    'wrench':      [(835173, 10594370, 'wrench_impact'), (198299, 1648170, 'alligator wrench')],
    'goggles':     [(853556, 14633397, 'Velcro Strap'), (267713, 3666787, 'Velcro')],
    'transmitter': [(497116, 9996727, 'Xbox 360 analogue stick click'), (761550, 15559134, 'JoyStick')],
    'radio':       [(629301, 13885154, 'Press radio knob'), (477706, 9961300, 'Rack button snap')],
    'switch':      [(878244, 19512113, 'UI Toggle Switch On'), (879759, 2008926, 'Rocker switch')],
    'drone':       [(329545, 1442200, 'Quadcopter startup clicks'), (754302, 14669304, 'Tapping on waterbottle')],
    'select':      [(427393, 8617763, 'Tap on wooden table'), (799581, 11422480, 'TAP TAP TAP')],
}


def fetch(sound_id, uploader_id):
    """The sound's public preview, cached so a re-run costs nothing."""
    os.makedirs(CACHE, exist_ok=True)
    dst = os.path.join(CACHE, '%d.mp3' % sound_id)
    if not os.path.exists(dst):
        url = 'https://cdn.freesound.org/previews/%d/%d_%d-hq.mp3' % (sound_id // 1000, sound_id, uploader_id)
        req = urllib.request.Request(url, headers={'User-Agent': 'MODERN DRONE build'})
        with urllib.request.urlopen(req, timeout=90) as r, open(dst, 'wb') as f:
            f.write(r.read())
    return dst


def decode(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype='<f4').astype(np.float64)


def onset(x, n):
    """Where the take starts: the loudest window of n samples, backed up to the attack in front of it."""
    hop = SR // 100
    if len(x) <= n:
        return 0
    energy = np.add.reduceat(x * x, np.arange(0, len(x), hop))
    run = np.convolve(energy, np.ones(max(1, n // hop)), 'valid')
    start = int(np.argmax(run)) * hop
    floor = 0.06 * np.abs(x[start:start + n]).max()
    for i in range(min(start, int(0.08 * SR))):
        if abs(x[start - i]) < floor:
            return max(0, start - i + int(0.004 * SR))
    return start


def cut(x, seconds):
    n = int(seconds * SR)
    y = x[onset(x, n):][:n].copy()
    if len(y) < n:
        y = np.pad(y, (0, n - len(y)))
    y -= y.mean()
    rise = int(0.003 * SR)
    y[:rise] *= np.linspace(0, 1, rise)
    fall = max(int(0.04 * SR), int(0.25 * n))
    y[-fall:] *= np.linspace(1, 0, fall) ** 1.5    # the tail dies away rather than being chopped
    peak = np.abs(y).max()
    if peak > 0:
        y *= 0.84 / peak                            # level the takes; MenuSounds sets the volume of each
    return np.clip(y * 32767, -32768, 32767).astype('<i2')


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, (sound_id, uploader_id, seconds, what) in sorted(TAKES.items()):
        pcm = cut(decode(fetch(sound_id, uploader_id)), seconds)
        path = os.path.join(OUT, 'menu_%s.wav' % name)
        with wave.open(path, 'wb') as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm.tobytes())
        print('menu_%-12s %4d ms  freesound #%-7d %s' % (name, seconds * 1000, sound_id, what))


if __name__ == '__main__':
    sys.exit(main())
