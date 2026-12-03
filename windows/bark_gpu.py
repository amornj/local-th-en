"""Bark Clean English ASR + cleanup, offline and resident on CUDA."""
import gc
import hashlib
import json
from pathlib import Path


class Engine:
    def __init__(self, directory):
        import numpy as np
        import torch
        from transformers import AutoProcessor, GenerationConfig, ParakeetForTDT, ParakeetTDTConfig
        from bark_runtime import load_state_dict
        directory = Path(directory)
        if not torch.cuda.is_available():
            raise RuntimeError("Bark Clean requires an NVIDIA CUDA GPU. CPU inference is disabled.")
        lock = json.loads(Path(__file__).with_name("assets-advance.json").read_text(encoding="utf-8"))
        for name, record in lock["bark"]["files"].items():
            # The original helper is bundled for attribution; runtime code is the reviewed local adapter.
            path = directory / name
            if path.stat().st_size != record["bytes"]:
                raise RuntimeError("Bark asset size mismatch: " + name)
            with path.open("rb") as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != record["sha256"]:
                    raise RuntimeError("Bark asset checksum mismatch: " + name)
        self.np, self.torch = np, torch
        state, config = load_state_dict(directory / "model.bark")
        self.model = ParakeetForTDT(ParakeetTDTConfig.from_dict(config))
        missing, unexpected = self.model.load_state_dict({k: value.float() for k, value in state.items()}, strict=False)
        if unexpected or any("num_batches_tracked" not in key for key in missing):
            raise RuntimeError("Bark weights do not match the bundled model architecture.")
        del state
        self.model.generation_config = GenerationConfig.from_pretrained(directory / "processor", local_files_only=True)
        self.model = self.model.eval().to(device="cuda", dtype=torch.float16)
        if any(parameter.device.type != "cuda" for parameter in self.model.parameters()):
            raise RuntimeError("Bark was not completely loaded onto CUDA.")
        self.processor = AutoProcessor.from_pretrained(directory / "processor", local_files_only=True)
        gc.collect()

    def transcribe(self, audio):
        # Keep a bounded encoder working set for the two-minute recording limit.
        # Cut long dictation at nearby quiet frames rather than splitting words.
        output = []
        start = 0
        while start < len(audio):
            end = min(len(audio), start + 30 * 16000)
            if end < len(audio):
                candidates = range(max(start + 20 * 16000, end - 5 * 16000), end, 1600)
                end = min(candidates, key=lambda p: float(self.np.mean(audio[p:p + 1600] ** 2)))
            wave = audio[start:end]
            start = end
            if len(wave) < 3200 or float(self.np.sqrt(self.np.mean(wave ** 2))) < .003:
                continue
            inputs = self.processor([wave], sampling_rate=16000, return_tensors="pt", padding=True)
            inputs = {key: value.to(device="cuda", dtype=self.torch.float16) if value.dtype.is_floating_point else value.to("cuda") for key, value in inputs.items()}
            with self.torch.inference_mode():
                result = self.model.generate(**inputs, disable_compile=True)
            text = self.processor.batch_decode(result.sequences, skip_special_tokens=True)[0].strip()
            if "<|" in text or "<think>" in text:
                raise RuntimeError("Bark returned unexpected control tokens.")
            if text:
                output.append(text)
        return " ".join(output)
