"""Fetch the verified OpenThai INT8 export from the Windows Basic release."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[1]
NAME = 'OpenThai-2.1-ASR-Streaming-560ms-int8.zip'
BASE = 'https://github.com/amornj/local-th-en/releases/download/v1.5.0/'


def main():
    sys.path.insert(0, str(ROOT / 'windows'))
    from openthai import verify_model
    destination = ROOT / 'models/openthai-2.1-streaming-int8'
    if destination.exists():
        verify_model(destination)
        return
    with tempfile.TemporaryDirectory() as temporary:
        archive = Path(temporary) / NAME
        urllib.request.urlretrieve(BASE + NAME, archive)
        with urllib.request.urlopen(BASE + NAME + '.sha256', timeout=60) as response:
            expected = response.read().decode('ascii').split()[0]
        with archive.open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != expected:
                raise ValueError('OpenThai download checksum mismatch')
        with zipfile.ZipFile(archive) as bundle:
            for member in bundle.infolist():
                path = Path(member.filename)
                if path.is_absolute() or '..' in path.parts or ':' in member.filename:
                    raise ValueError('Invalid model archive entry')
            bundle.extractall(temporary)
        source = Path(temporary) / 'openthai-2.1-streaming-int8'
        verify_model(source)
        destination.parent.mkdir(parents=True, exist_ok=True)
        import shutil
        shutil.copytree(source, destination)
    print('Verified OpenThai ASR Streaming 0.6B INT8')


if __name__ == '__main__':
    main()
