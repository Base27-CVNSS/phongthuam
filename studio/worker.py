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
    for i in {i for i, _ in turns}:
        if ref := speakers[i].get("ref"):
            if job.get("consent") is not True:
                raise ValueError("Cần xác nhận quyền dùng giọng mẫu.")
            info = sf.info(ref)
            if info.format != "WAV" or not 3 <= info.duration <= 8 or info.channels > 2 or info.samplerate > 192000:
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
                take = model.infer(text=line, voice=voice.get("id"), ref_audio=voice.get("ref"))
                samples = np.ascontiguousarray(take, dtype=np.float32).reshape(-1)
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
    model = engine()
    if job["op"] == "voices":
        return model.list_preset_voices()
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
