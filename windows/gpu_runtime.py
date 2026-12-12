"""Private CUDA 12/cuDNN 9 runtime; Advance never falls back to CPU ASR."""
import hashlib
import json
import os
from pathlib import Path
import sys

_directories = []
_prepared = False


def verify_cuda_bundle(directory):
    directory = Path(directory)
    manifest = json.loads((directory / 'CUDA-RUNTIME.json').read_text(encoding='utf-8'))
    if manifest.get('cuda_major') != 12 or manifest.get('cudnn_major') != 9:
        raise RuntimeError('Advance needs the bundled CUDA 12/cuDNN 9 libraries')
    files = manifest['files']
    required = {'cublas64_12.dll', 'cublasLt64_12.dll', 'cudnn64_9.dll', 'cudnn_ops64_9.dll', 'cudart64_12.dll'}
    if not required.issubset(files):
        raise RuntimeError('Incomplete CUDA runtime manifest')
    for name, record in files.items():
        if Path(name).name != name or not name.lower().endswith('.dll'):
            raise RuntimeError('Invalid CUDA runtime filename')
        path = directory / name
        if path.stat().st_size != record['bytes']:
            raise RuntimeError('CUDA library size mismatch: ' + name)
        with path.open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != record['sha256']:
                raise RuntimeError('CUDA library checksum mismatch: ' + name)


def prepare_gpu_runtime():
    global _prepared
    if _prepared:
        return
    if sys.platform == 'win32':
        import ctypes
        directory = Path(__file__).resolve().parent / 'runtime' / 'cuda'
        verify_cuda_bundle(directory)
        _directories.append(os.add_dll_directory(str(directory)))
        # CTranslate2 dynamically loads cuBLAS/cuDNN using the process DLL path.
        os.environ['PATH'] = str(directory) + os.pathsep + os.environ.get('PATH', '')
        for name in ('cudart64_12.dll', 'cublasLt64_12.dll', 'cublas64_12.dll', 'cudnn64_9.dll'):
            ctypes.WinDLL(str(directory / name))
    import ctranslate2
    if ctranslate2.get_cuda_device_count() < 1:
        raise RuntimeError('No NVIDIA CUDA GPU is available. Update the NVIDIA driver or use Basic CPU.')
    if 'int8_float16' not in ctranslate2.get_supported_compute_types('cuda', 0):
        raise RuntimeError('This NVIDIA GPU does not support CUDA INT8/FP16. Use Basic CPU.')
    _prepared = True
