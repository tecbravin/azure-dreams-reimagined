"""Rebuild only this task's town/slot blobs using the established scoped HD pipeline."""
from pathlib import Path
import json,argparse,concurrent.futures
import stream_remaining_town_props_hd as shared
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/CivicMinigameHD'
def convert(row):
    shared.A=A
    return shared.convert(row)
def main():
    parser=argparse.ArgumentParser();parser.add_argument('--archive',action='store_true');args=parser.parse_args();shared.A=A
    rows=[r for r in json.loads((A/'installed-manifest.json').read_text())['atlases']if r['kind']!='minigame']
    if args.archive:shared.archive(rows);shared.encoder()['write_manifest']();print('archived',len(rows));return
    with concurrent.futures.ProcessPoolExecutor(max_workers=4)as pool:results=list(pool.map(convert,rows))
    (A/'streamed-installed-manifest.json').write_text(json.dumps(dict(blobs=results),indent=2));shared.encoder()['write_manifest']();print('streamed',len(results))
if __name__=='__main__':main()
