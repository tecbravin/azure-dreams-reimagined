"""Render the tower trap sounds the way the PS1 sound driver plays them (Resources/Sfx/Retail/Trap*.wav).

Unlike extract_retail_sfx.py this emulates the SPU voice that start_sound_effect_program_voices (decomp
src/engine/audio/sequence) keys on: sample looping from the ADPCM block flags, the VAB tone's ADSR envelope,
libspu's centre-note/fine pitch, the driver's volume formula and, for tones with mode bit 4 (0x817/0x818), the
reverb set up by init_audio_subsystem (SPU_REV_MODE_STUDIO_C, depth 0x3C00).
Approximations: the SPU's 4-point Gaussian table is replaced by a computed Gaussian kernel, and the reverb's
22.05 kHz resampling filter by a two-sample average / linear interpolation.
"""

import argparse
import math
from pathlib import Path
import struct
import wave

from extract_retail_sfx import BANKS, PREDICTORS, RATE

TRAP_COMMANDS = (0x50D, 0x520, 0x601, 0x608, 0x611, 0x612, 0x613, 0x614, 0x615, 0x701, 0x705, 0x70A, 0x817, 0x818)
TICK = RATE // 30            # dungeon logic tick
SHAKE_TICKS = (0, 8, 16, 24)  # update_long_lived_trap_effect: 0x818 while (timer & 7) == 0, timer 32 -> 1

# libspu "Studio C" (large studio) work area preset, 0x6FE0 bytes.
REVERB_SIZE = 0x6FE0 // 2
REVERB_NAMES = ("dAPF1 dAPF2 vIIR vCOMB1 vCOMB2 vCOMB3 vCOMB4 vWALL vAPF1 vAPF2 mLSAME mRSAME mLCOMB1 mRCOMB1 "
                "mLCOMB2 mRCOMB2 dLSAME dRSAME mLDIFF mRDIFF mLCOMB3 mRCOMB3 mLCOMB4 mRCOMB4 dLDIFF dRDIFF "
                "mLAPF1 mRAPF1 mLAPF2 mRAPF2 vLIN vRIN").split()
REVERB_VALUES = (0x00E3, 0x00A9, 0x6F60, 0x4FA8, 0xBCE0, 0x4510, 0xBEF0, 0xA680, 0x5680, 0x52C0, 0x0DFB, 0x0B58,
                 0x0D09, 0x0A3C, 0x0BD9, 0x0973, 0x0B59, 0x08DA, 0x08D9, 0x05E9, 0x07EC, 0x04B0, 0x06EF, 0x03D2,
                 0x05EA, 0x031D, 0x031C, 0x0238, 0x0154, 0x00AA, 0x8000, 0x8000)
REVERB_DEPTH = 0x3C00 / 0x8000

SIGMA2 = 0.323
GAUSS = []
for phase in range(256):
    weights = [math.exp(-(k - 1 - phase / 256) ** 2 / (2 * SIGMA2)) for k in range(4)]
    total = sum(weights)
    GAUSS.append(tuple(w / total for w in weights))


def clamp16(value):
    return -32768 if value < -32768 else 32767 if value > 32767 else value


def voice_samples(data, start, size):
    """Decoded samples in SPU order, following the loop flags. Ends at an end block without repeat."""
    address, repeat = start, start
    previous = older = 0
    while True:
        frame = data[address:address + 16]
        predictor, shift, flags = frame[0] >> 4, frame[0] & 15, frame[1]
        if flags & 4:
            repeat = address
        a, b = PREDICTORS[min(predictor, 4)]
        for packed in frame[2:]:
            for nibble in (packed & 15, packed >> 4):
                signed = nibble - 16 if nibble >= 8 else nibble
                value = clamp16(((signed << 12) >> (9 if shift > 12 else shift)) +
                                ((previous * a + older * b + 32) >> 6))
                older, previous = previous, value
                yield value
        if flags & 1:
            if not flags & 2:
                return
            address = repeat
        else:
            address += 16
            if address >= start + size:
                return


class Envelope:
    def __init__(self, adsr1, adsr2):
        self.level, self.wait, self.phase = 0, 0, 0
        self.sustain_level = ((adsr1 & 15) + 1) * 0x800
        # (shift, step, exponential) for attack, decay, sustain.
        self.rates = (
            ((adsr1 >> 10) & 31, 7 - ((adsr1 >> 8) & 3), bool(adsr1 & 0x8000)),
            ((adsr1 >> 4) & 15, -8, True),
            ((adsr2 >> 8) & 31,
             -8 + ((adsr2 >> 6) & 3) if adsr2 & 0x4000 else 7 - ((adsr2 >> 6) & 3), bool(adsr2 & 0x8000)),
        )

    def tick(self):
        if self.wait:
            self.wait -= 1
        if not self.wait:
            shift, value, exponential = self.rates[self.phase]
            cycles = 1 << max(0, shift - 11)
            step = value << max(0, 11 - shift)
            if exponential and step > 0 and self.level > 0x6000:
                cycles *= 4
            if exponential and step < 0:
                step = (step * self.level) >> 15
            self.wait = cycles
            self.level = max(0, min(0x7FFF, self.level + step))
            if self.phase == 0 and self.level >= 0x7FFF:
                self.phase, self.wait = 1, 0
            if self.phase == 1 and self.level <= self.sustain_level:
                self.phase, self.wait = 2, 0
        return self.level


def tones(command, data, header, body):
    """The voices start_sound_effect_program_voices keys on for this selector."""
    if data[header:header + 4] != b"pBAV":
        raise ValueError(f"Missing VAB signature for command {command:#x}")
    program_count, _, sample_count = struct.unpack_from("<3H", data, header + 0x12)
    program = (command & 0xFF) >> 4
    if command >> 8 == 8:
        program += 16
    note = 28 + (command & 15) * 4          # decode_audio_selector: ((cmd & 15) << 10) + 0x1C00
    master = data[header + 0x18]
    entry = header + 0x20 + program * 16
    tone_count, program_volume, program_pan = data[entry], data[entry + 1], data[entry + 4]
    packed = sum(data[header + 0x20 + p * 16] > 0 for p in range(program))
    sample_table = header + 0x820 + 512 * program_count
    lengths = struct.unpack_from(f"<{sample_count + 1}H", data, sample_table)
    for index in range(tone_count):
        tone = data[header + 0x820 + packed * 512 + index * 32:][:32]
        if not tone[6] <= note <= tone[7]:
            continue
        sample = struct.unpack_from("<H", tone, 22)[0]
        center, shift = tone[4], tone[5]
        root = (center - 1) + (0x7F - shift) / 128 if shift else center
        pitch = min(0x3FFF, int(0x1000 * 2 ** ((note - root) / 12)))
        # The driver's integer volume chain, at the default effect volume 0x7F.
        volume = (master * program_volume * tone[2]) >> 7
        pan = max(0, min(0x7F, data[header + 0x19] + program_pan + tone[3] - 0x80))
        if pan >= 0x40:
            right, left = volume, ((0x40 - (pan & 0x3F)) * (volume << 1)) >> 7
        else:
            left, right = volume, (pan * (volume << 1)) >> 7
        left, right = [((((side * master) >> 7) * 0x7F) >> 7) / 0x4000 for side in (left, right)]
        adsr1, adsr2 = struct.unpack_from("<2H", tone, 16)
        yield dict(start=body + 8 * sum(lengths[:sample]), size=8 * lengths[sample], pitch=pitch,
                   left=left, right=right, adsr=(adsr1, adsr2), reverb=bool(tone[1] & 4))


def play_voice(data, tone, limit):
    """Mono voice output (after the envelope) until it ends, falls silent or reaches the limit."""
    source = voice_samples(data, tone["start"], tone["size"])
    envelope = Envelope(*tone["adsr"])
    history = [0, 0, 0, next(source, 0)]
    counter, output, started = 0, [], False
    while len(output) < limit:
        level = envelope.tick()
        started |= level > 0
        if started and level == 0:
            break
        weights = GAUSS[(counter >> 4) & 0xFF]
        value = sum(w * s for w, s in zip(weights, history))
        output.append(value * level / 0x8000)
        counter += tone["pitch"]
        while counter >= 0x1000:
            counter -= 0x1000
            sample = next(source, None)
            if sample is None:
                return output
            history = history[1:] + [sample]
    return output


def reverberate(send_left, send_right, tail_limit=RATE * 4):
    registers = dict(zip(REVERB_NAMES, REVERB_VALUES))
    volume = {k: (v - 0x10000 if v & 0x8000 else v) / 0x8000 for k, v in registers.items() if k[0] == "v"}
    at = {k: v * 4 for k, v in registers.items() if k[0] != "v"}   # register units of 8 bytes -> halfwords
    buffer = [0.0] * REVERB_SIZE
    base = 0
    out_left, out_right = [], []
    length = len(send_left) // 2 + 1
    quiet = 0
    for n in range(length + tail_limit // 2):
        def read(offset):
            return buffer[(base + offset) % REVERB_SIZE]

        def write(offset, value):
            buffer[(base + offset) % REVERB_SIZE] = clamp16(value)

        pair = slice(n * 2, n * 2 + 2)
        left_in = sum(send_left[pair]) / 2 * volume["vLIN"]
        right_in = sum(send_right[pair]) / 2 * volume["vRIN"]
        for target, source, signal in (("mLSAME", "dLSAME", left_in), ("mRSAME", "dRSAME", right_in),
                                       ("mLDIFF", "dRDIFF", left_in), ("mRDIFF", "dLDIFF", right_in)):
            old = read(at[target] - 1)
            write(at[target], (signal + read(at[source]) * volume["vWALL"] - old) * volume["vIIR"] + old)
        result = []
        for side in "LR":
            value = sum(volume[f"vCOMB{i}"] * read(at[f"m{side}COMB{i}"]) for i in range(1, 5))
            value = clamp16(value)
            for stage in (1, 2):
                delayed = read(at[f"m{side}APF{stage}"] - at[f"dAPF{stage}"])
                value = clamp16(value - volume[f"vAPF{stage}"] * delayed)
                write(at[f"m{side}APF{stage}"], value)
                value = clamp16(value * volume[f"vAPF{stage}"] + delayed)
            result.append(value * REVERB_DEPTH)
        out_left.append(result[0])
        out_right.append(result[1])
        base = (base + 1) % REVERB_SIZE
        if n >= length:
            quiet = quiet + 1 if max(map(abs, result)) < 12 else 0
            if quiet > RATE // 8:
                break

    def upsample(values):
        output = []
        for i, value in enumerate(values):
            following = values[i + 1] if i + 1 < len(values) else 0.0
            output += (value, (value + following) / 2)
        return output

    return upsample(out_left), upsample(out_right)


def render(command, data, header, body, starts=(0,)):
    """Stereo frames for one selector keyed on at each start (in samples). A new key-on cuts the previous voice
    (audio_stop_matching_effect_voices); the reverb keeps ringing."""
    voices = list(tones(command, data, header, body))
    if not voices:
        raise ValueError(f"No playable tones for command {command:#x}")
    played = []
    for index, start in enumerate(starts):
        limit = starts[index + 1] - start if index + 1 < len(starts) else RATE * 8
        played += [(start, tone, play_voice(data, tone, limit)) for tone in voices]
    total = max(start + len(samples) for start, _, samples in played)
    dry = [[0.0] * total, [0.0] * total]
    send = [[0.0] * total, [0.0] * total]
    for start, tone, samples in played:
        for channel, gain in enumerate((tone["left"], tone["right"])):
            for i, sample in enumerate(samples):
                value = sample * gain
                dry[channel][start + i] += value
                if tone["reverb"]:
                    send[channel][start + i] += value
    if any(tone["reverb"] for tone in voices):
        wet = reverberate(*send)
        size = max(total, len(wet[0]))
        dry = [[(dry[c][i] if i < total else 0.0) + (wet[c][i] if i < len(wet[c]) else 0.0) for i in range(size)]
               for c in range(2)]
    frames = [[int(clamp16(round(v))) for v in channel] for channel in dry]
    end = len(frames[0])
    while end > 1 and abs(frames[0][end - 1]) < 4 and abs(frames[1][end - 1]) < 4:
        end -= 1
    return [channel[:end] for channel in frames]


def main():
    project = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--files", type=Path, default=project.parent / "extracted_assets/files")
    parser.add_argument("--output", type=Path, default=project / "Assets/AzureDreams/Resources/Sfx/Retail")
    args = parser.parse_args()
    banks = {}
    jobs = [(command, f"Trap{command:03X}", (0,)) for command in TRAP_COMMANDS]
    jobs.append((0x818, "Trap818x4", tuple(tick * TICK for tick in SHAKE_TICKS)))
    for command, name, starts in jobs:
        filename, header, body = BANKS[command >> 8]
        data = banks.setdefault(filename, (args.files / filename).read_bytes())
        left, right = render(command, data, header, body, starts)
        channels = 1 if left == right else 2
        samples = left if channels == 1 else [v for frame in zip(left, right) for v in frame]
        with wave.open(str(args.output / f"{name}.wav"), "wb") as wav:
            wav.setparams((channels, 2, RATE, 0, "NONE", "not compressed"))
            wav.writeframes(struct.pack(f"<{len(samples)}h", *samples))
        print(f"{name}  {len(left) / RATE:.3f}s  {channels}ch  peak {max(map(abs, samples))}")


if __name__ == "__main__":
    main()
