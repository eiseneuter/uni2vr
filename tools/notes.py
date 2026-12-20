# Turns Uni2VR voice notes into text: every notes\<profile>\<date_time>.wav without a .txt beside it.
# Lines carry the wall-clock time (start from the file name + offset), so they line up with logs\<profile>.log.
# Usage: python -I notes.py [file.wav | folder]   (default: %LOCALAPPDATA%\Uni2VR\notes)
import os, sys, glob, datetime, wave, audioop, tempfile

def cuda_dlls():
    # ctranslate2 needs cuBLAS 12 and cuDNN 9: PyTorch ships both
    try:
        import importlib.util
        spec = importlib.util.find_spec("torch")
        if spec and spec.origin:
            lib = os.path.join(os.path.dirname(spec.origin), "lib")
            if os.path.isdir(lib):
                os.add_dll_directory(lib); os.environ["PATH"] = lib + os.pathsep + os.environ.get("PATH", "")
    except Exception:
        pass

def main():
    cuda_dlls()
    from faster_whisper import WhisperModel
    arg = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.environ["LOCALAPPDATA"], "Uni2VR", "notes")
    files = [arg] if arg.lower().endswith(".wav") else sorted(glob.glob(os.path.join(arg, "**", "*.wav"), recursive=True))
    todo = [f for f in files if not os.path.exists(f[:-4] + ".txt") or arg.lower().endswith(".wav")]
    if not todo: print("nothing new"); return
    try: model = WhisperModel("large-v3-turbo", device="cuda", compute_type="float16")
    except Exception as e: print("GPU not usable (%s), using CPU" % e); model = WhisperModel("large-v3-turbo", device="cpu", compute_type="int8")
    for f in todo:
        try: start = datetime.datetime.strptime(os.path.basename(f)[:-4], "%Y-%m-%d_%H-%M-%S")
        except ValueError: start = None
        # headset microphones arrive quiet: raise to a fixed peak first, else soft speech is taken for silence
        w = wave.open(f); d = w.readframes(w.getnframes()); rate = w.getframerate(); w.close(); d = audioop.mul(d, 2, min(30.0, 20000.0 / max(1, audioop.max(d, 2))))
        tmp = os.path.join(tempfile.gettempdir(), "guvr_note.wav"); o = wave.open(tmp, "wb"); o.setnchannels(1); o.setsampwidth(2); o.setframerate(rate); o.writeframes(d); o.close()
        # no carrying over of the previous text: in long silences it makes the model repeat itself
        segs, info = model.transcribe(tmp, language="de", vad_filter=True, vad_parameters={"threshold": 0.25, "min_silence_duration_ms": 800}, condition_on_previous_text=False, no_speech_threshold=0.5, beam_size=5)
        lines = []; last = ""
        for s in segs:
            text = s.text.strip()
            if not text or text == last: continue
            last = text; t = (start + datetime.timedelta(seconds=s.start)).strftime("%H:%M:%S") if start else "%7.1f" % s.start
            lines.append("%s  %s" % (t, text))
        with open(f[:-4] + ".txt", "w", encoding="utf-8") as o: o.write("\n".join(lines) + "\n")
        print("%s: %d lines, %.0f s" % (f, len(lines), info.duration))

if __name__ == "__main__":
    main()
