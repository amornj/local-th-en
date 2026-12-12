"""CUDA provenance and refusal of CPU fallback without needing a GPU runner."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'windows'))
import gpu_runtime as gpu


class Tests(unittest.TestCase):
    def tearDown(self):
        gpu._prepared = False

    def test_no_gpu_never_falls_back(self):
        with patch.object(gpu.sys, 'platform', 'linux'), patch.dict(sys.modules, {'ctranslate2': SimpleNamespace(get_cuda_device_count=lambda: 0)}):
            with self.assertRaisesRegex(RuntimeError, 'No NVIDIA CUDA GPU'):
                gpu.prepare_gpu_runtime()
            self.assertFalse(gpu._prepared)

    def test_unsupported_gpu_never_falls_back(self):
        fake = SimpleNamespace(get_cuda_device_count=lambda: 1, get_supported_compute_types=lambda *_: {'float32'})
        with patch.object(gpu.sys, 'platform', 'linux'), patch.dict(sys.modules, {'ctranslate2': fake}):
            with self.assertRaisesRegex(RuntimeError, 'does not support CUDA'):
                gpu.prepare_gpu_runtime()

    def test_missing_and_corrupt_cuda_libraries_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            data = b'fixture'
            names = ['cublas64_12.dll','cublasLt64_12.dll','cudnn64_9.dll','cudnn_ops64_9.dll','cudart64_12.dll']
            manifest = dict(cuda_major=12,cudnn_major=9,files={name:dict(bytes=len(data),sha256=hashlib.sha256(data).hexdigest()) for name in names})
            for name in names: (root/name).write_bytes(data)
            (root/'CUDA-RUNTIME.json').write_text(json.dumps(manifest))
            gpu.verify_cuda_bundle(root)
            (root/names[0]).write_bytes(b'changed')
            with self.assertRaisesRegex(RuntimeError, 'checksum mismatch'):
                gpu.verify_cuda_bundle(root)
            (root/names[0]).unlink()
            with self.assertRaises(FileNotFoundError): gpu.verify_cuda_bundle(root)


if __name__ == '__main__': unittest.main()
