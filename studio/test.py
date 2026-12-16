import ctypes as c
from pathlib import Path
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
import worker as w

assert w.plan("@2 Xin chào\nVâng", [1,2]) == [(1,"Xin chào"),(0,"Vâng")]
assert w.stamp(48000*3601+48) == "01:00:01,001"
assert len(w.plan("xin " * 450, [1])) == 2
for bad in ["", "@0 câu", "@3 câu", "a"*901]:
    try:
        w.plan(bad, [1,2])
    except ValueError:
        continue
    raise AssertionError(bad)
mix = c.CDLL(str(w.HERE/"mixer.dll")).master
mix.argtypes = [c.c_void_p, c.c_void_p, c.c_size_t]
x = (c.c_float*501)(*([2]*501))
y = (c.c_int16*501)()
assert mix(x,y,501)==0 and y[0]==y[-1]==0 and 29000 < max(y) < 29200
x[1] = float("nan")
assert mix(x,y,501)==2
print("DSP / script OK")
if "--real" in sys.argv:
    import soundfile as sf
    model = w.engine()
    voices = [{"id": key} for _,key in model.list_preset_voices()[:2]]
    with tempfile.TemporaryDirectory() as d:
        out = Path(d)/"test.wav"
        job = dict(text="Xin chào các bạn.\n@2 Hôm nay trời thật đẹp.", voices=voices,
                   output=str(out), gap=200)
        w.render(job,model)
        assert sf.info(str(out)).samplerate==48000 and b"AI-generated" in out.read_bytes()
        assert out.with_suffix(".srt").read_text(encoding="utf8").count("-->")==2
        print("CPU INT8 / WAV / SRT OK")
