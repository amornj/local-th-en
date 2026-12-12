"""Convert the OpenThai 2.1 Offline Whisper checkpoint to portable CPU INT8."""
import argparse
import hashlib
import importlib.metadata
import json
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]


def digest(path):
    with Path(path).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def main(output):
    from huggingface_hub import HfApi, snapshot_download
    from ctranslate2.converters import TransformersConverter
    lock = json.loads((ROOT / 'windows/assets-openthai-offline.json').read_text())
    lock['revision'] = HfApi().model_info(lock['model_id'], revision=lock.get('revision', 'main')).sha
    source = Path(snapshot_download(lock['model_id'], revision=lock['revision'],
        allow_patterns=['*.json', '*.safetensors', 'LICENSE*', 'NOTICE*', 'README.md']))
    config = json.loads((source / 'config.json').read_text())
    if lock.get('checkpoint_sha256') and digest(source / 'model.safetensors') != lock['checkpoint_sha256']:
        raise ValueError('OpenThai Offline source checkpoint checksum mismatch')
    if (config.get('model_type') != 'whisper' or config.get('num_mel_bins') != 128
            or config.get('d_model') != 1280 or config.get('decoder_layers') != 4):
        raise ValueError('Unexpected OpenThai Offline Whisper large-v3-turbo checkpoint')
    output = Path(output).resolve()
    converter = TransformersConverter(str(source), copy_files=['tokenizer.json', 'preprocessor_config.json', 'generation_config.json'])
    converter.convert(str(output), quantization='int8', force=False)
    for name in ('model.bin', 'config.json', 'tokenizer.json', 'preprocessor_config.json'):
        if not (output / name).is_file():
            raise ValueError('Missing converted asset: ' + name)
    for path in source.iterdir():
        if path.name.startswith(('LICENSE', 'NOTICE')):
            shutil.copyfile(path, output / path.name)
    if not (output / 'LICENSE').is_file() or not any(output.glob('NOTICE*')):
        raise ValueError('Original OpenThai licence or notice is missing')
    shutil.copyfile(source / 'README.md', output / 'MODEL-CARD.md')
    (output / 'LOCAL-TH-EN-NOTICE.txt').write_text(
        'OpenThai 2.1 ASR Offline, developed by iApp, launched with AIEAT.\n'
        'Based on OpenAI Whisper large-v3-turbo and a public Thai fine-tune.\n'
        'Local TH-EN modification: CTranslate2 INT8 CPU conversion; greedy Thai transcription,\n'
        '28-second chunks/VAD, 16-token repetition guard and Thai number/repetition cleanup.\n'
        'Not endorsed by iApp, AIEAT or OpenAI. Original LICENSE/NOTICE files are preserved.\n', encoding='utf-8')
    lock['source_files'] = {p.name: dict(bytes=p.stat().st_size, sha256=digest(p))
        for p in source.iterdir() if p.suffix == '.safetensors' or p.name in ('config.json', 'generation_config.json')}
    lock['build_packages'] = {name: importlib.metadata.version(name)
        for name in ('torch', 'transformers', 'ctranslate2')}
    # Include optional converter vocabulary and provenance files as well.
    lock['files'] = {p.name: dict(bytes=p.stat().st_size, sha256=digest(p)) for p in output.iterdir() if p.is_file()}
    (output / 'openthai-offline.json').write_text(json.dumps(lock, indent=2)+'\n',encoding='utf-8')
    print(json.dumps(lock,indent=2),flush=True)


if __name__ == '__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output',type=Path)
    main(parser.parse_args().output)
