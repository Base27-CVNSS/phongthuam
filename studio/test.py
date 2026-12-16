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
        if "--extended" in sys.argv:
            from pypdf import PdfWriter
            from pypdf.generic import DictionaryObject, NameObject, DecodedStreamObject
            pdf=PdfWriter()
            page=pdf.add_blank_page(width=600,height=800)
            font=DictionaryObject({NameObject("/Type"):NameObject("/Font"),
                NameObject("/Subtype"):NameObject("/Type1"),NameObject("/BaseFont"):NameObject("/Helvetica")})
            page[NameObject("/Resources")]=DictionaryObject({NameObject("/Font"):
                DictionaryObject({NameObject("/F1"):font})})
            stream=DecodedStreamObject()
            stream.set_data(b"BT /F1 12 Tf 50 700 Td (Xin chao) Tj ET")
            page[NameObject("/Contents")]=stream
            pdf.write(str(Path(d)/"demo.pdf"))
            assert "Xin chao" in w.document(Path(d)/"demo.pdf")
            print("PDF OK")
            import numpy as np
            samples,sr=sf.read(str(out))
            ref=Path(d)/"ref.wav"
            sf.write(str(ref),np.resize(samples,4*sr),sr)
            clone=Path(d)/"clone.wav"
            task=dict(text="Đây là bản thử âm thanh.",voices=[{"ref":str(ref)}],gap=0,output=str(clone))
            try:
                w.render(task,model)
            except ValueError as exc:
                assert "xác nhận" in str(exc)
            else:
                raise AssertionError("consent missing")
            w.render(dict(task,consent=True),model)
            assert sf.info(str(clone)).frames > 4800
            print("Synthetic reference OK")

            w.LIB=Path(d)/"library"
            req=dict(name="Mẫu thử",source="Micro",sample=str(ref),version=w.TERMS,pledge=w.PLEDGE)
            for denied in [dict(consent=False),dict(consent=True,version="0"),dict(consent=True,pledge="")]:
                try:
                    w.enroll({**req, **denied},model)
                except ValueError:
                    continue
                raise AssertionError("Missing gate")
            assert not w.LIB.exists()
            key=w.enroll(dict(req,consent=True),model)
            auth=w.read_voice(key)["authorization"]
            assert auth["source"]=="Micro" and auth["time"] and auth["version"]=="1.4" and auth["pledge"]==w.PLEDGE
            assert str(ref) not in w.profile(key).read_text(encoding="utf-8")
            ref.unlink()
            assert any(v[1]==key for v in w.voice_list(model))
            custom=Path(d)/"profile.wav"
            w.render(dict(task,voices=[dict(id=key)],output=str(custom),speed=1.1),model)
            assert sf.info(str(custom)).frames>4800
            assert w.run(dict(op="delete",id=key)) and not list(w.LIB.iterdir())
            print("Consent, local embedding, reuse without original audio and deletion OK")
