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
import zipfile

SITE = Path("site")
API = "repos/" + os.environ["GITHUB_REPOSITORY"] + "/actions/"
EXE = "PhongThuAm-Setup-x64.exe"
MEDIA = ("story.mp3", "book.mp3", "talk.mp3")
SHA = os.environ["GITHUB_SHA"]
INPUTS = ["studio", "src", "apps", "scripts/fetch_models.py", "scripts/site_samples.py",
          "NOTICE", "LICENSE", "DIEU-KHOAN.md", "THIRD-PARTY-NOTICES.md"]


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def metadata(path):
    return json.loads(subprocess.check_output(["gh", "api", API+path]))


def restore():
    # Only published machine assets from this project's own scanned main builds.
    runs = metadata("workflows/pages.yml/runs?branch=main&per_page=30")
    for run in runs["workflow_runs"]:
        if run["status"] != "completed" or run["event"] not in ("push","workflow_dispatch"):
            continue
        source = run["head_sha"]
        if not re.fullmatch("[0-9a-f]{40}", source):
            continue
        if subprocess.run(["git","merge-base","--is-ancestor",source,SHA]).returncode:
            continue
        if subprocess.run(["git","diff","--quiet",source,SHA,"--",*INPUTS]).returncode:
            return False
        rid = int(run["id"])
        jobs = metadata(f"runs/{rid}/jobs")["jobs"]
        passed = {job["name"] for job in jobs if job["conclusion"]=="success"}
        if not {"build","scan","test"}.issubset(passed):
            continue
        artifacts = metadata(f"runs/{rid}/artifacts")["artifacts"]
        artifact = next((a for a in artifacts if a["name"]=="website-preview" and not a["expired"]),None)
        if not artifact:
            continue
        with tempfile.TemporaryDirectory() as folder:
            archive = Path(folder)/"preview.zip"
            with archive.open("wb") as out:
                subprocess.run(["gh","api",API+f"artifacts/{artifact['id']}/zip"],stdout=out,check=True)
            if "sha256:"+digest(archive) != artifact["digest"]:
                raise ValueError("Artifact digest mismatch")
            with zipfile.ZipFile(archive) as z:
                if "release.json" not in z.namelist():
                    return False
                release = json.loads(z.read("release.json"))["installer"]
                if release["source"] != source or int(release["run"]) != rid:
                    raise ValueError("Unmatched scan provenance")
                for name in (EXE, *MEDIA):
                    with z.open(name) as stream, (Path(folder)/name).open("wb") as out:
                        shutil.copyfileobj(stream,out)
                    if digest(Path(folder)/name) != release["hashes"][name]:
                        raise ValueError("Checksum mismatch for " + name)
            for name in (EXE, *MEDIA):
                shutil.move(str(Path(folder)/name),str(SITE/name))
        Path("build-info.json").write_text(json.dumps(release),encoding="utf-8")
        print("Reusing verified installer", source, digest(SITE/EXE))
        return True
    return False


def publish():
    shutil.copyfile("studio/Terms.txt", SITE/"dieu-khoan.txt")
    info = json.loads(Path("build-info.json").read_text(encoding="utf-8-sig"))
    info["hashes"] = {name:digest(SITE/name) for name in (EXE,*MEDIA)}
    checksum = info["hashes"][EXE]
    (SITE/"SHA256.txt").write_text(f"{checksum}  {EXE}\n",encoding="ascii",newline="\n")
    version = re.search(r"^AppVersion=([0-9.]+)$",Path("studio/offline.iss").read_text(encoding="utf-8-sig"),re.M)[1]
    page = (SITE/"index.html").read_text(encoding="utf-8")
    for asset in ("style.css", "player.js", "studio.ico"):
        path = SITE/asset
        name = f"{path.stem}-{digest(path)[:16]}{path.suffix}"
        shutil.copyfile(path,SITE/name)
        page = page.replace(asset+"?v=SITE_REVISION",name)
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
            except (OSError, ValueError, KeyError, TypeError, subprocess.CalledProcessError, zipfile.BadZipFile) as error:
                print("Building from source instead:", error)
        with open(os.environ["GITHUB_OUTPUT"],"a",encoding="utf-8") as out:
            print("reused="+str(reused).lower(),file=out)
    elif sys.argv[1] == "publish":
        publish()
    else:
        raise SystemExit(2)
