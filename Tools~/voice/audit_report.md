# Gate voice audit: "Ask a grown-up to help!"

Run 2026-12-08 by Claude. Voice **Matilda** (`XrExE9yKIg1WjnnlVkGX`), model `eleven_v4`, 33 clips in `MMKit/Runtime/Resources/MMKit/Voice/`.

## Method

- Every clip was transcribed by ElevenLabs Scribe (`eleven_scribe_v1`), with the language auto-detected.
  The clips were sent through the ElevenLabs MCP connector, not `audit_gate_voice.py`, because no API key was available.
- Each clip went in as a standalone audio file.
  Wiring Scribe straight to the text-to-speech node does not transcribe anything: it returns the text-to-speech word timings and echoes the input. Those first results were thrown away.
- Claude read every transcript against its line, checking:
  - the language detected and how confident Scribe was
  - the words heard
  - pauses between words
  - the clip length, which must be within 1–4.5 s
- What this can't catch: warmth, a slightly odd stress, or the "wrong but intelligible" accent within one language. It also can't fully tell a closely related neighbour language apart (Croatian/Polish, Slovak/Czech, Norwegian/Danish, Malay/Indonesian).

## Results

Duration is the whole file. Lang is what Scribe detected, with its confidence.

| Locale | Lang (p) | Heard | Dur | Verdict |
|---|---|---|---|---|
| en | eng 0.92 | Ask a grown-up to help | 1.88 | pass |
| ar | ara 0.99 | اطلب من الكبار أن يساعدوك | 2.43 | pass |
| cs | ces 0.97 | Požádej dospělého o pomoc | 2.19 | pass |
| da | dan 0.83 | Bed en voksen om hjælp | 1.96 | pass |
| de | deu 0.99 | Frag einen Erwachsenen um Hilfe | 2.43 | pass |
| el | ell 1.00 | Ζήτα από έναν μεγάλο να σε βοηθήσει | 2.51 | pass |
| es | spa 0.98 | Pide ayuda a un adulto | 2.04 | pass |
| es-MX | spa 0.97 | Pídele ayuda a un adulto | 2.12 | pass |
| fi | fin 0.97 | Pyydä aikuista auttamaan | 2.19 | pass |
| fr | fra 0.99 | Demande à un adulte de t'aider | 2.04 | pass, retaken for a Paris accent (see below) |
| fr-CA | fra 0.99 | Demande à un adulte de t'aider | 2.19 | pass (the first fr take, which sounds Canadian) |
| he | heb 1.00 | בקשו עזרה ממבוגר | 1.96 | pass |
| hi | hin 0.96 | किसी बड़े से मदद मांगो | 2.04 | pass (मांगो/माँगो are spelling variants) |
| hr | pol 0.43 | Zamoli odraslú osobu za pomoc | 2.85 | **watch**, see below |
| hu | hun 1.00 | Kérj segítséget egy felnőttől | 2.43 | pass |
| id | ind 0.66 | Minta bantuan orang dewasa ya | 2.19 | pass |
| it | ita 1.00 | Chiedi aiuto a un adulto | 2.12 | pass |
| ja | jpn 1.00 | お家の人に手伝ってもらってね | 2.35 | pass (kanji form of the kana line) |
| ko | kor 1.00 | 어른한테 도와달라고 해볼까? | 2.27 | pass |
| ms | ind 0.57 | Minta tolong orang dewasa ya | 2.12 | pass (Malay/Indonesian; the words are the Malay line) |
| nl | nld 1.00 | Vraag een volwassene om hulp | 2.12 | pass |
| no | dan 0.38 | Be en voksen om hjelp | 2.19 | pass, low confidence (heard Norwegian spelling "hjelp") |
| pl | pol 0.99 | Poproś dorosłego o pomoc | 2.04 | pass |
| pt | por 0.99 | Peça ajuda a um adulto | 1.96 | pass |
| ro | ron 1.00 | Roagă un adult să te ajute | 2.19 | pass after rewording, see below |
| ru | rus 0.99 | Попроси взрослого помочь | 2.12 | pass |
| sk | ces 0.98 | Popros dospělého o pomoc | 2.27 | **watch**, see below |
| sv | swe 0.58 | Be en vuxen om hjälp | 2.12 | pass |
| th | tha 0.97 | ขอให้ผู้ใหญ่ช่วยนะ | 1.72 | pass |
| tr | tur 0.99 | Bir büyüğünden yardım iste | 2.12 | pass |
| vi | vie 0.99 | Hãy nhờ người lớn giúp nhé | 1.65 | pass after retake, see below |
| zh-Hans | zho 0.96 | 请大人来帮忙吧 | 1.88 | pass |
| zh-Hant | zho 0.96 | 请大人来帮忙吧 | 1.88 | pass, kept (see below) |

All 33 clips are 1.65–2.85 s. No noise or extra words were heard.

## Fixed

- **vi:** the first take was heard as "…người lớn **rút** nhé" instead of "giúp". A retake with the same text and settings was heard exactly right (vie 0.99), so it replaced the clip.
- **ro:** "Cere ajutorul unui adult!" was heard as "**Sere** ajutorul…" in two different takes. Romanian "ce" is said "che", and "sere" means "greenhouses".
  - The line was reworded to "**Roagă un adult să te ajute!**" ("Ask an adult to help you!"), which is also natural child-directed Romanian.
  - That take was heard word for word, at ron 0.999.
  - `gate_voice_lines.json` is updated.

- **fr:** by ear, the first take sounded Canadian. It was regenerated with the language set to `fr-FR` and the v4 tag `[standard French accent from Paris]` in front of the line; the tag is not spoken. Both new takes were heard word for word (fra 0.99), and the one that starts sooner is installed. The first take stays as fr-CA.

## Kept, with a caveat (a native ear should check these first)

- **hr:** the words are right, except that "pomoć" was heard as "pomoc", a common ASR slip. Scribe's language guess is unsure (Polish 0.43), and there is a ~0.3 s pause after "Zamoli".
  - A retake was worse ("Za Mory, …") and kept the pause, so the first take stays.
- **sk:** every word is Slovak, but "dospelého" was heard with a Czech "ě" (dospělého), and the language came back as Czech (0.98). The retake was heard the same way.
  - Slovak children understand Czech easily, so it stays. A Slovak speaker may hear a slight Czech accent.
- **zh-Hant:** Scribe heard the right Mandarin words, written in Simplified, which is Scribe's output choice; spoken Mandarin is the same for both scripts. The Mandarin is fine, so the clip stays.
  - The plan's open question still stands: it may sound mainland rather than Taiwanese.
- **no / sv / da / id / ms:** low language confidence comes from the neighbouring language being so close. The words heard are the intended line in each case.

## Differences from the generation script

The clips were made through the ElevenLabs MCP connector, not `generate_gate_voice.py`.

- **Bitrate:** the clips are `mp3_44100_128` (~50 KB each, 1.7 MB in total), not `mp3_44100_64`. The connector's v4 node doesn't accept an output format, and there is no local encoder (ffmpeg or lame) to re-encode them.
  - Unity re-encodes audio on import, so the build size depends on the import settings, not on these files.
- **Settings:** the v4 node accepts only `stability` and `similarity`. The script's `style`, `use_speaker_boost` and `speed: 0.9` were not applied, so the clips play at normal speed.
- **en:** this is the Matilda sample the voice was chosen from (default settings, no language code).

## Credits

On the Starter plan, the counter reads 1,915 of 32,330 used for this period. That covers the voice samples, all 33 lines, 37 transcriptions, and 5 retakes.
