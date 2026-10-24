"""Builds every sound of Color Bullet into Assets/Resources/Audio (16-bit mono WAV, 44.1 kHz).

Usage, from the repository root:  python Tools/AudioGen/build_audio.py <path to the Bleeps n Bloops pack>

Sound effects are copied from CoMiGo's "Bleeps and Bloops" pack (CC0, https://comigo.itch.io/bleeps-n-bloops) under
the role names SoundDirector loads; the two music loops are synthesized here (standard library only, fixed seeds,
byte-identical on every run). A replacement keeps the file name (and Unity GUID).

  music-menu          main menu theme, seamless loop (8 bars, 92 bpm, A minor)
  music-game          gameplay theme, seamless loop (16 bars, 140 bpm, E minor, drums)
  sfx-shoot           default bullet              sfx-shotgun        shotgun blast
  sfx-sniper-charge   sniper charge starts        sfx-sniper         sniper shot
  sfx-grenade         grenade launched            sfx-grenade-blast  grenade explodes
  sfx-enemy-shoot     enemy bullet                sfx-enemy-hit-1..3 enemy takes a hit
  sfx-enemy-die-1..3  enemy dies                  sfx-player-hit     player takes a hit
  sfx-powerup         colour pool picked up       sfx-powerdown      colour upgrade runs out
  sfx-gameover        player dies                 ui-click           button click
"""
import math
import pathlib
import random
import shutil
import struct
import sys
import wave

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Assets/Resources/Audio"
RATE = 44100
TAU = 2 * math.pi

# role name -> file in the pack
EFFECTS = {
    "sfx-shoot": "ShootShort",
    "sfx-shotgun": "HeavyShot_01",
    "sfx-sniper-charge": "ElectroZap",
    "sfx-sniper": "HeavyZap",
    "sfx-grenade": "ZapLauncher_01",
    "sfx-grenade-blast": "GravityBomb_01",
    "sfx-enemy-shoot": "Shoot_03",
    "sfx-enemy-hit-1": "SmallImpact_01",
    "sfx-enemy-hit-2": "SmallImpact_02",
    "sfx-enemy-hit-3": "SmallImpact_03",
    "sfx-enemy-die-1": "BlastImpact_01",
    "sfx-enemy-die-2": "BlastImpact_02",
    "sfx-enemy-die-3": "BlastImpact_03",
    "sfx-player-hit": "Impact_01",
    "sfx-powerup": "PowerUp_01",
    "sfx-powerdown": "Bounce",
    "sfx-gameover": "Shutdown",
    "ui-click": "Press_03",
}


# ---------------------------------------------------------------- building blocks

def silence(seconds):
    return [0.0] * int(seconds * RATE)


def midi(note):
    return 440.0 * 2 ** ((note - 69) / 12)


def osc(kind, phase, duty=0.5):
    """One sample of a waveform at phase in [0, 1)."""
    if kind == "sine":
        return math.sin(TAU * phase)
    if kind == "triangle":
        return 4 * abs(phase - 0.5) - 1
    if kind == "square":
        return 1.0 if phase < duty else -1.0
    raise ValueError(kind)


def lowpass(samples, cutoff):
    out, y = [], 0.0
    a = 1 - math.exp(-TAU * cutoff / RATE)
    for x in samples:
        y += a * (x - y)
        out.append(y)
    return out


def noise(seconds, rng):
    return [rng.uniform(-1, 1) for _ in range(int(seconds * RATE))]


def mix(target, source, at=0.0, gain=1.0):
    start = int(at * RATE)
    for i, s in enumerate(source):
        j = start + i
        if j >= len(target):
            break
        target[j] += s * gain


def tone(freq, seconds, kind="triangle", duty=0.5, attack=0.005, decay=8.0, sustain=0.0, release=0.03,
         sweep_to=None):
    """A note with attack, exponential decay towards sustain, and a release at its end. Optional pitch sweep."""
    n = int(seconds * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = freq if sweep_to is None else freq * (sweep_to / freq) ** (t / seconds)
        phase = (phase + f / RATE) % 1.0
        env = min(1.0, t / attack) if attack > 0 else 1.0
        env *= sustain + (1 - sustain) * math.exp(-t * decay)
        remaining = seconds - t
        if remaining < release:
            env *= remaining / release
        out.append(osc(kind, phase, duty) * env)
    return out


def envelope(samples, attack, decay):
    return [s * min(1.0, (i / RATE) / attack) * math.exp(-(i / RATE) * decay) for i, s in enumerate(samples)]


def write(name, samples, peak):
    top = max(abs(s) for s in samples) or 1.0
    path = OUTPUT / f"{name}.wav"
    with wave.open(str(path), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s * peak / top)) * 32767)) for s in samples))
    print(f"{path.relative_to(ROOT)}  {len(samples) / RATE:.2f}s")


# ---------------------------------------------------------------- music

def song(bpm, chords, melody, lead_kind, drums):
    """chords: one (root MIDI, third) per bar. melody: (note or None, beats). Returns exactly len(chords) bars."""
    beat = 60.0 / bpm
    bar = 4 * beat
    out = silence(bar * len(chords))
    rng = random.Random(11)

    for b, (root, third) in enumerate(chords):
        start = b * bar
        tones = (root, root + third, root + 7, root + 12)
        if drums:
            # Driving octave bass in eighths, kick on 1 and 3, snare on 2 and 4, closed hats in between.
            for k in range(8):
                note = root - 12 + (12 if k % 2 else 0)
                mix(out, tone(midi(note), beat / 2 * 0.9, "square", decay=6, sustain=0.4), start + k * beat / 2,
                    gain=0.10)
            for k in range(4):
                at = start + k * beat
                if k in (0, 2):
                    mix(out, tone(130, 0.15, "sine", attack=0.001, decay=20, sweep_to=45), at, gain=0.5)
                else:
                    mix(out, envelope(lowpass(noise(0.14, rng), 6000), 0.001, 25), at, gain=0.22)
                mix(out, envelope(noise(0.03, rng), 0.0005, 120), at + beat / 2, gain=0.07)
        else:
            mix(out, tone(midi(root - 12), beat * 2 * 0.95, "triangle", decay=1.5, sustain=0.5), start, gain=0.35)
            mix(out, tone(midi(root - 5), beat * 2 * 0.95, "triangle", decay=1.5, sustain=0.5), start + 2 * beat,
                gain=0.35)
        for k in range(8):  # arpeggio in eighths
            mix(out, tone(midi(tones[k % 4] + 12), beat / 2 * 0.8, "square", duty=0.125, decay=12),
                start + k * beat / 2, gain=0.05)

    at = 0.0
    for note, beats in melody:
        if note is not None:
            mix(out, tone(midi(note), beats * beat * 0.92, lead_kind, duty=0.25, decay=2.5, sustain=0.45, release=0.05),
                at, gain=0.22)
        at += beats * beat
    assert abs(at - len(out) / RATE) < 1 / RATE, "melody length must equal the loop"
    return lowpass(out, 7000)


AM, F, C, G = (57, 3), (53, 4), (60, 4), (55, 4)      # (root, third) per bar, menu
EM, C_LOW, D, G_LOW = (52, 3), (48, 4), (50, 4), (55, 4)  # game

MENU_MELODY = [
    (69, 1.5), (72, 0.5), (76, 2),
    (77, 1), (76, 1), (72, 2),
    (72, 1.5), (74, 0.5), (76, 1), (79, 1),
    (74, 3), (None, 1),
    (69, 1.5), (72, 0.5), (76, 2),
    (77, 1), (79, 1), (81, 2),
    (79, 1), (76, 1), (74, 1), (72, 1),
    (69, 3), (None, 1),
]

GAME_PHRASE = [
    (76, 0.5), (79, 0.5), (83, 1), (81, 0.5), (79, 0.5), (76, 1),
    (72, 1), (76, 0.5), (79, 0.5), (84, 1.5), (83, 0.5),
    (81, 0.5), (79, 0.5), (78, 1), (74, 0.5), (78, 0.5), (81, 1),
    (79, 1.5), (78, 0.5), (76, 1), (None, 1),
    (76, 0.5), (76, 0.5), (79, 0.5), (83, 0.5), (88, 1), (86, 1),
    (84, 0.5), (83, 0.5), (81, 1), (79, 1), (78, 1),
]
GAME_MELODY = (GAME_PHRASE + [(79, 1), (81, 1), (83, 2), (None, 4)]
               + GAME_PHRASE + [(81, 1), (79, 1), (78, 2), (76, 2), (None, 2)])


def main(pack):
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for role, source in EFFECTS.items():
        shutil.copyfile(pack / f"{source}.wav", OUTPUT / f"{role}.wav")
        print(f"{role}.wav  <- {source}.wav")
    write("music-menu", song(92, [AM, F, C, G] * 2, MENU_MELODY, "triangle", drums=False), peak=0.8)
    write("music-game", song(140, [EM, C_LOW, D, G_LOW] * 4, GAME_MELODY, "square", drums=True), peak=0.8)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(pathlib.Path(sys.argv[1]))
