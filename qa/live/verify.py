"""Compare captured macOS window contents without calling a renderer or redrawing the view."""
from hashlib import sha256
from pathlib import Path
import sys
import subprocess


def pixels(path):
    data = subprocess.check_output([
        'ffmpeg','-v','error','-i',str(path),'-frames:v','1',
        '-pix_fmt','rgba','-f','rawvideo','pipe:1'
    ])
    if not any(data[3::4]):
        sys.exit(f"Empty action frame: {path}")
    return sha256(data).digest()

stage = Path(__file__).resolve().parent
prefix = sys.argv[1]
failed = []
checks = [('kris',2,2),('susie',4,3),('ralsei',3,3),('bolt',2,2)]
if '--camp' in sys.argv:
    checks.append(('camp',2,2))
    for name in ('kris-seat','susie-seat','ralsei-seat','menu','resume'):
        pixels(stage / f"{prefix}-{name}.png")
    if '--sound' in sys.argv and pixels(stage / f"{prefix}-quiet.png") == pixels(stage / f"{prefix}-resume.png"):
        failed.append('speaker state')
for who, count, minimum in checks:
    images = [stage / f"{prefix}-{who}{i}.png" for i in range(1,count+1)]
    unique = len({pixels(f) for f in images if f.exists()})
    print(f"{who}: {unique}/{count} distinct window captures")
    if unique < minimum or not all(f.exists() for f in images):
        failed.append(who)
if failed:
    sys.exit("Missing or frozen motion: "+", ".join(failed))
