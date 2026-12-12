"""Actual Thai/mixed recordings, final-only decoding and packet independence."""
import base64
import json
from pathlib import Path
import sys
import time
import wave
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'windows'))
# Prefer the distributed GPU engine and its private CUDA libraries when the
# model path points into a complete portable application.
if len(sys.argv) > 1:
    app = Path(sys.argv[1]).resolve().parents[1]
    if (app/'openthai_offline.py').is_file(): sys.path.insert(0,str(app))
from openthai_offline import Engine, verify_model


def read(path):
    with wave.open(str(path),'rb') as f:
        assert (f.getframerate(),f.getnchannels(),f.getsampwidth())==(16000,1,2)
        return np.frombuffer(f.readframes(f.getnframes()),dtype='<i2')


def main():
    model,thai,english=map(Path,sys.argv[1:4])
    verify_model(model)
    engine=Engine(model,2)
    # A long quiet gap also exercises the offline VAD segmentation path.
    audio=np.concatenate([read(thai),np.zeros(16000,dtype='<i2'),read(english)])
    outputs=[]
    for chunk in (1600,len(audio)):
        engine.start()
        started=time.perf_counter()
        for p in range(0,len(audio),chunk):
            assert engine.feed(base64.b64encode(audio[p:p+chunk].tobytes()).decode())==''
        text=engine.finish()
        assert any('\u0e00'<=c<='\u0e7f' for c in text),text
        assert text.strip(),text
        outputs.append(text)
        print(json.dumps(dict(text=text,chunk_samples=chunk,seconds=round(time.perf_counter()-started,3),
            latin_output=any(c.isascii() and c.isalpha() for c in text))),flush=True)
    assert outputs[0]==outputs[1],'Transport packet size changed offline transcription'
    engine.start(); engine.feed(base64.b64encode(bytes(32000)).decode())
    assert engine.finish()==''
    print('PASS: OpenThai Offline CPU, real mixed speech, final-only output, pause segmentation, repeated sessions and silence')


if __name__=='__main__': main()
