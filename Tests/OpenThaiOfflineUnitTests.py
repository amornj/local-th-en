"""Offline capture lifetime, explicit decoding policy and model provenance."""
import base64
import hashlib
import json
from pathlib import Path
from types import SimpleNamespace
import sys
import tempfile
import unittest
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'windows'))
from openthai_offline import Engine, verify_model, MODEL_ID, MODEL_FILES, MAX_SAMPLES


class Tests(unittest.TestCase):
    def engine(self):
        engine=Engine.__new__(Engine)
        engine.np=np
        engine.frames=[]
        engine.samples=0
        engine.active=False
        engine.vad=lambda *_: True
        engine.vad_options=None
        calls=[]
        def transcribe(audio,**options):
            calls.append((audio,dict(options)))
            return iter([SimpleNamespace(text=' ใช้ OpenAI มากมาก ',no_speech_prob=.1,avg_logprob=-.2)]),None
        engine.model=SimpleNamespace(transcribe=transcribe)
        return engine,calls

    def frame(self,count=1600):
        return base64.b64encode((np.ones(count,dtype='<i2')*1000).tobytes()).decode()

    def test_final_only_decoding_and_audio_wipe(self):
        engine,calls=self.engine()
        engine.start()
        for _ in range(5): self.assertEqual(engine.feed(self.frame()),'')
        frames=list(engine.frames)
        self.assertFalse(calls)
        self.assertEqual(engine.finish(),'ใช้ OpenAI มากๆ')
        self.assertEqual(len(calls),1)
        audio,options=calls[0]
        self.assertEqual(len(audio),8000)
        self.assertTrue(np.all(audio==0))
        self.assertTrue(all(np.all(frame==0) for frame in frames))
        self.assertEqual(options['language'],'th')
        self.assertEqual(options['task'],'transcribe')
        self.assertEqual(options['beam_size'],1)
        self.assertEqual(options['no_repeat_ngram_size'],16)
        self.assertEqual(options['chunk_length'],28)
        self.assertTrue(options['vad_filter'])
        self.assertFalse(engine.active)

    def test_cancel_silence_and_repeated_captures(self):
        engine,calls=self.engine()
        engine.start(); engine.feed(self.frame())
        frame=engine.frames[0]
        engine.cancel()
        self.assertTrue(np.all(frame==0))
        engine.start(); engine.feed(base64.b64encode(bytes(32000)).decode())
        self.assertEqual(engine.finish(),'')
        self.assertFalse(calls)
        engine.start(); engine.feed(self.frame(4000))
        self.assertEqual(engine.finish(),'ใช้ OpenAI มากๆ')
        self.assertEqual(len(calls),1)

    def test_invalid_input_and_capture_limit(self):
        engine,_=self.engine()
        with self.assertRaises(ValueError): engine.feed(self.frame())
        engine.start()
        with self.assertRaises(ValueError): engine.start()
        for text in ('invalid!',base64.b64encode(b'x').decode()):
            with self.assertRaises(ValueError): engine.feed(text)
        engine.samples=MAX_SAMPLES
        with self.assertRaises(ValueError): engine.feed(self.frame())
        engine.cancel()

    def test_vad_rejects_non_speech_without_decode(self):
        engine,calls=self.engine()
        engine.vad=lambda *_: False
        engine.start(); engine.feed(self.frame(4000))
        self.assertEqual(engine.finish(),'')
        self.assertFalse(calls)

    def test_wrong_model_and_corrupt_weights_are_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            root=Path(temporary)
            data=b'fixture'
            lock=dict(model_id=MODEL_ID,model_version='2.1',format='ctranslate2',quantization='int8',
                files={name:dict(bytes=len(data),sha256=hashlib.sha256(data).hexdigest()) for name in MODEL_FILES})
            for name in MODEL_FILES: (root/name).write_bytes(data)
            def save(): (root/'openthai-offline.json').write_text(json.dumps(lock))
            save(); verify_model(root)
            lock['model_id']='iapp/OpenThai2.1-ASR-Streaming-20261202'; save()
            with self.assertRaises(ValueError): verify_model(root)
            lock['model_id']=MODEL_ID; save()
            (root/'model.bin').write_bytes(b'changed')
            with self.assertRaises(ValueError): verify_model(root)


if __name__=='__main__': unittest.main()
