"""Export actual OpenThai 2.1 weights; never use the published 2.0 ONNX export."""
import argparse
import gc
import hashlib
import importlib.metadata
import json
import os
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]


def digest(path):
    with Path(path).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def main(output):
    import torch
    import nemo.collections.asr as nemo_asr
    import onnx
    from huggingface_hub import HfApi, hf_hub_download
    from onnxruntime.quantization import QuantType, quantize_dynamic
    from openthai_export_helpers import export_prompted_encoder, save_tokens, add_meta_data, _normalize_prompt_dictionary

    torch.set_num_threads(2)
    lock = json.loads((ROOT / 'windows/assets-openthai.json').read_text())
    # Resolve once and pin EVERY downloaded file to the same immutable revision.
    revision = HfApi().model_info(lock['model_id'], revision=lock.get('revision', 'main')).sha
    lock['revision'] = revision
    checkpoint = hf_hub_download(lock['model_id'], lock['checkpoint'], revision=revision)
    checkpoint_hash = digest(checkpoint)
    if lock.get('checkpoint_sha256') and checkpoint_hash != lock['checkpoint_sha256']:
        raise ValueError('Pinned OpenThai checkpoint checksum mismatch')
    lock['checkpoint_sha256'] = checkpoint_hash
    model = nemo_asr.models.ASRModel.restore_from(checkpoint, map_location=torch.device('cpu')).eval()
    model.encoder.set_default_att_context_size([56, 6])
    prompts = _normalize_prompt_dictionary(model.cfg.model_defaults.prompt_dictionary)
    if 'th-mix' not in prompts:
        raise ValueError('Checkpoint does not support th-mix')
    if len(model.joint.vocabulary) != 14988 or model.cfg.preprocessor.features != 128:
        raise ValueError('Unexpected OpenThai architecture')
    output = Path(output).resolve()
    output.mkdir(parents=True, exist_ok=True)
    work = output / 'export-work'
    work.mkdir(exist_ok=True)
    previous = Path.cwd()
    os.chdir(work)
    try:
        save_tokens(model)
        cfg = model.encoder.streaming_cfg
        def right(value):
            return value[1] if not isinstance(value, int) else value
        chunk = right(cfg.chunk_size)
        dims = dict(window_size=chunk + right(cfg.pre_encode_cache_size),
            cache_last_channel_dim1=len(model.encoder.layers), cache_last_channel_dim2=cfg.last_channel_cache_size,
            cache_last_channel_dim3=model.encoder.d_model, cache_last_time_dim1=len(model.encoder.layers),
            cache_last_time_dim2=model.encoder.d_model, cache_last_time_dim3=model.encoder.conv_context_size[0])
        model.set_export_config({'cache_support': True})
        with torch.inference_mode():
            export_prompted_encoder(asr_model=model, auto_prompt_id=prompts['th-mix'], **dims)
            model.decoder.export('decoder.onnx')
            model.joint.export('joiner.onnx')
        metadata = dict(dims, vocab_size=model.decoder.vocab_size, chunk_size_ms=560, chunk_shift=chunk,
            normalize_type='' if model.cfg.preprocessor.normalize == 'NA' else model.cfg.preprocessor.normalize,
            pred_rnn_layers=model.decoder.pred_rnn_layers, pred_hidden=model.decoder.pred_hidden,
            subsampling_factor=8, feat_dim=128, model_type=type(model).__name__, version='1', model_author='NeMo',
            url='https://huggingface.co/' + lock['model_id'], prompt_dictionary=json.dumps(prompts, sort_keys=True),
            auto_prompt_id=prompts['th-mix'], comment='OpenThai 2.1, 560 ms cache-aware streaming, th-mix')
        del model
        gc.collect()
        add_meta_data('encoder.onnx', metadata)
        for name in ('encoder', 'decoder', 'joiner'):
            target = output / (name + '.int8.onnx')
            quantize_dynamic(name + '.onnx', str(target), weight_type=QuantType.QUInt8)
            graph = onnx.load(str(target), load_external_data=False)
            if any(t.data_location == onnx.TensorProto.EXTERNAL for t in graph.graph.initializer):
                raise ValueError('Portable INT8 export has external tensors')
            onnx.checker.check_model(str(target))
            del graph
            gc.collect()
        shutil.copyfile('tokens.txt', output / 'tokens.txt')
    finally:
        os.chdir(previous)
    for name in ('README.md', 'LICENSE'):
        source = hf_hub_download(lock['model_id'], name, revision=revision)
        shutil.copyfile(source, output / ('MODEL-CARD.md' if name == 'README.md' else 'LICENSE'))
    # Preserve NVIDIA notices from the upstream checkpoint repository.
    for name in HfApi().list_repo_files(lock['model_id'], revision=revision):
        if name.startswith('nvidia/') or name in ('NOTICE', 'LICENSE-OpenMDW-1.1', 'LICENSE-Apache-2.0'):
            target = output / name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(hf_hub_download(lock['model_id'], name, revision=revision), target)
    (output / 'NOTICE.txt').write_text('OpenThai 2.1 ASR Streaming. Developed by iApp, launched with AIEAT.\n'
        'Based on NVIDIA Nemotron 3.5 ASR Streaming 0.6B.\n'
        'Local TH-EN modification: ONNX INT8 CPU conversion, 560 ms streaming, th-mix.\n'
        'Not endorsed by iApp, AIEAT or NVIDIA. See LICENSE and nvidia/ notices.\n', encoding='utf-8')
    lock['build_packages'] = {name: importlib.metadata.version(name) for name in ('torch', 'nemo_toolkit', 'onnx', 'onnxruntime')}
    lock['files'] = {name: dict(bytes=(output / name).stat().st_size, sha256=digest(output / name))
        for name in ('encoder.int8.onnx', 'decoder.int8.onnx', 'joiner.int8.onnx', 'tokens.txt')}
    (output / 'openthai.json').write_text(json.dumps(lock, indent=2) + '\n', encoding='utf-8')
    if work.parent != output or work.name != 'export-work':
        raise ValueError('Unexpected scratch directory')
    shutil.rmtree(work)
    print(json.dumps(lock, indent=2), flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    main(parser.parse_args().output)
