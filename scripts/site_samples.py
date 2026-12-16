"""Short Vietnamese voice samples for GitHub Pages. No user uploads."""
import sys
from pathlib import Path
import numpy as np
import soundfile as sf

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "studio"))
import worker

if __name__ == "__main__":
    model = worker.engine()
    voices = model.list_preset_voices()
    scripts = {
        "story": [(0, "Sáng sớm, khi sương còn vương trên những tàu lá dừa, con đò đầu tiên đã rời bến.")],
        "book": [(1, "Đồng bằng sông Cửu Long có mạng lưới sông ngòi và kênh rạch chằng chịt.")],
        "talk": [(0, "Cuối tuần này, mình đi đâu nhỉ?"), (1, "Về Bến Tre nhé! Mình nhớ những vườn dừa bên sông rồi.")],
    }
    for name, parts in scripts.items():
        clips = []
        for i, text in parts:
            clip = model.infer(text=text, voice=voices[i][1]).reshape(-1)
            assert len(clip) > 12000 and np.isfinite(clip).all() and np.max(np.abs(clip)) > .001
            clips.extend([clip, np.zeros(14400)])
        x = np.concatenate(clips)
        path = f"site/{name}.mp3"
        with sf.SoundFile(path, "w", 48000, 1) as f:
            f.comment = "AI-generated speech | VieNeu Turbo | Long Ngo"
            f.write(x * (.85 / np.max(np.abs(x))))
        assert sf.info(path).frames > 12000
        print(name, len(x)/48000, "seconds")
