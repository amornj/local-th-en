"""Download pinned official NVIDIA Windows wheels and bundle DLLs with notices."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile

PINS = ['nvidia-cublas-cu12==12.9.1.4', 'nvidia-cudnn-cu12==9.10.2.21', 'nvidia-cuda-runtime-cu12==12.9.79']


def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream, 'sha256').hexdigest()


def main():
    app = Path(sys.argv[1]).resolve()
    destination = app/'runtime/cuda'
    destination.mkdir(parents=True, exist_ok=True)
    wheels = app.parent/'cuda-wheels'
    wheels.mkdir(exist_ok=True)
    subprocess.run([sys.executable, '-m', 'pip', 'download', '--no-deps', '--only-binary=:all:', '--platform', 'win_amd64', '--dest', str(wheels), *PINS], check=True)
    sources=[]
    for wheel in sorted(wheels.glob('*.whl')):
        sources.append(dict(name=wheel.name,sha256=sha(wheel),bytes=wheel.stat().st_size))
        with zipfile.ZipFile(wheel) as z:
            for item in z.infolist():
                path=Path(item.filename)
                if path.suffix.lower()=='.dll':
                    target=destination/path.name
                elif any(word in path.name.lower() for word in ('license','notice','eula','copyright')):
                    target=app/'licenses/NVIDIA'/wheel.stem/path.name
                else: continue
                target.parent.mkdir(parents=True,exist_ok=True)
                with z.open(item) as src,target.open('wb') as dst: shutil.copyfileobj(src,dst)
    files={p.name:dict(bytes=p.stat().st_size,sha256=sha(p)) for p in sorted(destination.glob('*.dll'))}
    (destination/'CUDA-RUNTIME.json').write_text(json.dumps(dict(cuda_major=12,cudnn_major=9,pins=PINS,wheels=sources,files=files),indent=2)+'\n',encoding='utf-8')
    sys.path.insert(0,str(app))
    from gpu_runtime import verify_cuda_bundle
    verify_cuda_bundle(destination)
    print('Verified pinned CUDA DLLs:',len(files),'bytes:',sum(x['bytes'] for x in files.values()))


if __name__=='__main__': main()
