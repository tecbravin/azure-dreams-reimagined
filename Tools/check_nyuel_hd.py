"""Validate both Nyuel HD forms, original hashes, alpha, sequences and GPU registration."""
import hashlib
import json
import zipfile
from pathlib import Path
from PIL import Image

P = Path(__file__).resolve().parents[1]
R = P / 'ArtExperiments/NyuelHD/FullSheet-v1'
for file, sha in json.loads((R / 'source-hashes.json').read_text()).items():
    assert hashlib.sha256(Path(file).read_bytes()).hexdigest() == sha, file
reports = []
for name in ['Nyuel', 'NyuelMounted']:
    source = json.loads((R / f'{name}-source-map.json').read_text())
    layout = json.loads((R / f'{name}-HD-complete.json').read_text())
    atlas = Image.open(R / f'{name}-HD-complete.png')
    for pose in source['used']:
        frame = Image.open(R / 'frames' / f'{name}_pose{pose:03d}.png')
        bounds = frame.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
        assert bounds and min(bounds[:2]) > 0 and max(bounds[2:]) < 512, (name, pose, bounds)
    assert len(layout['frameRects']) == 80
    for rect in layout['frameRects']:
        assert 0 <= rect['x'] < rect['x'] + rect['width'] <= atlas.width
        assert 0 <= rect['y'] < rect['y'] + rect['height'] <= atlas.height
        assert 0 <= rect['pivotX'] <= 1 and 0 <= rect['pivotY'] <= 1
    entries = 0
    for action in layout['actions']:
        assert len(action['directions']) == 8
        for direction in action['directions']:
            assert len(direction['frames']) == len(direction['ticks'])
            assert all(0 <= f < 75 for f in direction['frames'])
            assert all(t > 0 for t in direction['ticks'])
            entries += len(direction['frames'])
    gpu = json.loads((P / 'Validation/NyuelHD' / ('gpu-result.json' if name == 'NyuelMounted' else 'bare-render-result.json')).read_text())
    bounds = [row['bounds'] for row in gpu['rows'][:2]]
    assert max(abs(a-b) for a, b in zip(*bounds)) <= 1, (name, bounds)
    report = dict(name=name, poses=75, rectangles=80, sequenceEntries=entries, alphaAndBounds=True, classicHdBounds=bounds)
    reports.append(report)
    (R / f'{name}-validation.json').write_text(json.dumps(report, indent=2))
    files = set([*R.glob(f'{name}-*.png'), *R.glob(f'{name}-*.json'), R/f'{name}-all-actions.gif', R/'source-hashes.json', *R.glob('*.md'), *sorted((R/'frames').glob(f'{name}_*.png'))])
    with zipfile.ZipFile(R/f'{name}-HD-complete.zip', 'w', zipfile.ZIP_DEFLATED) as archive:
        for file in sorted(files): archive.write(file, str(file.relative_to(R)))
    with zipfile.ZipFile(R/f'{name}-HD-complete.zip') as archive: assert archive.testzip() is None
print(json.dumps(reports))
