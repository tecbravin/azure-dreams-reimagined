"""Leitor dos pacotes .pak de Tao's Adventure (Nintendo DS).

Formato: "xubuyi--19780629", u32 quantidade, (u32 offset, u32 tamanho) por entrada.
Entradas comprimidas: marcador 78 19 29 06 seguido de LZSS 0x10 padrao da Nintendo.
"""
import struct

MAGIC = b"xubuyi--19780629"
PACKED = b"\x78\x19\x29\x06"


def lz10(data):
    if data[0] != 0x10:
        raise ValueError("nao e LZ10")
    size = int.from_bytes(data[1:4], "little")
    out = bytearray()
    pos = 4
    while len(out) < size:
        flags = data[pos]
        pos += 1
        for bit in range(7, -1, -1):
            if len(out) >= size:
                break
            if flags >> bit & 1:
                a, b = data[pos], data[pos + 1]
                pos += 2
                count = (a >> 4) + 3
                back = ((a & 15) << 8 | b) + 1
                if back > len(out):
                    raise ValueError("referencia LZ antes do inicio")
                for _ in range(count):
                    out.append(out[-back])
            else:
                out.append(data[pos])
                pos += 1
    if len(out) != size:
        raise ValueError(f"tamanho {len(out)} != {size}")
    return bytes(out)


def entries(data):
    """Devolve {indice: bytes descomprimidos} das entradas nao vazias."""
    if data[:16] != MAGIC:
        raise ValueError("nao e um pacote xubuyi")
    count = struct.unpack_from("<I", data, 16)[0]
    result = {}
    for i in range(count):
        offset, size = struct.unpack_from("<II", data, 20 + 8 * i)
        if size:
            raw = data[offset:offset + size]
            result[i] = lz10(raw[4:]) if raw[:4] == PACKED else raw
    return result
