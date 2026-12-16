"""Local UTF-8 JSON protocol. No HTTP listener."""
import ctypes as c
import json
import os
from pathlib import Path
import re
import sys
import tempfile
import unicodedata

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
sys.path[:0] = [str(ROOT / "src"), str(ROOT)]
os.environ.update(HF_HOME=str(HERE / "models"), HF_HUB_OFFLINE="1",
                  HF_HUB_DISABLE_TELEMETRY="1", CUDA_VISIBLE_DEVICES="")


from datetime import datetime, timezone
from uuid import uuid4

TERMS = "1.4"
PLEDGE = "Tôi là chủ giọng hoặc đã được phép nhân bản và sử dụng giọng này. Tôi có quyền sử dụng bản ghi."
LIB = Path(os.environ.get("LOCALAPPDATA", Path.home())) / "PhongThuAmViet" / "voices"


def profile(key):
    if not re.fullmatch(r"local-[0-9a-f]{32}", key):
        raise ValueError("Mã giọng không hợp lệ.")
    return LIB / (key + ".json")


def read_voice(key):
    entry = json.loads(profile(key).read_text(encoding="utf-8"))
    if entry["authorization"]["pledge"] != PLEDGE:
        raise ValueError("Thiếu cam kết sử dụng giọng.")
    return entry


def voice_list(model):
    result = [[label,key,""] for label,key in model.list_preset_voices()]
    for path in sorted(LIB.glob("local-*.json")):
        item = read_voice(path.stem)
        auth = item["authorization"]
        result.append([item["name"],path.stem,auth["source"]+" · "+auth["time"][:10]+" · ĐK "+auth["version"]])
    return result


def enroll(job, model):
    import soundfile as sf
    import numpy as np
    if job.get("consent") is not True or job.get("pledge") != PLEDGE or job.get("version") != TERMS:
        raise ValueError("Cần xác nhận quyền nhân bản và sử dụng giọng.")
    source = job["source"]
    name = job["name"].strip()
    if source not in ("Micro","WAV","MP3","M4A") or not name or len(name)>48 or not name.isprintable():
        raise ValueError("Kiểm tra tên giọng và nguồn mẫu.")
    info = sf.info(job["sample"])
    if info.format not in ("WAV","WAVEX") or not 3 <= info.duration <= 8 or info.channels>2 or info.samplerate>192000:
        raise ValueError("Cần đoạn nói từ 3 đến 8 giây.")
    emb,codes = model.encode_reference(job["sample"])
    auth = dict(pledge=PLEDGE,version=TERMS,source=source,time=datetime.now(timezone.utc).isoformat())
    data = dict(name=name,authorization=auth,speaker_emb=np.asarray(emb).tolist(),
                codes=None if codes is None else np.asarray(codes).tolist())
    LIB.mkdir(parents=True,exist_ok=True)
    key = "local-"+uuid4().hex
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8",dir=LIB,delete=False) as out:
        tmp = Path(out.name)
        json.dump(data,out,ensure_ascii=False,allow_nan=False)
    tmp.replace(profile(key))
    return key


def pace(x, ratio):
    """Overlap adjacent frames at a locally matching waveform phase."""
    import numpy as np
    if not .8 <= ratio <= 1.25:
        raise ValueError("Tốc độ ngoài phạm vi.")
    hop = 960
    if ratio == 1 or len(x)<4*hop:
        return x
    end = round(len(x)/ratio)
    y = np.zeros(end+2*hop,dtype=np.float32)
    y[:2*hop]=x[:2*hop]
    fade = np.linspace(0,1,hop,dtype=np.float32)
    for start in range(hop,end,hop):
        middle = round(start*ratio)
        lo = max(0,middle-360)
        hi = min(len(x)-2*hop,middle+360)
        if hi<lo:
            y[start:end]=np.interp(np.linspace(0,1,end-start),np.linspace(0,1,len(x)-middle),x[middle:])
            break
        windows = np.lib.stride_tricks.sliding_window_view(x[lo:hi+hop],hop)[::4,::8]
        scores = np.sum(windows*y[start:start+hop:8],axis=1)/(np.linalg.norm(windows,axis=1)+1e-8)
        index = lo+4*int(scores.argmax())
        y[start:start+hop] += fade*(x[index:index+hop]-y[start:start+hop])
        y[start+hop:start+2*hop] = x[index+hop:index+2*hop]
    y[-2*hop-240:-2*hop] *= np.linspace(1,0,240)
    return y[:end]


def plan(text, speakers):
    turns = []
    for line in unicodedata.normalize("NFC", text).splitlines():
        line = line.strip()
        if not line:
            continue
        tag = re.match(r"^@(\d+)\s+", line)
        i = int(tag[1])-1 if tag else 0
        if not 0 <= i < len(speakers) or not speakers[i]:
            raise ValueError(f"Chưa chọn giọng cho vai {i+1}.")
        body = line[tag.end():] if tag else line
        while len(body) > 900:
            end = body.rfind(" ", 0, 901)
            if end < 1:
                raise ValueError("Có từ dài hơn 900 ký tự.")
            turns.append((i, body[:end]))
            body = body[end:].lstrip()
        if body:
            turns.append((i, body))
    if not turns:
        raise ValueError("Chưa có lời đọc.")
    return turns


def document(path):
    p = Path(path)
    if p.stat().st_size > 32*1024**2:
        raise ValueError("Tệp vượt 32 MiB.")
    if p.suffix.lower() == ".pdf":
        from pypdf import PdfReader
        pdf = PdfReader(p)
        if pdf.is_encrypted or len(pdf.pages) > 500:
            raise ValueError("PDF có mật khẩu hoặc vượt 500 trang.")
        text = "\n".join(page.extract_text() or "" for page in pdf.pages)
    else:
        text = p.read_text(encoding="utf-8-sig")
    if not text.strip() or len(text) > 500000:
        raise ValueError("Cần văn bản dưới 500.001 ký tự. PDF ảnh cần OCR trước.")
    return text


def engine():
    from vieneu.v3turbo import V3TurboVieNeuTTS
    model = V3TurboVieNeuTTS(device="cpu", backend="onnx", precision="int8")
    if model.sample_rate != 48000:
        raise ValueError("Mô hình phải xuất 48 kHz.")
    return model


def stamp(frames):
    secs, ms = divmod(frames//48, 1000)
    mins, s = divmod(secs, 60)
    h, m = divmod(mins, 60)
    return f"{h:02}:{m:02}:{s:02},{ms:03}"


def render(job, model):
    import numpy as np
    import soundfile as sf
    mix = c.CDLL(str(HERE / "mixer.dll")).master
    mix.argtypes = [c.c_void_p, c.c_void_p, c.c_size_t]
    mix.restype = c.c_int
    speakers = job["voices"]
    turns = plan(job["text"], speakers)
    gap = int(job["gap"])
    if not 0 <= gap <= 3000:
        raise ValueError("Khoảng nghỉ phải từ 0 đến 3000 ms.")
    chosen = {}
    for i in {i for i, _ in turns}:
        key = speakers[i].get("id") or ""
        if key.startswith("local-"):
            item = read_voice(key)
            chosen[i] = dict(speaker_emb=np.asarray(item["speaker_emb"],dtype=np.float32),codes=None if item["codes"] is None else np.asarray(item["codes"],dtype=np.int64))
        if ref := speakers[i].get("ref"):
            if job.get("consent") is not True:
                raise ValueError("Cần xác nhận quyền dùng giọng mẫu.")
            info = sf.info(ref)
            if info.format not in ("WAV","WAVEX") or not 3 <= info.duration <= 8 or info.channels > 2 or info.samplerate > 192000:
                raise ValueError("Chọn WAV 3–8 giây, mono hoặc stereo.")
    target = Path(job["output"]).absolute()
    subs = target.with_suffix(".srt")
    if target.suffix.lower() != ".wav" or target.exists() or subs.exists():
        raise ValueError("Hãy dùng tên WAV mới, chưa có WAV hoặc SRT cùng tên.")
    silence = np.zeros(gap*48, dtype=np.int16)
    with tempfile.TemporaryDirectory(dir=target.parent) as folder:
        wav, srt = Path(folder)/"mix.wav", Path(folder)/"mix.srt"
        with sf.SoundFile(str(wav), "w", 48000, 1, subtype="PCM_16") as out, srt.open("w", encoding="utf-8") as captions:
            out.comment = "AI-generated speech | Phong Thu Am | Long Ngo"
            for k, (i, line) in enumerate(turns, 1):
                voice = speakers[i]
                spoken = line
                for rule in job.get("dictionary","").splitlines():
                    term,sep,reading = rule.partition("=")
                    if sep and term.strip() and reading.strip():
                        spoken = re.sub(r"(?<!\w)"+re.escape(term.strip())+r"(?!\w)",lambda _:reading.strip(),spoken)
                take = model.infer(text=spoken, voice=chosen.get(i,voice.get("id")), ref_audio=voice.get("ref"))
                samples = np.ascontiguousarray(take, dtype=np.float32).reshape(-1)
                samples = pace(samples,float(job.get("speed",1)))
                pcm = np.empty(samples.size, dtype=np.int16)
                if mix(samples.ctypes.data, pcm.ctypes.data, samples.size):
                    raise ValueError(f"Tín hiệu lỗi ở lượt {k}.")
                if k > 1 and gap:
                    out.write(silence)
                start = out.tell()
                if start + pcm.size > 2_000_000_000:
                    raise ValueError("Vượt giới hạn WAV, hãy chia bài.")
                out.write(pcm)
                captions.write(f"{k}\n{stamp(start)} --> {stamp(out.tell())}\n{line}\n\n")
        # Windows rename refuses to replace an existing destination.
        wav.rename(target)
        srt.rename(subs)
    return str(target)


def run(job):
    if job["op"] == "open":
        return document(job["path"])
    if job["op"] == "delete":
        profile(job["id"]).unlink()
        return True
    model = engine()
    if job["op"] == "voices":
        return voice_list(model)
    if job["op"] == "enroll":
        return enroll(job,model)
    if job["op"] == "render":
        return render(job, model)
    raise ValueError("Lệnh không hợp lệ.")


if __name__ == "__main__":
    from contextlib import redirect_stdout
    try:
        with redirect_stdout(sys.stderr):
            result = run(json.load(sys.stdin))
        print(json.dumps(result))
    except Exception as exc:
        print(str(exc), file=sys.stderr)
        sys.exit(1)
