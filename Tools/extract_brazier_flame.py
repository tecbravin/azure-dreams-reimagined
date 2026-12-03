"""Extract the PS1 brazier flame directly from the shared VRAM uploads.

Module 0 callback list 0x800F8A58 calls create_positioned_view_marker at the
eight tile-111 centres. Its ribbon_sprite_entries (0x800DEAE0) references
eight 16x32 frames at 0x800DE258: TPAGE 0x1B, CLUT 0x7DCD,
UV (64,64)..(112,96), two 30-Hz ticks per frame. No painted replacement.
Uses only Python's standard library and the existing verified LZ decoder.
"""
import importlib.util
import struct
import zlib
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT.parent
spec = importlib.util.spec_from_file_location('vlz', ROOT/'extracted_assets/verified_decode/verify_container_reports.py')
lz = importlib.util.module_from_spec(spec)
spec.loader.exec_module(lz)
disc = (ROOT/'DUNGEON/DUNGEON.BIN').read_bytes()
exe = (ROOT/'SLUS_006.14').read_bytes()
vram = bytearray(1024*512*2)

def upload(x,y,w,h,data):
    for row in range(h):
        offset=((y+row)*1024+x)*2
        vram[offset:offset+w*2]=data[row*w*2:(row+1)*w*2].ljust(w*2,b'\0')

def load(va):
    packed,lba=struct.unpack_from('<II',exe,va-0x8002D000+0x800)
    raw=disc[(lba-12310)*2048:(lba-12310+(packed>>23))*2048]
    pos=0
    while pos+16<=len(raw):
        cmd,size,off,x,y,w,h=struct.unpack_from('<HHI4h',raw,pos)
        if not 1<=cmd<=9: break
        data=raw[off:]
        if cmd in (1,5):
            if cmd==1: data,_=lz.decode_lz(data)
            upload(x,y,w,h,data)
        elif cmd in (2,6,7,8):
            if cmd in (7,8):
                data=bytearray(data[:y*32])
                for i in range(1,y*16):
                    if cmd==7 or i%16: struct.pack_into('<H',data,i*2,struct.unpack_from('<H',data,i*2)[0]|0x8000)
            if not w&1:
                slot=(x-0x7000)>>6
                upload(((slot&0x40)<<1)+((x&63)<<4),(slot&63)+0x1C0,y*16,1,data)
        if not size: break
        pos+=size

for address in (0x80080AE0,0x80080AE8,0x80080E18,0x80080E20,0x80080EE8,0x80080E30): load(address)

def word(x,y): return struct.unpack_from('<H',vram,(y*1024+x)*2)[0]
pixels=[]
for y in range(32):
    row=bytearray()
    for frame in range(8):
        for x in range(16):
            u=64+(frame%4)*16+x; v=64+(frame//4)*32+y
            index=(word(11*64+u//4,256+v)>>((u&3)*4))&15
            color=word((0x7DCD&63)*16+index,0x7DCD>>6)
            rgb=[(color>>shift)&31 for shift in (0,5,10)]
            row.extend([(c<<3)|(c>>2) for c in rgb]+[255 if color else 0])
    pixels.append(b'\0'+row)

def chunk(tag,data): return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data)&0xffffffff)
png=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',128,32,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(pixels)))+chunk(b'IEND',b'')
output=PROJECT/'Assets/AzureDreams/Resources/Tower/Retail/BrazierFlame.png'
output.write_bytes(png)
print(f'Extracted 8 original flame frames: {output}')
