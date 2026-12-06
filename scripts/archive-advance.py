"""Create the full ZIP, GitHub-sized parts, and a checksum-verifying downloader ZIP."""
import argparse
import hashlib
import json
import re
from pathlib import Path
import subprocess
import zipfile

ROOT=Path(__file__).resolve().parents[1]


def sha(path):
    with path.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--reuse-zip',action='store_true')
    parser.add_argument('--version',default=re.search(r'Number = "([0-9.]+)"', (ROOT/'windows/AppVersion.cs').read_text()).group(1))
    args=parser.parse_args()
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+',args.version):raise ValueError('Expected a three-part version.')
    version=args.version
    name=f'LocalThEn-Advance-v{version}-Windows-x64'
    source=ROOT/'dist'/name
    if not (source/'LocalThEn.exe').is_file():raise FileNotFoundError('Build and assemble '+str(source)+' first.')
    output=ROOT/'.build'/'releases'/('advance-v'+version)
    output.mkdir(parents=True,exist_ok=True)
    archive=output/(name+'.zip')
    if not args.reuse_zip:
        if archive.exists():raise FileExistsError('Choose --reuse-zip only after verifying the existing ZIP.')
        files=sorted(p for p in source.rglob('*') if p.is_file() and '__pycache__' not in p.parts and p.suffix!='.pyc')
        with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=3,allowZip64=True) as package:
            for i,path in enumerate(files):
                package.write(path,Path(name)/path.relative_to(source))
                if i%500==0:print(f'Archived {i}/{len(files)} files',flush=True)
        print('Full ZIP bytes:',archive.stat().st_size,flush=True)
    manifest={'version':version,'zip_name':archive.name,'zip_bytes':archive.stat().st_size,'zip_sha256':sha(archive),'parts':[]}
    chunk_size=1800*1024*1024
    if archive.stat().st_size < 2*1024**3:
        raise RuntimeError('The complete ZIP fits a GitHub asset; publish it directly instead of split packaging.')
    with archive.open('rb') as stream:
        index=1
        while stream.tell()<manifest['zip_bytes']:
            part=output/(archive.name+f'.{index:03d}')
            remaining=min(chunk_size,manifest['zip_bytes']-stream.tell())
            with part.open('wb') as target:
                while remaining:
                    block=stream.read(min(4*1024*1024,remaining));target.write(block);remaining-=len(block)
            manifest['parts'].append({'name':part.name,'bytes':part.stat().st_size,'sha256':sha(part),'url':f'https://github.com/amornj/local-th-en/releases/download/advance-v{version}/'+part.name})
            print('Prepared',part.name,part.stat().st_size,flush=True);index+=1
    manifest_file=output/'advance-download-manifest.json'
    manifest_file.write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    bootstrap=output/('Get-Advance-v'+version)
    bootstrap.mkdir(exist_ok=True)
    framework=Path('C:/Windows/Microsoft.NET/Framework64/v4.0.30319')
    executable=bootstrap/'Download-Advance.exe'
    subprocess.run([str(framework/'csc.exe'),'/nologo','/target:exe','/platform:x64','/optimize+','/codepage:65001','/out:'+str(executable),'/reference:'+str(framework/'System.Net.Http.dll'),'/reference:'+str(framework/'System.Web.Extensions.dll'),'/resource:'+str(manifest_file)+',AdvanceDownloadManifest',str(ROOT/'scripts'/'AdvanceDownload.cs')],check=True)
    (bootstrap/'START-HERE.txt').write_text(f'''LOCAL TH-EN ADVANCE v{version} — COMPLETE WINDOWS GPU APP

1. Extract this small ZIP into a writable folder with at least 20 GB free.
2. Double-click Download-Advance.exe. It downloads the parts from this GitHub
   release, verifies SHA-256, and assembles the COMPLETE application ZIP.
3. Right-click {name}.zip, choose Extract All,
   then open LocalThEn.exe inside the extracted folder.

The downloader does not install or start the application automatically.
Already verified parts are reused when you retry. Keep the parts until the
complete ZIP has been assembled. You can also download every .zip.00N part
from the release into this folder and use the downloader to assemble them.

After extraction the application works offline. No separate model/Python
installation is needed. NVIDIA CUDA GPU and a compatible driver required.
Verified target: RTX 5070 Ti 16 GB. Extracted application: about 7.1 GB.

Thai: Typhoon normalization. English: Bark Clean. Translation: ChindaMT 0.8B.
Settings has independent Thai-to-English and English-to-Thai checkboxes.
Choose Thai or English and Transcript or Translation, then click the microphone
to start and stop. Edit the note and add it at the scratchpad cursor to compose.
Version {version} appears in the app window. Intended for personal non-commercial use.
''',encoding='utf-8')
    downloader_zip=output/('Get-Advance-v'+version+'.zip')
    with zipfile.ZipFile(downloader_zip,'w',zipfile.ZIP_DEFLATED) as package:
        for path in sorted(bootstrap.iterdir()):package.write(path,path.name)
    all_files=[archive,downloader_zip]+[output/p['name'] for p in manifest['parts']]
    (output/'SHA256SUMS.txt').write_text(''.join(sha(p)+'  '+p.name+'\n' for p in all_files),encoding='ascii')
    print(json.dumps({'zip_bytes':manifest['zip_bytes'],'downloader_zip':str(downloader_zip),'parts':len(manifest['parts'])}),flush=True)


if __name__=='__main__':main()
