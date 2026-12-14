"""Verify the supplied inventory and stage only the files needed at runtime."""
import hashlib
import json
from pathlib import Path
import shutil
import sys

root = Path('Resources')
output = Path(sys.argv[1])
output.mkdir(parents=True, exist_ok=True)
credit = json.loads((root / 'provenance.json').read_text())
# The original wind sequence uses Susie's Light World outfit. Validate the
# actual frame order against the separately reviewed Dark World variants.
manifest = json.loads((root / 'manifest.json').read_text())
approved = json.loads(Path(__file__).with_name('camp-frames.json').read_text())
for pose, expected in approved.items():
    frames = manifest['sprites'][pose]
    actual = [credit['files'][frame['file']]['sha256'] for frame in frames]
    if actual != expected:
        raise ValueError(f'Expected Dark World camp frames for {pose}')
files = {}
for name, entry in credit['files'].items():
    if Path(name).parts[0] not in ('sprites', 'sounds') or '..' in Path(name).parts:
        raise ValueError(name)
    data = (root / name).read_bytes()
    if hashlib.sha256(data).hexdigest() != entry['sha256']:
        raise ValueError(f'Unexpected resource hash for {name}')
    (output / name).parent.mkdir(parents=True, exist_ok=True)
    (output / name).write_bytes(data)
    files[name] = {'sha256': entry['sha256']}
    if entry.get('license') == 'CC0':
        files[name].update({k: entry[k] for k in ('credit', 'source', 'license')})
shutil.copyfile(root / 'manifest.json', output / 'manifest.json')
(output / 'provenance.json').write_text(json.dumps({
    'credit': 'DELTARUNE © Toby Fox and respective creators. Unofficial fan project.',
    'rights': 'Game materials included by permission as confirmed by the project owner. No separate license to redistribute them is granted.',
    'files': files
}, indent=2, ensure_ascii=False) + '\n')
print(f'Verified {len(files)} resources')
