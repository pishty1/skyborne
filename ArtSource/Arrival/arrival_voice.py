"""Render the opening interview with ElevenLabs. Requires Python 3 and ffmpeg."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[2]
LILY = "pFZP5JQG7iQjIQuC4Bku"
GEORGE = "JBFqnCBsd6RMkjVDRZzb"
TAKES = [
    ("00_Interview", LILY, "Start from the beginning."),
    ("01_FirstCrossing", GEORGE, "The beginning? Right. I was sent to Spindle Quay to look for Martin Bell. Forty-six. Missing a week."),
    ("02_TheCall", LILY, "Did anything strike you as odd?"),
    ("03_TheAssignment", GEORGE, "No. Fifth missing person that year. The other four had all walked back through their own front doors. I thought Martin would too."),
]


ALICE = "Xb7hH8MSUJpSbSDYk0k2"
HOTEL = [
    ("04_MileEnd", GEORGE, "It was just getting light when I pulled up at the Mile End. I'd booked a room for two nights."),
    ("05_Morning", ALICE, "Morning. You're early."),
    ("06_Early", GEORGE, "Sorry. Is that a problem?"),
    ("07_Kettle", ALICE, "No, your room's ready. I was just making tea. Would you like some?"),
    ("08_Tea", GEORGE, "Oh, I'd love a cup. Thank you."),
]


def key(path):
    if path:
        match = re.search(r"""(?m)^\s*(?:export\s+)?(?:ELEVENLABS|ELEVENT_LABS)_API_KEY\s*=\s*["']?([^"'\s#]+)""", path.read_text())
        if match:
            return match.group(1)
    elif os.getenv("ELEVENLABS_API_KEY"):
        return os.environ["ELEVENLABS_API_KEY"]
    raise SystemExit("Supply ELEVENLABS_API_KEY or --env-file.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--env-file", type=Path)
    parser.add_argument("--generate", action="store_true", help="Allow a paid request on a cache miss.")
    parser.add_argument("--output", type=Path, default=ROOT/"Assets/Resources/Arrival/Narration")
    parser.add_argument("--hotel", action="store_true", help="Render the arrival and check-in only.")
    args = parser.parse_args()
    takes = HOTEL if args.hotel else TAKES
    if args.hotel and args.output == ROOT/"Assets/Resources/Arrival/Narration":
        args.output = ROOT/"Assets/Resources/Arrival/HotelVoice"
    payload = json.dumps({"model_id": "eleven_v3", "inputs": [
        {"text": line, "voice_id": voice} for _, voice, line in takes
    ]}).encode()
    folder = ROOT/"Builds/QA/SceneOne"/hashlib.sha256(payload).hexdigest()[:16]
    folder.mkdir(parents=True, exist_ok=True)
    cache = folder/"dialogue.json"
    if not cache.exists():
        if not args.generate:
            raise SystemExit("No cached dialogue. Use --generate to request one performance.")
        request = urllib.request.Request("https://api.elevenlabs.io/v1/text-to-dialogue/with-timestamps?output_format=mp3_44100_128",
            data=payload, headers={"xi-api-key": key(args.env_file), "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(request, timeout=120) as response:
                cache.write_bytes(response.read())
                print("Billed characters", response.headers.get("character-cost", "unreported"))
        except urllib.error.HTTPError as error:
            detail = json.loads(error.read()).get("detail", {})
            raise SystemExit(f"ElevenLabs HTTP {error.code} ({detail.get('status') if isinstance(detail, dict) else 'invalid input'})")
    data = json.loads(cache.read_bytes())
    segments = data["voice_segments"]
    if [(s["dialogue_input_index"], s["voice_id"]) for s in segments] != [(i,t[1]) for i,t in enumerate(takes)]:
        raise SystemExit("Unexpected speaker sequence. Inspect cached alignment before cutting.")
    source = folder/"interview.mp3"
    source.write_bytes(base64.b64decode(data["audio_base64"]))
    cuts = [(a["end_time_seconds"]+b["start_time_seconds"])/2 for a,b in zip(segments,segments[1:])]
    # This performance's alignment omits pauses. Cut in verified gaps between speakers.
    if hashlib.sha256(source.read_bytes()).hexdigest() == "8c2f39e55356b598dd37eb6e4f8d66ead0f5ea79689a31d1d554a1dd9d5e5c71":
        cuts = [1.78, 10.32, 13.36]
    if hashlib.sha256(source.read_bytes()).hexdigest() == "120f9801f4b8c37484084ebfccacec522d7e58d08ea4dc874087dcbb1a8db7d3":
        cuts = [5.65, 8.28, 10.82, 15.97]
    args.output.mkdir(parents=True, exist_ok=True)
    for i,(name,_,_) in enumerate(takes):
        start = cuts[i-1] if i else 0
        end = cuts[i] if i<len(cuts) else None
        print(name, start, end)
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", str(source), "-ss", str(start),
                        *(["-to", str(end)] if end else []), "-ar", "44100", "-ac", "1",
                        "-c:a", "pcm_s16le", str(args.output/(name+".wav"))], check=True)


if __name__ == "__main__":
    main()
