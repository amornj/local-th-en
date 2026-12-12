#!/usr/bin/env python3
# Copyright 2026 Xiaomi Corp. (author: Fangjun Kuang)
# Adapted for Pathumma by Local TH-EN, 2026. Apache-2.0.
# Based on k2-fsa/sherpa-onnx/scripts/nemo/nemotron-speech-streaming-en-0.6b/export_onnx.py
"""Export a pinned Pathumma checkpoint to CPU cache-aware streaming ONNX INT8."""
import argparse
import hashlib
import importlib.metadata
import json
import os
from pathlib import Path
import shutil
import urllib.request

ROOT = Path(__file__).resolve().parents[1]


def sha256(path):
    with Path(path).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def export(destination):
    import torch
    import nemo.collections.asr as nemo_asr
    import onnx
    from huggingface_hub import hf_hub_download
    from onnxruntime.quantization import QuantType, quantize_dynamic

    torch.set_num_threads(2)
    lock = json.loads((ROOT / 'windows/assets-pathumma.json').read_text())
    checkpoint = hf_hub_download(repo_id=lock['model_id'], filename=lock['checkpoint'], revision=lock['revision'])
    model = nemo_asr.models.ASRModel.restore_from(checkpoint, map_location=torch.device('cpu'))
    model.eval()
    model.encoder.set_default_att_context_size([70, 6])
    if model.cfg.preprocessor.features != 128:
        raise ValueError('Unexpected feature dimension')
    destination = Path(destination).resolve()
    destination.mkdir(parents=True, exist_ok=True)
    with (destination / 'tokens.txt').open('w', encoding='utf-8') as stream:
        vocabulary = model.joint.vocabulary
        for index, token in enumerate(vocabulary):
            stream.write(f'{token} {index}\n')
        stream.write(f'<blk> {len(vocabulary)}\n')
    cfg = model.encoder.streaming_cfg
    pre_cache = cfg.pre_encode_cache_size[1] if isinstance(cfg.pre_encode_cache_size, (list, tuple)) else cfg.pre_encode_cache_size
    chunk = cfg.chunk_size[1] if isinstance(cfg.chunk_size, (list, tuple)) else cfg.chunk_size
    metadata = {
        'vocab_size': model.decoder.vocab_size,
        'window_size': chunk + pre_cache, 'chunk_size_ms': 560, 'chunk_shift': chunk,
        'normalize_type': '' if model.cfg.preprocessor.normalize == 'NA' else model.cfg.preprocessor.normalize,
        'cache_last_channel_dim1': len(model.encoder.layers),
        'cache_last_channel_dim2': cfg.last_channel_cache_size,
        'cache_last_channel_dim3': model.encoder.d_model,
        'cache_last_time_dim1': len(model.encoder.layers),
        'cache_last_time_dim2': model.encoder.d_model,
        'cache_last_time_dim3': model.encoder.conv_context_size[0],
        'pred_rnn_layers': model.decoder.pred_rnn_layers, 'pred_hidden': model.decoder.pred_hidden,
        'subsampling_factor': 8, 'feat_dim': 128,
        'model_type': 'EncDecHybridRNNTCTCBPEModel', 'version': '1', 'model_author': 'NeMo',
        'url': 'https://huggingface.co/' + lock['model_id'],
        'comment': 'Pathumma RNNT, 560 ms cache-aware streaming, INT8 CPU conversion',
    }
    previous = Path.cwd()
    work = destination / 'export-work'
    work.mkdir(exist_ok=True)
    os.chdir(work)
    try:
        with torch.inference_mode():
            model.set_export_config({'cache_support': True})
            model.encoder.export('encoder.onnx')
            model.decoder.export('decoder.onnx')
            model.joint.export('joiner.onnx')
        graph = onnx.load('encoder.onnx')
        del graph.metadata_props[:]
        for key, value in metadata.items():
            prop = graph.metadata_props.add()
            prop.key, prop.value = key, str(value)
        onnx.save_model(graph, 'encoder.onnx', save_as_external_data=True,
                        all_tensors_to_one_file=True, location='encoder.weights.data')
        del graph
        del model
        import gc
        gc.collect()
        for name in ('encoder', 'decoder', 'joiner'):
            quantize_dynamic(f'{name}.onnx', str(destination / f'{name}.int8.onnx'), weight_type=QuantType.QUInt8)
            # No loose external tensors may be omitted from the portable package.
            graph = onnx.load(str(destination / f'{name}.int8.onnx'), load_external_data=False)
            if any(t.data_location == onnx.TensorProto.EXTERNAL for t in graph.graph.initializer):
                raise ValueError('INT8 export has external tensors')
            onnx.checker.check_model(str(destination / f'{name}.int8.onnx'))
            del graph
    finally:
        os.chdir(previous)

    for filename, remote in [('MODEL-CARD.md', f"https://huggingface.co/{lock['model_id']}/resolve/{lock['revision']}/README.md"),
                              ('LICENSE.html', 'https://www.nvidia.com/en-us/agreements/enterprise-software/nvidia-open-model-license/')]:
        with urllib.request.urlopen(remote, timeout=90) as response:
            content = response.read()
        if len(content) < 100:
            raise ValueError('Missing license or model card')
        (destination / filename).write_bytes(content)
    (destination / 'NOTICE.txt').write_text(
        'Licensed by NVIDIA Corporation under the NVIDIA Open Model License.\n'
        'Pathumma Thai-English adaptation by NECTEC, Pattara Tipaksorn and Siwakorn Kaewwichai.\n'
        'Derivative of nvidia/nemotron-speech-streaming-en-0.6b.\n'
        'Local TH-EN conversion: NeMo to cache-aware ONNX, INT8 dynamic weight quantization, 560 ms chunks.\n'
        'Not endorsed by NVIDIA or NECTEC.\n'
        'NVIDIA Trustworthy AI terms: https://www.nvidia.com/en-us/agreements/trustworthy-ai/terms/\n', encoding='utf-8')
    lock['checkpoint_sha256'] = sha256(checkpoint)
    lock['build_packages'] = {name: importlib.metadata.version(name) for name in ('torch', 'nemo_toolkit', 'onnx', 'onnxruntime')}
    lock['files'] = {name: {'bytes': (destination / name).stat().st_size, 'sha256': sha256(destination / name)}
                     for name in ('encoder.int8.onnx', 'decoder.int8.onnx', 'joiner.int8.onnx', 'tokens.txt')}
    (destination / 'pathumma.json').write_text(json.dumps(lock, indent=2) + '\n', encoding='utf-8')
    # The work directory is private to this export and never part of the artifact.
    shutil.rmtree(work)
    print(json.dumps(lock, indent=2), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    export(parser.parse_args().output)
