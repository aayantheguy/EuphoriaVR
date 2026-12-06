"""Reproduce the approved character studies and bake the original 15-bone skin assets."""
from pathlib import Path
import base64, gzip, hashlib, tempfile, subprocess, sys
ROOT=Path(__file__).resolve().parents[2]
source=gzip.decompress(base64.b64decode((Path(__file__).parent/'approved_source.gz.b64').read_text(),validate=True))
assert hashlib.sha256(source).hexdigest()=='440f8b878a45be1bc99c7b9ed469aea2c841c3e02d33e6f95776f4d46de3a655', 'Approved source integrity mismatch'
geometry,baker=source.split(b'\0',1)
with tempfile.TemporaryDirectory() as tmp:
    p=Path(tmp)
    (p/'cast_geometry.py').write_bytes(geometry)
    (p/'bake_cast.py').write_bytes(baker)
    subprocess.run([sys.executable,str(p/'bake_cast.py'),'--output',str(ROOT/'Assets/EuphoriaVR/Resources/WesternCast')],check=True)
