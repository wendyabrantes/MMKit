#!/usr/bin/env python3
"""
Generates the grown-ups gate voice line ("Ask a grown-up to help!") in every app language with ElevenLabs.

Reads Tools~/voice/gate_voice_lines.json and writes one clip per locale to
Runtime/Resources/MMKit/Voice/gate_grownup_<locale>.mp3, which MMKit's gate loads for the current language
(English when a clip is missing).

Needs, in your shell (never in a file in the repo):
    export ELEVENLABS_API_KEY=...        # ElevenLabs › Developers › API keys
    export ELEVENLABS_VOICE_ID=...       # the voice's ID, from its page in ElevenLabs › Voices

Run from the repo root:
    python3 Tools~/voice/generate_gate_voice.py                 # every locale without a clip yet
    python3 Tools~/voice/generate_gate_voice.py --only en fr    # just these
    python3 Tools~/voice/generate_gate_voice.py --force         # regenerate all (after changing the voice)
    python3 Tools~/voice/generate_gate_voice.py --dry-run       # show what would be sent, call nothing

Uses only the Python standard library. One voice for every language: the game's voice.
About 1,000 characters in total for all 33 lines.
"""

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LINES = os.path.join(ROOT, "Tools~", "voice", "gate_voice_lines.json")
OUT_DIR = os.path.join(ROOT, "Runtime", "Resources", "MMKit", "Voice")
OUT_NAME = "gate_grownup_{locale}.mp3"
ENDPOINT = "https://api.elevenlabs.io/v1/text-to-speech/{voice_id}?output_format={fmt}"
OUTPUT_FORMAT = "mp3_44100_64"   # ~20 KB for a 2-3 s line; Unity re-encodes it for each platform anyway

# Calm and clear for a small child: steady (higher stability), a little slower than default.
VOICE_SETTINGS = {"stability": 0.6, "similarity_boost": 0.8, "style": 0.2, "use_speaker_boost": True, "speed": 0.9}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--only", nargs="+", metavar="LOCALE", help="only these locales")
    ap.add_argument("--force", action="store_true", help="regenerate clips that already exist")
    ap.add_argument("--dry-run", action="store_true", help="print the requests, call nothing")
    args = ap.parse_args()

    with open(LINES, encoding="utf-8") as f:
        data = json.load(f)
    model_id = data["model_id"]
    lines = data["lines"]

    if args.only:
        unknown = [l for l in args.only if l not in lines]
        if unknown:
            sys.exit(f"Unknown locale(s): {', '.join(unknown)}. Known: {', '.join(sorted(lines))}")
        locales = args.only
    else:
        locales = sorted(lines)

    api_key = os.environ.get("ELEVENLABS_API_KEY", "")
    voice_id = os.environ.get("ELEVENLABS_VOICE_ID", "")
    if not args.dry_run and (not api_key or not voice_id):
        sys.exit("Set ELEVENLABS_API_KEY and ELEVENLABS_VOICE_ID in your shell first (see the top of this file).")

    os.makedirs(OUT_DIR, exist_ok=True)
    made, skipped, failed = [], [], []
    for locale in locales:
        line = lines[locale]
        path = os.path.join(OUT_DIR, OUT_NAME.format(locale=locale))
        if os.path.exists(path) and not args.force:
            skipped.append(locale)
            continue

        body = {
            "text": line["text"],
            "model_id": model_id,
            "language_code": line["language_code"],
            "voice_settings": VOICE_SETTINGS,
        }
        if args.dry_run:
            print(f"{locale:8} {line['language_code']:3} {line['text']}")
            continue

        req = urllib.request.Request(
            ENDPOINT.format(voice_id=voice_id, fmt=OUTPUT_FORMAT),
            data=json.dumps(body).encode("utf-8"),
            headers={"xi-api-key": api_key, "Content-Type": "application/json", "Accept": "audio/mpeg"},
            method="POST",
        )
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
                audio = resp.read()
        except urllib.error.HTTPError as e:
            detail = e.read().decode("utf-8", "replace")[:300]
            print(f"{locale:8} FAILED {e.code}: {detail}")
            failed.append(locale)
            continue
        except urllib.error.URLError as e:
            print(f"{locale:8} FAILED: {e.reason}")
            failed.append(locale)
            continue

        with open(path, "wb") as f:
            f.write(audio)
        print(f"{locale:8} {len(audio) // 1024:3} KB  {line['text']}")
        made.append(locale)
        time.sleep(0.3)   # stay well under the API's request rate

    if args.dry_run:
        return
    print(f"\nMade {len(made)}, kept {len(skipped)} existing, failed {len(failed)}.")
    if failed:
        print("Failed (the game says the English line for these): " + ", ".join(failed))
        sys.exit(1)


if __name__ == "__main__":
    main()
