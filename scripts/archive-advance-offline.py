"""Archive, extract-check and prepare GitHub-sized full app downloads."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile


def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream,'sha256').hexdigest()


def main():
    source=Path(sys.argv[1]).resolve()
    output=source.parent/'publish'
    output.mkdir(exist_ok=True)
    archive=Path(str(source)+'.zip')
    files=sorted(p for p in source.rglob('*') if p.is_file() and '__pycache__' not in p.parts and p.suffix!='.pyc')
    if archive.exists(): raise FileExistsError(archive)
    with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED,compresslevel=3,allowZip64=True) as z:
        for path in files: z.write(path,Path(source.name)/path.relative_to(source))
    expected={str(Path(source.name)/p.relative_to(source)).replace('\\','/'):sha(p) for p in files}
    # Check every decompressed ZIP member against the assembled folder without
    # needing another several-GB extraction on limited build runners.
    with zipfile.ZipFile(archive) as z:
        assert set(z.namelist())==set(expected)
        for name,checksum in expected.items():
            with z.open(name) as stream: assert hashlib.file_digest(stream,'sha256').hexdigest()==checksum,name
    print('Verified all archived files:',len(files),'ZIP bytes:',archive.stat().st_size,flush=True)
    manifest=dict(version='2.2.0',zip_name=archive.name,zip_bytes=archive.stat().st_size,zip_sha256=sha(archive),parts=[])
    if archive.stat().st_size < 2*1024**3:
        shutil.copy2(archive,output/archive.name)
    else:
        with archive.open('rb') as stream:
            index=1
            while stream.tell()<archive.stat().st_size:
                part=output/(archive.name+f'.{index:03d}')
                remaining=min(1800*1024*1024,archive.stat().st_size-stream.tell())
                with part.open('wb') as target:
                    while remaining:
                        block=stream.read(min(4*1024*1024,remaining)); target.write(block); remaining-=len(block)
                manifest['parts'].append(dict(name=part.name,bytes=part.stat().st_size,sha256=sha(part),url='https://github.com/amornj/local-th-en/releases/download/advance-v2.2.0/'+part.name))
                index+=1
        manifest_path=output/'advance-download-manifest.json'
        manifest_path.write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
        framework=Path('C:/Windows/Microsoft.NET/Framework64/v4.0.30319')
        downloader=source.parent/'Download-Advance.exe'
        subprocess.run([str(framework/'csc.exe'),'/nologo','/target:exe','/platform:x64','/optimize+','/codepage:65001','/out:'+str(downloader),'/reference:'+str(framework/'System.Net.Http.dll'),'/reference:'+str(framework/'System.Web.Extensions.dll'),'/resource:'+str(manifest_path)+',AdvanceDownloadManifest',str(Path(__file__).resolve().parent/'AdvanceDownload.cs')],check=True)
        with zipfile.ZipFile(output/'Get-Advance-v2.2.0.zip','w',zipfile.ZIP_DEFLATED) as z:
            z.write(downloader,downloader.name)
            z.writestr('START-HERE.txt','Extract this downloader ZIP, run Download-Advance.exe to download and verify the parts, then extract the resulting complete application ZIP. Requires NVIDIA GPU with current driver. Thai: OpenThai 2.1 Offline; English: raw Whisper tiny; translation: ChindaMT GPU. Shift+Enter adds the main note to scratchpad from either editor.\n')
    (output/'SHA256SUMS.txt').write_text(manifest['zip_sha256']+'  '+archive.name+'\n'+''.join(sha(p)+'  '+p.name+'\n' for p in sorted(output.iterdir()) if p.is_file() and p.name!='SHA256SUMS.txt' and p.name!=archive.name),encoding='ascii')
    print(json.dumps(manifest),flush=True)


if __name__=='__main__': main()
