"""Download checksum-pinned Advance assets and create a private CUDA build environment."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import urllib.request
import venv
import zipfile

ROOT=Path(__file__).resolve().parents[1]
WORK=ROOT/'.build'/'advance'


def download(url,path,expected):
    if path.exists():
        with path.open('rb') as stream:
            if hashlib.file_digest(stream,'sha256').hexdigest()==expected: return
    path.parent.mkdir(parents=True,exist_ok=True)
    partial=path.with_name(path.name+'.partial')
    with urllib.request.urlopen(url,timeout=180) as response,partial.open('wb') as stream:
        while block:=response.read(4*1024*1024):stream.write(block)
    with partial.open('rb') as stream: digest=hashlib.file_digest(stream,'sha256').hexdigest()
    if digest!=expected:raise RuntimeError('Checksum mismatch: '+str(path))
    partial.replace(path)
    print('Verified',path.relative_to(ROOT),flush=True)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--assets-only',action='store_true')
    args=parser.parse_args()
    WORK.mkdir(parents=True,exist_ok=True)
    lock=json.loads((ROOT/'windows'/'assets-advance.json').read_text(encoding='utf-8'))
    tasks=[]
    for key in ['typhoon','bark','chinda','parakeet_processor']:
        entry=lock[key]
        for name,record in entry['files'].items():
            path=(ROOT/entry['directory']/name).resolve()
            if not path.is_relative_to(ROOT/'models'):raise ValueError('Model path is outside this project.')
            tasks.append(('https://huggingface.co/'+entry['repo']+'/resolve/'+entry['revision']+'/'+name,path,record['sha256']))
    with ThreadPoolExecutor(max_workers=4) as pool:
        for result in pool.map(lambda task:download(*task),tasks):pass
    llama=lock['llama']; archive=WORK/'downloads'/llama['url'].rsplit('/',1)[1]
    download(llama['url'],archive,llama['sha256'])
    target=ROOT/'tools'/'llama-advance';target.mkdir(exist_ok=True)
    with zipfile.ZipFile(archive) as package:
        for item in package.infolist():
            name=Path(item.filename).name
            if not item.is_dir() and (name.endswith('.dll') or name in ['llama-server.exe','llama-cli.exe','LICENSE']):
                (target/name).write_bytes(package.read(item))
    if not args.assets_only:
        if sys.version_info[:2]!=(3,14):raise RuntimeError('The verified Windows build uses Python 3.14 x64.')
        env=WORK/'venv';py=env/'Scripts'/'python.exe'
        if not py.exists():venv.create(env,with_pip=True)
        environment={**os.environ,'PIP_CACHE_DIR':str(WORK/'pip-cache')}
        subprocess.run([str(py),'-m','pip','install','torch==2.13.0','--index-url','https://download.pytorch.org/whl/cu130'],check=True,env=environment)
        subprocess.run([str(py),'-m','pip','install','-r',str(ROOT/'windows'/'requirements-advance.txt')],check=True,env=environment)
    print(r'.\scripts\build-windows.ps1 -Test -OutputDirectory dist\LocalThEn-Advance-v2.1.0-Windows-x64')
    print(r'.build\advance\venv\Scripts\python.exe -B scripts\package-advance.py dist\LocalThEn-Advance-v2.1.0-Windows-x64')
    print(r'.\dist\LocalThEn-Advance-v2.1.0-Windows-x64\VerifyLocalThEn.exe')


if __name__=='__main__':main()
