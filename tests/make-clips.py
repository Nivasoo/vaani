# Makes spoken Hindi test sentences with two free Piper voices, as 16 kHz raw sound.
import sys, os, numpy as np
from huggingface_hub import hf_hub_download
from piper import PiperVoice
cmds = ["टास्क मैनेजर बंद कर दो", "नोटपैड खोलो", "क्रोम खोलो", "व्हाट्सऐप खोल दो", "आवाज़ चालीस कर दो", "आवाज़ थोड़ी कम करो", "रोशनी सत्तर कर दो", "स्क्रीनशॉट ले लो", "अरिजीत का नया गाना चलाओ", "बीस मिनट बाद चाय याद दिलाना", "दूसरे वाई फाई पर जाओ", "डेस्कटॉप दिखाओ", "लैपटॉप लॉक कर दो", "नीचे स्क्रॉल करो", "यह विंडो बंद करो", "बैटरी कितनी है", "यूट्यूब खोलो", "जीमेल बंद करो", "कितने बजे हैं", "गाना रोको"]
out = sys.argv[1]; os.makedirs(out, exist_ok=True); names = []
for v in ("rohan", "priyamvada"):
    base = f"hi/hi_IN/{v}/medium/hi_IN-{v}-medium.onnx"
    model = hf_hub_download("rhasspy/piper-voices", base); hf_hub_download("rhasspy/piper-voices", base + ".json")
    voice = PiperVoice.load(model)
    for c in cmds:
        ch = list(voice.synthesize(c)); x = np.concatenate([q.audio_float_array for q in ch]); n = int(len(x) * 16000 / ch[0].sample_rate)
        x = np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x); x = np.concatenate([np.zeros(4000), x, np.zeros(6000)])
        (np.clip(x, -1, 1) * 32767).astype("<i2").tofile(f"{out}/{len(names):02d}.pcm"); names.append(c)
open(f"{out}/list.txt", "w", encoding="utf-8").write("\n".join(names))
