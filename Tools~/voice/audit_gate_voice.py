#!/usr/bin/env python3
"""
Audits the generated gate voice clips without a native speaker: each clip is transcribed by ElevenLabs
speech-to-text (Scribe), with the language left for Scribe to detect, and compared with the line it should say.

Writes Tools~/voice/audit_report.md: per locale the detected language, what was heard, how close it is to the
intended line, the clip's length, and any flags. Claude then reads the report (it reads every app language) and
decides which clips to regenerate.

What it catches: the wrong language or accent strong enough to be detected as another language, missing, extra or
garbled words, noise or sounds that are not speech, clips that are silent, cut off or too long.
What it cannot judge: how warm the voice sounds, or a stress slightly off in a word that is still understood.

Needs the same key as the generator, in your shell:
    export ELEVENLABS_API_KEY=...

Run from the repo root, after generate_gate_voice.py:
    python3 Tools~/voice/audit_gate_voice.py                # every clip
    python3 Tools~/voice/audit_gate_voice.py --only he th   # just these
"""

import argparse
import difflib
import json
import os
import re
import sys
import unicodedata
import urllib.error
import urllib.request
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LINES = os.path.join(ROOT, "Tools~", "voice", "gate_voice_lines.json")
CLIPS = os.path.join(ROOT, "Runtime", "Resources", "MMKit", "Voice")
REPORT = os.path.join(ROOT, "Tools~", "voice", "audit_report.md")
ENDPOINT = "https://api.elevenlabs.io/v1/speech-to-text"
MODEL = "scribe_v3"

MIN_SECONDS, MAX_SECONDS = 1.0, 4.5   # "Ask a grown-up to help!" is about 2-3 s
MIN_MATCH = 0.80                      # character similarity of what was heard to the line

# Scribe may answer in ISO 639-1 or 639-3; both map to the line's language_code.
ISO3 = {
    "ara": "ar", "ces": "cs", "dan": "da", "deu": "de", "ell": "el", "eng": "en", "spa": "es", "fin": "fi",
    "fra": "fr", "heb": "he", "hin": "hi", "hrv": "hr", "hun": "hu", "ind": "id", "ita": "it", "jpn": "ja",
    "kor": "ko", "msa": "ms", "zsm": "ms", "nld": "nl", "nor": "no", "nob": "no", "pol": "pl", "por": "pt",
    "ron": "ro", "rus": "ru", "slk": "sk", "swe": "sv", "tha": "th", "tur": "tr", "vie": "vi", "zho": "zh",
    "cmn": "zh",
}


def normalise(s):
    """Lower case, no punctuation or spaces, so only the words are compared."""
    s = unicodedata.normalize("NFKC", s).lower()
    return "".join(c for c in s if unicodedata.category(c)[0] in "LMN")


def transcribe(api_key, path):
    boundary = uuid.uuid4().hex
    parts = []
    for name, value in (("model_id", MODEL), ("tag_audio_events", "true"), ("timestamps_granularity", "word")):
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode())
    with open(path, "rb") as f:
        audio = f.read()
    parts.append((f'--{boundary}\r\nContent-Disposition: form-data; name="file"; '
                  f'filename="{os.path.basename(path)}"\r\nContent-Type: audio/mpeg\r\n\r\n').encode() + audio + b"\r\n")
    parts.append(f"--{boundary}--\r\n".encode())
    req = urllib.request.Request(ENDPOINT, data=b"".join(parts), method="POST", headers={
        "xi-api-key": api_key, "Content-Type": f"multipart/form-data; boundary={boundary}"})
    with urllib.request.urlopen(req, timeout=120) as resp:
        return json.loads(resp.read().decode("utf-8"))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--only", nargs="+", metavar="LOCALE")
    args = ap.parse_args()

    api_key = os.environ.get("ELEVENLABS_API_KEY", "")
    if not api_key:
        sys.exit("Set ELEVENLABS_API_KEY in your shell first.")

    with open(LINES, encoding="utf-8") as f:
        lines = json.load(f)["lines"]
    locales = args.only or sorted(lines)

    rows, flagged = [], []
    for locale in locales:
        line = lines[locale]
        path = os.path.join(CLIPS, f"gate_grownup_{locale}.mp3")
        if not os.path.exists(path):
            rows.append((locale, "-", "", "-", "-", "no clip (English plays)", line["text"]))
            flagged.append(locale)
            continue
        try:
            r = transcribe(api_key, path)
        except urllib.error.HTTPError as e:
            msg = e.read().decode("utf-8", "replace")[:200]
            rows.append((locale, "-", "", "-", "-", f"transcription failed {e.code}: {msg}", line["text"]))
            flagged.append(locale)
            continue

        heard = r.get("text", "").strip()
        detected = r.get("language_code", "") or ""
        detected = ISO3.get(detected, detected.split("-")[0])
        words = r.get("words", [])
        ends = [w["end"] for w in words if w.get("end") is not None]
        seconds = r.get("audio_duration_secs") or (max(ends) if ends else 0.0)
        events = [w["text"] for w in words if w.get("type") == "audio_event"]

        # Chinese may come back in either script: compare with both versions of the line.
        targets = [line["text"]]
        if line["language_code"] == "zh":
            targets += [lines[k]["text"] for k in ("zh-Hans", "zh-Hant") if k in lines]
        match = max(difflib.SequenceMatcher(None, normalise(heard), normalise(t)).ratio() for t in targets)

        flags = []
        if detected != line["language_code"]:
            flags.append(f"heard as {detected or '?'} ({r.get('language_probability', 0):.0%})")
        if match < MIN_MATCH:
            flags.append("words differ")
        if seconds < MIN_SECONDS:
            flags.append("too short")
        if seconds > MAX_SECONDS:
            flags.append("too long")
        if events:
            flags.append("sounds: " + ", ".join(events))
        if flags:
            flagged.append(locale)
        rows.append((locale, detected, heard, f"{match:.0%}", f"{seconds:.1f} s", "; ".join(flags) or "ok", line["text"]))
        print(f"{locale:8} {detected:3} {match:4.0%} {seconds:4.1f}s  {'; '.join(flags) or 'ok'}")

    with open(REPORT, "w", encoding="utf-8") as f:
        f.write("# Gate voice audit\n\n")
        f.write(f"Each clip transcribed by ElevenLabs {MODEL} with the language auto-detected, then compared with its line. "
                "Japanese often comes back in kanji and Chinese in either script, so a lower match there can still be right: read what was heard.\n\n")
        f.write("| Locale | Heard as | Match | Length | Flags | Heard | Line |\n|---|---|---|---|---|---|---|\n")
        for row in rows:
            f.write("| " + " | ".join(str(c).replace("|", "/") for c in row) + " |\n")
        f.write(f"\nFlagged: {', '.join(flagged) if flagged else 'none'}\n")
    print(f"\nReport: {os.path.relpath(REPORT, ROOT)}. Flagged: {', '.join(flagged) if flagged else 'none'}")


if __name__ == "__main__":
    main()
