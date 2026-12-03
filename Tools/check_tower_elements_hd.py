"""Verify installed HD scenery against retained Classic/previous-HD fingerprints."""
from pathlib import Path
import hashlib
import json
import numpy as np
from PIL import Image

P = Path(__file__).resolve().parents[1]
ART = P / 'ArtExperiments/TowerElementsHD'
NATIVE = P / 'Assets/AzureDreams/Resources/Tower/Retail'
OUTPUT = P / 'Assets/AzureDreams/Resources/Reimagined/Tower/Retail'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check():
    waters = json.loads((ART / 'water-manifest.json').read_text(encoding='utf-8'))
    props = json.loads((ART / 'props-manifest.json').read_text(encoding='utf-8'))
    assert len(waters) == len(props) == 26
    for row in waters:
        path = NATIVE / row['file']
        assert sha(path) == row['classicSha256'], path.name
        old = Image.open(path).convert('RGBA')
        actual = np.asarray(Image.open(OUTPUT / row['file']).convert('RGBA'))
        assert actual.shape == (256, 256, 4)
        assert np.array_equal(actual[0], actual[-1])
        assert np.array_equal(actual[:, 0], actual[:, -1])
        assert np.array_equal(actual[:, :, 3], np.asarray(old.getchannel('A').resize((256,256),Image.Resampling.NEAREST)))
    for row in props:
        path = NATIVE / row['file']
        assert sha(path) == row['classicSha256'], path.name
        assert sha(path.with_suffix('.bytes')) == row['comboSha256'], path.name
        backup = ART / 'backup/atlases' / row['file']
        assert sha(backup) == row['priorHdSha256']
        before = np.asarray(Image.open(backup).convert('RGBA'))
        actual = np.asarray(Image.open(OUTPUT / row['file']).convert('RGBA'))
        assert actual.shape == before.shape
        mask = np.zeros(actual.shape[:2], dtype=bool)
        for region in row['regions']:
            x0,y0,x1,y1 = region['box']
            mask[y0*2:y1*2,x0*2:x1*2] = True
        assert np.array_equal(actual[~mask], before[~mask]), path.name
        assert np.array_equal(actual[:, :, 3], before[:, :, 3]), path.name
    report = dict(water=26, props=26, classicAndComboHashesPreserved=True,
                  previousHdOutsidePropRectanglesPreserved=True, exactAlphaPreserved=True,
                  waterSeamlessBothAxes=True, checks=52)
    (ART / 'offline-result.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    check()
