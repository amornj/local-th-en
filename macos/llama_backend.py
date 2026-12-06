"""Private CPU llama.cpp child. Only loopback HTTP is used; no model downloads."""
import hashlib
import json
from pathlib import Path
import secrets
import socket
import subprocess
import time
import urllib.error
import urllib.request

CHINDA_SHA256 = 'ba1cafed53518d5de8eb76ac228c227a9b01ace7bd2793513042c067a624ed6a'


class LlamaBackend:
    def __init__(self, model, server, threads=2):
        with Path(model).open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != CHINDA_SHA256:
                raise ValueError('ChindaMT checksum mismatch')
        self.process = None
        self.client = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        self.key = secrets.token_hex(32)
        with socket.socket() as reservation:
            reservation.bind(('127.0.0.1', 0))
            port = reservation.getsockname()[1]
        self.base = f'http://127.0.0.1:{port}'
        try:
            self.process = subprocess.Popen([
                str(server), '-m', str(model), '--host', '127.0.0.1', '--port', str(port),
                '--api-key', self.key, '--alias', 'local-th-en-chinda', '-c', '4096', '-np', '1',
                '-ngl', '0', '-t', str(threads), '-tb', str(threads),
                '--sleep-idle-seconds', '-1', '--no-webui', '--log-disable'],
                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            deadline = time.monotonic() + 180
            while time.monotonic() < deadline:
                if self.process.poll() is not None:
                    raise RuntimeError('Bundled ChindaMT engine could not start')
                try:
                    if self.request('/health', timeout=2).get('status') == 'ok':
                        return
                except (OSError, urllib.error.URLError):
                    pass
                time.sleep(0.2)
            raise TimeoutError('ChindaMT model loading timed out')
        except BaseException:
            self.close()
            raise

    def request(self, route, body=None, timeout=170):
        if self.process is None or self.process.poll() is not None:
            raise RuntimeError('ChindaMT engine stopped')
        request = urllib.request.Request(self.base + route,
            data=json.dumps(body).encode() if body is not None else None,
            headers={'Authorization': 'Bearer ' + self.key, 'Content-Type': 'application/json'})
        with self.client.open(request, timeout=timeout) as response:
            return json.load(response)

    def tokenize(self, data):
        return self.request('/tokenize', {'content': data.decode('utf8'), 'add_special': False})['tokens']

    def __call__(self, prompt, **options):
        return self.request('/v1/completions', {'model': 'local-th-en-chinda', 'prompt': prompt,
                                              'stream': False, **options})

    def close(self):
        if self.process is not None:
            if self.process.poll() is None:
                self.process.terminate()
                try:
                    self.process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    self.process.kill(); self.process.wait(timeout=5)
            self.process = None
