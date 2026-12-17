"""
Synthesises the workbench's hover sounds into Assets/_Project/Resources/Audio/Menu.

  python Tools/Audio/menu_sounds.py [out = Assets/_Project/Resources/Audio/Menu]

Needs numpy only. Nothing is sampled or downloaded: every take is built from shaped noise and damped sine modes,
which is what small handling sounds are made of - a broadband transient plus a short decay whose brightness and
length say what the thing is made of. Paper is dense high noise in short gusts; a steel wrench is a few inharmonic
modes ringing for a moment; foam and plastic are the same modes damped almost at once. Keeping them synthetic also
keeps the menu free of sample licences.

Mono, 48 kHz, 16-bit, peak-normalised to -3 dBFS, with a 3 ms fade in and out so nothing clicks.
"""
import os, sys, wave
import numpy as np

SR = 48000
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "_Project", "Resources", "Audio", "Menu")
rng = np.random.default_rng(20261217)


def noise(seconds):
    return rng.standard_normal(int(SR * seconds))


def band(x, low, high):
    """Zero-phase band-pass through the spectrum (no scipy here)."""
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1.0 / SR)
    gain = np.ones_like(f)
    gain[f < low] = 0.0
    gain[f > high] = 0.0
    # soften both edges over a third of an octave, or the cut rings
    edge = (f >= low) & (f < low * 1.26)
    gain[edge] = (f[edge] - low) / (low * 0.26)
    edge = (f <= high) & (f > high / 1.26)
    gain[edge] = (high - f[edge]) / (high - high / 1.26)
    return np.fft.irfft(spec * gain, n=len(x))


def decay(n, seconds):
    return np.exp(-np.arange(n) / (SR * seconds))


def modes(freqs, life, seconds):
    """Damped sine modes: the ring of a struck solid. Higher modes die sooner, as they do in metal."""
    n = int(SR * seconds)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for i, f in enumerate(freqs):
        f = f * (1.0 + rng.uniform(-0.02, 0.02))
        out += np.sin(2 * np.pi * f * t + rng.uniform(0, 2 * np.pi)) * np.exp(-t / (life / (1.0 + i * 0.6))) / (i + 1)
    return out


def gusts(seconds, count, low, high, length):
    """Short bursts of band-limited noise at random times: what a sheet of paper does when it is moved."""
    n = int(SR * seconds)
    out = np.zeros(n)
    for _ in range(count):
        d = length * rng.uniform(0.6, 1.5)
        burst = band(noise(d), low, high) * decay(int(SR * d), d * 0.35)
        start = rng.integers(0, max(1, n - len(burst)))
        out[start:start + len(burst)] += burst * rng.uniform(0.4, 1.0)
    return out


def save(name, x, peak_db=-3.0):
    x = np.asarray(x, dtype=np.float64)
    fade = int(SR * 0.003)
    if len(x) > 2 * fade:
        x[:fade] *= np.linspace(0, 1, fade)
        x[-fade:] *= np.linspace(1, 0, fade)
    peak = np.max(np.abs(x))
    if peak > 0:
        x = x / peak * (10 ** (peak_db / 20))
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(f"{name:16s} {len(x) / SR:.2f}s")


def main():
    # Map: a big sheet of paper shifted on the bench - dense high noise in two or three gusts.
    save("menu_map", gusts(0.42, 7, 1800, 11000, 0.07))

    # Log book: the same paper, but thicker and fewer sheets, so lower and shorter.
    save("menu_log", gusts(0.30, 4, 1100, 7000, 0.06))

    # Wrench: forged steel on a wooden bench - inharmonic modes over a dull wooden knock.
    n = int(SR * 0.45)
    save("menu_wrench", modes([2100, 3380, 5240, 7700], 0.30, 0.45) * 0.8
         + band(noise(0.45), 120, 900) * decay(n, 0.035) * 0.6)

    # Drone: a carbon frame tapped - bright and nearly dead, plus a blade ticking round.
    n = int(SR * 0.35)
    tick = np.zeros(n)
    for k in range(3):
        at = int(SR * (0.05 + 0.085 * k))
        t = band(noise(0.02), 2500, 9000) * decay(int(SR * 0.02), 0.006)
        tick[at:at + len(t)] += t * (0.5 - 0.1 * k)
    save("menu_drone", modes([1450, 2600, 4100], 0.055, 0.35) * 0.7 + tick)

    # Goggles: foam and a plastic shell - the same kind of modes, damped almost at once.
    n = int(SR * 0.30)
    save("menu_goggles", modes([700, 1180, 1900], 0.05, 0.30) * 0.5
         + band(noise(0.30), 300, 2600) * decay(n, 0.05) * 0.9)

    # Transmitter: a gimbal let go - a spring-loaded stick returning to centre and tapping its stop.
    n = int(SR * 0.28)
    click = np.zeros(n)
    for at, level in ((0.0, 1.0), (0.055, 0.45)):
        i = int(SR * at)
        c = band(noise(0.012), 1200, 6500) * decay(int(SR * 0.012), 0.0035)
        click[i:i + len(c)] += c * level
    save("menu_transmitter", click + modes([320, 640], 0.07, 0.28) * 0.25)

    # Radio: a detent on the tuning knob - one dry click with a trace of the plastic body.
    n = int(SR * 0.22)
    out = np.zeros(n)
    det = band(noise(0.01), 900, 5200) * decay(int(SR * 0.01), 0.0025)
    out[:len(det)] += det
    save("menu_radio", out + modes([480, 980], 0.04, 0.22) * 0.3)

    # Power switch: a toggle thrown - two metal clicks a few ms apart.
    n = int(SR * 0.25)
    sw = np.zeros(n)
    for at, level in ((0.0, 1.0), (0.018, 0.7)):
        i = int(SR * at)
        c = band(noise(0.008), 1800, 9000) * decay(int(SR * 0.008), 0.002)
        sw[i:i + len(c)] += c * level
    save("menu_switch", sw + modes([1500, 2400], 0.02, 0.25) * 0.3)

    # Picking an object up: a soft wooden thump off the bench top, under every screen that opens.
    n = int(SR * 0.30)
    save("menu_select", band(noise(0.30), 90, 1400) * decay(n, 0.045) + modes([160, 310], 0.09, 0.30) * 0.4)


if __name__ == "__main__":
    main()
