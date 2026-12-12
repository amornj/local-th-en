"""Build a pinned ChindaMT-capable, native CPU-only llama.cpp server."""
import json
import os
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
SOURCE_REPO = 'https://github.com/unslothai/llama.cpp.git'


def main():
    lock = json.loads((ROOT / 'windows/assets-lightweight.json').read_text())
    commit = lock['llama']['source_commit']
    source = ROOT / '.build/macos-dependencies/llama-chinda'
    build = ROOT / '.build/macos-dependencies/llama-chinda-build'
    source.mkdir(parents=True, exist_ok=True)
    def run(*args, **kwargs):
        subprocess.run(list(map(str, args)), check=True, **kwargs)
    if not (source / '.git').exists():
        run('git', 'init', source)
        run('git', '-C', source, 'remote', 'add', 'origin', SOURCE_REPO)
    run('git', '-C', source, 'fetch', '--depth=1', 'origin', commit)
    run('git', '-C', source, 'checkout', '--detach', commit)
    actual = subprocess.check_output(['git', '-C', str(source), 'rev-parse', 'HEAD'], text=True).strip()
    if actual != commit:
        raise RuntimeError('Unexpected llama.cpp source revision')
    sdk = subprocess.check_output(['xcrun', '--show-sdk-path'], text=True).strip()
    environment = {**os.environ, 'CPLUS_INCLUDE_PATH': str(Path(sdk) / 'usr/include/c++/v1')}
    run('cmake', '-S', source, '-B', build, '-DCMAKE_BUILD_TYPE=Release',
        '-DCMAKE_OSX_DEPLOYMENT_TARGET=14.0', '-DBUILD_SHARED_LIBS=OFF',
        '-DGGML_METAL=OFF', '-DGGML_BLAS=OFF', '-DGGML_OPENMP=OFF',
        '-DGGML_NATIVE=OFF', '-DGGML_BMI2=OFF', '-DGGML_BACKEND_DL=OFF',
        '-DLLAMA_CURL=OFF', '-DLLAMA_OPENSSL=OFF', '-DLLAMA_BUILD_SERVER=ON',
        '-DLLAMA_BUILD_UI=OFF', '-DLLAMA_USE_PREBUILT_UI=OFF',
        '-DLLAMA_BUILD_TESTS=OFF', '-DLLAMA_BUILD_EXAMPLES=OFF', env=environment)
    run('cmake', '--build', build, '--config', 'Release', '--target', 'llama-server', '-j', '4', env=environment)
    output = ROOT / '.build/macos/tools/llama'
    output.mkdir(parents=True, exist_ok=True)
    shutil.copy2(build / 'bin/llama-server', output / 'llama-server')
    # A self-contained binary must not depend on this build machine's libraries.
    dependencies = subprocess.check_output(['otool', '-L', str(output / 'llama-server')], text=True)
    for line in dependencies.splitlines()[1:]:
        library = line.strip().split(' ', 1)[0]
        if not library.startswith(('/usr/lib/', '/System/Library/')):
            raise RuntimeError('Non-system llama dependency: ' + library)
    for name in ['LICENSE', 'licenses/LICENSE-jsonhpp']:
        shutil.copy2(source / name, output / Path(name).name)
    (output / 'SOURCE.txt').write_text(SOURCE_REPO + '\n' + commit + '\nCPU only; native optimizations disabled.\n')


if __name__ == '__main__':
    main()
