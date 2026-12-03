"""Render the recovered staff-roll assets into a portable H.264/AAC movie.

The disc STAFROLL stream is XA audio, not an MDEC movie. This reconstruction
uses the recovered credits text and original Koh/Kewne/heroine sprite sheet.
Layout and timing are adapted; this is not a recording of retail playback.
Requires ffmpeg/ffprobe; Python standard library only.
"""
import argparse
import json
import shutil
import subprocess
import tempfile
from pathlib import Path


def build(ffmpeg: Path, ffprobe: Path, project: Path) -> None:
    sheet = project / 'Assets/AzureDreams/SpritersResource/PlayStation - Azure Dreams - Miscellaneous - Credits Sequence.png'
    audio = project / 'Assets/AzureDreams/Audio/bgm/STAFROLL.STR[0].wav'
    entries = json.loads((project / 'Assets/AzureDreams/Data/Credits/Retail/credits.json').read_text(encoding='utf-8-sig'))
    names = [entry['normalized_text'] for entry in entries if entry['normalized_text'] not in ('Credits', 'Azure Dreams')]
    duration = float(subprocess.check_output([
        str(ffprobe), '-v', 'error', '-show_entries', 'format=duration',
        '-of', 'default=noprint_wrappers=1:nokey=1', str(audio)], text=True).strip())
    destination = project / 'Assets/StreamingAssets/Media/Ending/Credits.mp4'
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='azure-credits-') as folder:
        work = Path(folder)
        font = Path('C:/Windows/Fonts/times.ttf')
        if not font.exists():
            raise FileNotFoundError('Provide a Times font for the original serif credits style.')
        shutil.copyfile(font, work / 'credits.ttf')
        (work / 'credits.txt').write_text('\n\n'.join(names), encoding='utf-8', newline='\n')
        # Exclude sheet dividers and attribution marks from every animated cel.
        filters = [
            '[0:v]split=9[koh][kewne][p0][p1][p2][p3][p4][p5][p6]',
            "[koh]crop=118:126:x='mod(floor(t*8),4)*130+2':y='floor(mod(floor(t*8),12)/4)*130+2',format=rgba,colorkey=black:0.035:0[k]",
            "[kewne]crop=126:63:x='mod(floor(t*8),3)*130+2':y='392+floor(mod(floor(t*8),6)/3)*65',format=rgba,colorkey=black:0.035:0[w]",
            f"[1:v]drawtext=fontfile=credits.ttf:textfile=credits.txt:fontsize=20:fontcolor=white:line_spacing=6:x=300:y='480-t*(text_h+480)/{duration-10:.6f}':fix_bounds=0[base]",
            '[base][k]overlay=x=55:y=344:shortest=1[b0]',
            '[b0][w]overlay=x=171:y=376:shortest=1[b1]',
        ]
        for i in range(7):
            x = 2 + (i % 4) * 130
            y = 524 if i < 4 else 654
            filters.append(f'[p{i}]crop=123:123:{x}:{y},scale=196:196:flags=neighbor[portrait{i}]')
            previous = 'b1' if i == 0 else f'b{i+1}'
            start = 7 + i * 32
            end = start + 29
            filters.append(f"[{previous}][portrait{i}]overlay=30:76:enable='between(t,{start},{end})':shortest=1[b{i+2}]")
        filters.append(f"[b8]drawtext=fontfile=credits.ttf:text='AZURE DREAMS':fontsize=30:fontcolor=white:x=(w-tw)/2:y=215:enable='gte(t,{duration-8:.3f})',fade=t=in:d=1,fade=t=out:st={duration-2:.3f}:d=2,format=yuv420p[video]")
        (work / 'filters.txt').write_text(';\n'.join(filters), encoding='utf-8')
        subprocess.run([
            str(ffmpeg), '-hide_banner', '-loglevel', 'warning', '-y',
            '-loop', '1', '-framerate', '15', '-i', str(sheet),
            '-f', 'lavfi', '-i', 'color=c=black:s=640x480:r=15', '-i', str(audio),
            '-filter_complex', ';'.join(filters), '-map', '[video]', '-map', '2:a:0',
            '-t', str(duration), '-c:v', 'libx264', '-preset', 'fast', '-crf', '19',
            # Declare BT.601: untagged video makes Windows Media Foundation warn about
            # "color primaries 0" and guess the conversion.
            '-bsf:v', 'h264_metadata=video_full_range_flag=0:colour_primaries=6:'
                      'transfer_characteristics=6:matrix_coefficients=6',
            '-color_range', 'tv', '-color_primaries', 'smpte170m', '-color_trc', 'smpte170m',
            '-colorspace', 'smpte170m',
            '-c:a', 'aac', '-b:a', '160k', '-movflags', '+faststart+write_colr', str(destination)
        ], cwd=work, check=True)
    print(f'{destination} ({duration:.3f}s)')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--ffmpeg', type=Path, required=True)
    parser.add_argument('--ffprobe', type=Path, required=True)
    args = parser.parse_args()
    build(args.ffmpeg.resolve(), args.ffprobe.resolve(), Path(__file__).resolve().parents[1])
