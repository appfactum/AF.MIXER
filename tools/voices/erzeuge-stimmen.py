"""Erzeugt die mitgelieferten Sätze des Vocoders (µ-Law, 22 050 Hz, mono) mit der freien Sprachausgabe eSpeak NG.

Aufruf: python3 erzeuge-stimmen.py <Zielordner>   (braucht: pip install espeakng_loader numpy scipy)
"""
import ctypes
import sys

import espeakng_loader
import numpy as np
from scipy.signal import resample_poly

RATE = 22050
SENTENCES = [
    # Kennung, Stimme, Tempo (Wörter je Minute), Grundhöhe, Text
    ("machine", b"en-us", 150, 42, "Welcome to the machine."),
    ("signal", b"en-us", 140, 40, "Follow the signal."),
    ("electric", b"en-us", 140, 48, "We are electric."),
    ("count", b"en-us", 120, 45, "One. Two. Three. Four."),
    ("dance", b"en-us", 160, 45, "Dance with the machines."),
    ("synthesizer", b"en-us", 130, 40, "Synthesizer."),
    ("stars", b"en-us", 135, 50, "Silver stars above the city."),
    ("engine-room", b"en-us", 145, 42, "Down in the engine room."),
    ("music", b"en-us", 135, 42, "Music for machines."),
]


def speak(library, sentence_voice, speed, pitch, text, chunks):
    chunks.clear()
    library.espeak_SetVoiceByName(sentence_voice)
    library.espeak_SetParameter(1, speed, 0)
    library.espeak_SetParameter(3, pitch, 0)
    data = text.encode()
    library.espeak_Synth(data, len(data) + 1, 0, 1, 0, 1, None, None)
    library.espeak_Synchronize()
    return np.concatenate(chunks) / 32768.0


def vowels():
    """Gehaltene Vokale A – O – I – U aus einer Pulsfolge und vier Formanten (für Chöre)."""
    formants = [(730, 1090, 2440, 3400), (570, 840, 2410, 3300), (270, 2290, 3010, 3700), (300, 870, 2240, 3200)]
    length = RATE * 4
    time = np.arange(length) / RATE
    phase = np.cumsum(110 * (1 + 0.006 * np.sin(2 * np.pi * 5.2 * time)) / RATE)
    source = np.diff(np.floor(phase), prepend=0.0) + np.random.default_rng(3).normal(0, 0.004, length)
    place = np.clip(time - 0.5, 0, 2.999)
    index = np.floor(place).astype(int)
    blend = np.clip((place - index - 0.6) / 0.4, 0, 1)
    result = np.zeros(length)
    for number, (gain, width) in enumerate(((1.0, 80), (0.6, 100), (0.35, 140), (0.2, 180))):
        table = np.array([formant[number] for formant in formants], float)
        frequency = table[index] * (1 - blend) + table[index + 1] * blend
        one = two = 0.0
        radius = np.exp(-np.pi * width / RATE)
        cosine = 2 * radius * np.cos(2 * np.pi * frequency / RATE)
        for position in range(length):
            value = source[position] * (1 - radius) + cosine[position] * one - radius * radius * two
            two, one = one, value
            result[position] += gain * value
    return result


def write(path, samples):
    samples = np.asarray(samples, float)
    audible = np.flatnonzero(np.abs(samples) > 0.01 * np.abs(samples).max())
    samples = samples[max(0, audible[0] - 200):audible[-1] + 600]
    fade = min(300, len(samples) // 4)
    samples[-fade:] *= np.linspace(1, 0, fade)
    samples = samples / np.abs(samples).max() * 0.9
    encoded = np.sign(samples) * np.log1p(255 * np.abs(samples)) / np.log(256)
    np.round(encoded * 127).astype(np.int8).tofile(path)
    print(path, round(len(samples) / RATE, 2), "s")


def main(target):
    library = ctypes.CDLL(espeakng_loader.get_library_path())
    chunks = []

    @ctypes.CFUNCTYPE(ctypes.c_int, ctypes.POINTER(ctypes.c_short), ctypes.c_int, ctypes.c_void_p)
    def collect(wave, count, _events):
        if wave and count:
            chunks.append(np.ctypeslib.as_array(wave, (count,)).copy())
        return 0

    rate = library.espeak_Initialize(1, 0, espeakng_loader.get_data_path().encode(), 0)
    library.espeak_SetSynthCallback(collect)
    for identifier, voice, speed, pitch, text in SENTENCES:
        samples = speak(library, voice, speed, pitch, text, chunks)
        write(f"{target}/{identifier}.voice", resample_poly(samples, RATE, rate))
    write(f"{target}/vowels.voice", vowels())


if __name__ == "__main__":
    main(sys.argv[1])
