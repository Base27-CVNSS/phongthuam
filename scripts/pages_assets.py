"""Keep the scanned public distribution when only the website changed."""
from pathlib import Path
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request

SITE = Path("site")
BASE = "https://base27-cvnss.github.io/phongthuam/"
EXE = "PhongThuAm-Setup-x64.exe"
MEDIA = ("story.mp3", "book.mp3", "talk.mp3")
SHA = os.environ["GITHUB_SHA"]
INPUTS = ["studio", "src", "apps", "scripts/fetch_models.py", "scripts/site_samples.py",
          "NOTICE", "LICENSE", "DIEU-KHOAN.md", "THIRD-PARTY-NOTICES.md"]
# Migration from the last verified installer published before the manifest existed.
FIRST = dict(source="75102707786471862e0fcc36889557e280f59e9d", run=49739971818,
             disk=529.56, hashes={EXE:"cb24efcff27f025323b5143aecd2812a25efa7bcd3207fc42358aec669bd998f"})


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def get(name):
    return urllib.request.urlopen(BASE + name + "?check=" + SHA, timeout=90)


def restore():
    try:
        with get("release.json") as response:
            release = json.load(response)["installer"]
    except (OSError, ValueError, KeyError):
        release = FIRST
    source = release["source"]
    if not re.fullmatch("[0-9a-f]{40}", source):
        raise ValueError("Invalid installer source")
    if subprocess.run(["git","merge-base","--is-ancestor",source,SHA]).returncode:
        return False
    if subprocess.run(["git","diff","--quiet",source,SHA,"--",*INPUTS]).returncode:
        return False
    with tempfile.TemporaryDirectory() as folder:
        for name in (EXE, *MEDIA):
            local = Path(folder) / name
            with get(name) as response, local.open("wb") as out:
                shutil.copyfileobj(response,out)
            if name == EXE or release is not FIRST:
                if digest(local) != release["hashes"][name]:
                    raise ValueError("Checksum mismatch for " + name)
        for name in (EXE, *MEDIA):
            shutil.move(str(Path(folder)/name),str(SITE/name))
    Path("build-info.json").write_text(json.dumps(release),encoding="utf-8")
    print("Reusing verified installer", source, digest(SITE/EXE))
    return True


def publish():
    info = json.loads(Path("build-info.json").read_text(encoding="utf-8-sig"))
    info["hashes"] = {name:digest(SITE/name) for name in (EXE,*MEDIA)}
    checksum = info["hashes"][EXE]
    (SITE/"SHA256.txt").write_text(f"{checksum}  {EXE}\n",encoding="ascii",newline="\n")
    version = re.search(r"^AppVersion=([0-9.]+)$",Path("studio/offline.iss").read_text(encoding="utf-8-sig"),re.M)[1]
    page = (SITE/"index.html").read_text(encoding="utf-8")
    for token, value in {
        "INSTALLER_SIZE": (SITE/EXE).stat().st_size/1048576,
        "PAYLOAD_SIZE": float(info["disk"]),
        "BUILD_RUN": int(info["run"]),
        "APP_VERSION": version,
        "INSTALLER_HASH": checksum,
        "SITE_REVISION": SHA,
        "SHORT_SHA": SHA[:7]
    }.items():
        if isinstance(value,float):
            value = f"{value:.2f}".rstrip("0").rstrip(".").replace(".",",")
        page = page.replace(token,str(value))
    (SITE/"index.html").write_text(page,encoding="utf-8",newline="\n")
    (SITE/"release.json").write_text(json.dumps(dict(revision=SHA,version=version,installer=info)),
                                    encoding="utf-8")


if __name__ == "__main__":
    if sys.argv[1] == "restore":
        reused = False
        if os.environ["GITHUB_EVENT_NAME"] == "push":
            try:
                reused = restore()
            except (OSError, ValueError, KeyError, TypeError) as error:
                print("Building from source instead:", error)
        with open(os.environ["GITHUB_OUTPUT"],"a",encoding="utf-8") as out:
            print("reused="+str(reused).lower(),file=out)
    elif sys.argv[1] == "publish":
        publish()
    else:
        raise SystemExit(2)
