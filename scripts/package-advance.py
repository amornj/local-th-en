"""Assemble the complete Windows GPU app using the isolated build environment.

Run with .build/advance/venv/Scripts/python.exe after build-windows.ps1.
Only the three selected model directories and their runtime dependencies ship.
"""
import argparse
import hashlib
import importlib.metadata as metadata
import json
import os
from pathlib import Path
import re
import shutil
import sys
import zipfile

from packaging.markers import default_environment
from packaging.requirements import Requirement

ROOT = Path(__file__).resolve().parents[1]


def runtime(destination):
    if destination.exists() and any(destination.iterdir()):
        raise RuntimeError('The private runtime destination must be empty.')
    destination.mkdir(parents=True)
    source = Path(sys.base_prefix)
    for pattern in ('python.exe','python3.dll','python3*.dll','vcruntime*.dll','LICENSE.txt'):
        for item in source.glob(pattern): shutil.copy2(item,destination/item.name)
    shutil.copytree(source/'DLLs',destination/'DLLs',ignore=shutil.ignore_patterns('_tkinter.pyd','*.pdb'))
    version=f'python{sys.version_info.major}{sys.version_info.minor}'
    with zipfile.ZipFile(destination/(version+'.zip'),'w',zipfile.ZIP_DEFLATED) as archive:
        for item in (source/'Lib').rglob('*.py'):
            relative=item.relative_to(source/'Lib')
            if any(p in {'site-packages','test','tests','idlelib','tkinter','ensurepip','__pycache__'} for p in relative.parts): continue
            archive.write(item,relative.as_posix())
    site=destination/'Lib'/'site-packages'
    site.mkdir(parents=True)
    todo=['torch','transformers','constriction','onnxruntime-gpu','librosa','soundfile','soxr']
    seen=set(); packages=[]; environment=default_environment(); environment['extra']=''
    while todo:
        name=todo.pop(); normalized=re.sub(r'[-_.]+','-',name.lower())
        if normalized in seen: continue
        seen.add(normalized)
        distribution=metadata.distribution(name)
        for recorded in distribution.files or []:
            relative=Path(str(recorded))
            if relative.is_absolute() or '..' in relative.parts or '__pycache__' in relative.parts or relative.suffix in {'.pyc','.pdb','.lib','.a'} or relative.name=='direct_url.json': continue
            if relative.parts[:2] == ('torch','include'): continue
            original=Path(distribution.locate_file(recorded))
            if not original.is_file(): continue
            target=site/relative; target.parent.mkdir(parents=True,exist_ok=True)
            shutil.copy2(original,target)
        packages.append({'name':distribution.metadata['Name'],'version':distribution.version,'license':distribution.metadata.get('License-Expression') or distribution.metadata.get('License','See original notices in package')})
        for required in distribution.requires or []:
            requirement=Requirement(required)
            if requirement.marker is None or requirement.marker.evaluate(environment): todo.append(requirement.name)
    (destination/(version+'._pth')).write_text('.\n'+version+'.zip\nDLLs\nLib/site-packages\nimport site\n',encoding='ascii')
    (destination/'PACKAGES.json').write_text(json.dumps(packages,indent=2)+'\n',encoding='utf-8')
    (destination/'PATCHES.txt').write_text('No runtime source patches. Development-only Torch headers, import libraries, PDBs, Python tests and bytecode are omitted. Original wheel notices remain bundled.\n')
    print('Bundled',len(packages),'runtime packages.',flush=True)


def assemble(output, reuse_runtime=False):
    output=output.resolve()
    if not output.is_relative_to(ROOT/'dist'): raise ValueError('Output must stay within this project\'s dist directory.')
    if not (output/'LocalThEn.exe').is_file(): raise RuntimeError('Build the Windows executable first.')
    lock=json.loads((ROOT/'windows'/'assets-advance.json').read_text())
    for key in ['typhoon','bark','chinda','parakeet_processor']:
        entry=lock[key]
        for name,record in entry['files'].items():
            source=ROOT/entry['directory']/name
            with source.open('rb') as stream: digest=hashlib.file_digest(stream,'sha256').hexdigest()
            if source.stat().st_size != record['bytes'] or digest != record['sha256']: raise RuntimeError('Asset validation failed: '+str(source))
            target=output/entry['directory']/name
            target.parent.mkdir(parents=True,exist_ok=True); shutil.copy2(source,target)
    python=output/'runtime'/'python'
    if not reuse_runtime: runtime(python)
    elif not (python/'python.exe').is_file(): raise RuntimeError('No assembled runtime to reuse.')
    shutil.copytree(ROOT/'tools'/'llama-advance',output/'tools'/'llama',dirs_exist_ok=True)
    shutil.copytree(ROOT/'licenses'/'advance',output/'licenses',dirs_exist_ok=True)
    shutil.copy2(ROOT/'models'/'bark-clean'/'LICENSE',output/'licenses'/'Bark-CC-BY-NC-4.0.txt')
    shutil.copy2(ROOT/'models'/'bark-clean'/'NOTICE',output/'licenses'/'Bark-NOTICE.txt')
    for name in ['vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll','vcomp140.dll']:
        source=Path(os.environ['WINDIR'])/'System32'/name
        if not source.is_file(): raise RuntimeError('Build machine is missing '+str(source))
        # llama is a separate process: Python's private DLL directory is not
        # searched when Windows loads llama-server.exe or its dependencies.
        for destination in [python,output/'tools'/'llama']:
            shutil.copy2(source,destination/name)
    notice=ROOT/'models'/'typhoon-nemotron-int8'/'nvidia'/'NOTICES.txt'
    if notice.exists(): shutil.copy2(notice,output/'licenses'/'NVIDIA-NOTICES.txt')
    shutil.copy2(ROOT/'README-ADVANCE.md',output/'README.md')
    print('Assembled',output,flush=True)
    print('Extracted bytes:',sum(p.stat().st_size for p in output.rglob('*') if p.is_file()),flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output',type=Path)
    parser.add_argument('--reuse-runtime',action='store_true')
    args=parser.parse_args()
    assemble(args.output,args.reuse_runtime)
