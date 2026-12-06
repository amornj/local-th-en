"""Publish verified Windows bundles to GitHub Releases using the configured Git credential helper.

Credentials stay in memory. This never writes credentials to files or command arguments.
"""
import argparse
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import subprocess
import time
import urllib.error
import urllib.parse
import urllib.request


class GitHub:
    def __init__(self, repository):
        if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository):
            raise ValueError("Expected owner/repository")
        self.repository = repository
        environment = {**os.environ, "GIT_TERMINAL_PROMPT": "0", "GCM_INTERACTIVE": "Never"}
        result = subprocess.run(["git", "credential", "fill"], input="protocol=https\nhost=github.com\n\n",
                                text=True, capture_output=True, env=environment, check=False)
        credentials = dict(line.split("=", 1) for line in result.stdout.splitlines() if "=" in line)
        password = credentials.get("password")
        if result.returncode or not password:
            raise RuntimeError("GitHub credentials are unavailable in the configured Git credential helper.")
        self.headers = {"Authorization": "Bearer " + password, "Accept": "application/vnd.github+json",
                        "X-GitHub-Api-Version": "2026-03-10", "User-Agent": "LocalThEn-ReleaseBuilder/1"}

    def api(self, route, data=None, method=None):
        body = json.dumps(data).encode() if data is not None else None
        headers = {**self.headers, "Content-Type": "application/json"}
        address = f"https://api.github.com/repos/{self.repository}" + ("/" + route if route else "")
        request = urllib.request.Request(address,
                                         data=body, headers=headers, method=method)
        try:
            with urllib.request.urlopen(request, timeout=90) as response:
                raw = response.read()
                return json.loads(raw) if raw else None
        except urllib.error.HTTPError as error:
            if error.code == 404 and method in (None, "GET"):
                return None
            raise RuntimeError(f"GitHub API returned HTTP {error.code} for {route}") from None

    def upload(self, release, path):
        with path.open("rb") as stream:
            digest = "sha256:" + hashlib.file_digest(stream, "sha256").hexdigest()
        size = path.stat().st_size
        if size >= 2 * 1024**3:
            raise ValueError("Release assets must be smaller than 2 GiB")
        current = self.api(f"releases/{release['id']}")
        for asset in current["assets"]:
            if asset["name"] != path.name:
                continue
            if asset["state"] == "uploaded" and asset["size"] == size and asset.get("digest") == digest:
                print(f"Verified already uploaded: {path.name}", flush=True)
                return asset
            if asset["state"] == "starter" and current["draft"]:
                # Remove only the failed upload placeholder from this draft.
                self.api(f"releases/assets/{asset['id']}", method="DELETE")
            else:
                raise RuntimeError(f"A different asset named {path.name} already exists; refusing to overwrite it.")
        url = urllib.parse.urlsplit(release["upload_url"].split("{", 1)[0])
        if url.scheme != "https" or url.hostname != "uploads.github.com":
            raise RuntimeError("Unexpected GitHub upload host")
        connection = http.client.HTTPSConnection(url.hostname, timeout=180)
        try:
            connection.putrequest("POST", url.path + "?" + urllib.parse.urlencode({"name": path.name}))
            for name, value in self.headers.items():
                connection.putheader(name, value)
            connection.putheader("Content-Type", "application/zip" if path.suffix == ".zip" else "text/plain" if path.suffix in (".txt", ".sha256", ".md", ".json") else "application/octet-stream")
            connection.putheader("Content-Length", str(size))
            connection.endheaders()
            sent = 0
            next_progress = 64 * 1024**2
            with path.open("rb") as stream:
                while block := stream.read(1024 * 1024):
                    connection.send(block)
                    sent += len(block)
                    if sent >= next_progress or sent == size:
                        print(f"Uploading {path.name}: {sent / size:.0%} ({sent / 1024**2:.0f} MiB)", flush=True)
                        next_progress += 64 * 1024**2
            response = connection.getresponse()
            raw = response.read()
            if response.status != 201:
                raise RuntimeError(f"Asset upload returned HTTP {response.status}")
            asset = json.loads(raw)
            if asset["state"] != "uploaded" or asset["size"] != size or asset.get("digest") != digest:
                raise RuntimeError("Uploaded asset did not match the local size and SHA-256")
            print(f"Verified GitHub SHA-256: {path.name}", flush=True)
            return asset
        finally:
            connection.close()

    def find_release(self, tag):
        release = self.api("releases/tags/" + urllib.parse.quote(tag, safe=""))
        if release is not None:
            return release
        # A draft can exist before its tag is created, so tag lookup may return
        # 404. Find it in the authenticated release listing before creating one.
        matches = []
        page = 1
        while True:
            releases = self.api(f"releases?per_page=100&page={page}") or []
            matches.extend(item for item in releases if item["tag_name"] == tag and item["draft"])
            if len(releases) < 100:
                break
            page += 1
        if len(matches) > 1:
            raise RuntimeError("Multiple drafts use this tag; resolve the duplicate drafts before publishing.")
        return matches[0] if matches else None


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", default="amornj/local-th-en")
    parser.add_argument("--inspect", action="store_true")
    parser.add_argument("--tag", default="v1.0.0")
    parser.add_argument("--make-latest", choices=("true", "false", "legacy"), default="true")
    parser.add_argument("--name", help="Release title; defaults to the stable Windows title")
    parser.add_argument("--prerelease", action="store_true")
    parser.add_argument("--commit")
    parser.add_argument("--notes", type=Path)
    parser.add_argument("--asset", action="append", type=Path, default=[])
    args = parser.parse_args()
    github = GitHub(args.repo)
    if args.inspect:
        repository = github.api("")
        releases = github.api("releases?per_page=10")
        print(json.dumps({"repository": repository["full_name"], "push": repository.get("permissions", {}).get("push"),
                          "releases": [{"tag": r["tag_name"], "draft": r["draft"], "assets": [a["name"] for a in r["assets"]]} for r in releases]}, indent=2))
        return
    if not args.commit or not re.fullmatch("[0-9a-f]{40}", args.commit) or not args.notes or not args.asset:
        parser.error("Publishing requires --commit SHA, --notes FILE and --asset FILE")
    for path in args.asset:
        if not path.is_file():
            raise FileNotFoundError(path)
    release = github.find_release(args.tag)
    title = args.name or "Local TH-EN " + args.tag + " — Complete offline Windows app"
    if release is None:
        release = github.api("releases", {"tag_name": args.tag, "target_commitish": args.commit,
            "name": title,
            "body": args.notes.read_text(encoding="utf-8"), "draft": True, "prerelease": args.prerelease})
        print(f"Created draft release {args.tag}", flush=True)
    elif not release["draft"]:
        raise RuntimeError("The selected release is already public; choose a new version.")
    else:
        release = github.api(f"releases/{release['id']}", {"tag_name": args.tag, "target_commitish": args.commit,
            "name": title,
            "body": args.notes.read_text(encoding="utf-8"), "prerelease": args.prerelease}, method="PATCH")
    for path in args.asset:
        for attempt in range(3):
            try:
                github.upload(release, path)
                break
            except (OSError, http.client.HTTPException) as error:
                if attempt == 2:
                    raise
                print(f"Upload interrupted ({type(error).__name__}); retrying.", flush=True)
                time.sleep(2)
    published = github.api(f"releases/{release['id']}", {"tag_name": args.tag, "target_commitish": args.commit,
        "draft": False, "make_latest": args.make_latest}, method="PATCH")
    if published["tag_name"] != args.tag or published["draft"]:
        raise RuntimeError("GitHub did not publish the requested release tag. Check the release before retrying.")
    print(json.dumps({"release": published["html_url"], "tag": published["tag_name"],
                      "assets": [{"name": a["name"], "size": a["size"], "digest": a.get("digest"),
                                  "url": a["browser_download_url"]} for a in published["assets"]]}, indent=2), flush=True)


if __name__ == "__main__":
    main()
