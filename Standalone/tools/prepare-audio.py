"""Convert supplied recordings into DesktopGL streaming music and PCM effects."""
import argparse
from pathlib import Path
import json
import os
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
LEGACY = (
    ("music/MainMenuMusic.mp3", "Music/MainMenu"),
    ("music/EarlyAncientEraMusic.mp3", "Music/EarlyAncient"),
    ("sfx/MajorClick.mp3", "Effects/Major"),
    ("sfx/MinorClick.wav", "Effects/Minor"),
    ("sfx/PanelOpenCloseWhoosh.wav", "Effects/Panel"),
)


def collect_jobs(source_root, output_root):
    catalog = json.loads((ROOT / "src" / "Anthro.Client.Xna" / "Assets" / "AudioCatalog.json").read_text())
    folders = sorted({entry["Folder"].removeprefix("Audio/") for entry in catalog.values()})
    jobs = {}

    def add(source, folder):
        extension = ".ogg" if folder.startswith("Music/") else ".wav"
        destination = output_root / folder / (source.stem + extension)
        key = str(destination).casefold()
        if key in jobs and jobs[key][0] != source:
            raise ValueError(f"Two recordings target {destination}: {jobs[key][0]} and {source}")
        jobs[key] = (source, destination)

    for relative, folder in LEGACY:
        source = source_root / relative
        if source.is_file():
            add(source, folder)
    music = source_root / "music"
    if music.is_dir():
        for source in sorted(music.iterdir()):
            if not source.is_file() or source.suffix.lower() not in (".mp3", ".wav", ".ogg"):
                continue
            matches = [folder for folder in folders if folder.startswith("Music/") and
                       source.stem.casefold().startswith((folder.split("/")[1] + "Era").casefold())]
            if len(matches) == 1:
                add(source, matches[0])
    for folder in folders:
        category, cue = folder.split("/")
        directory = source_root / ("music" if category == "Music" else "sfx") / cue
        directory.mkdir(parents=True, exist_ok=True)
        for source in sorted(directory.iterdir()):
            if source.is_file() and source.suffix.lower() in (".mp3", ".wav", ".ogg"):
                add(source, folder)
    if not jobs:
        raise ValueError(f"No audio recordings found under {source_root}")
    return list(jobs.values())


def convert(jobs):
    pending = [(source, destination) for source, destination in jobs
               if not destination.is_file() or destination.stat().st_size == 0 or
               destination.stat().st_mtime < source.stat().st_mtime]
    if not pending:
        print(f"Audio ready: {len(jobs)} recordings unchanged.")
        return
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        import imageio_ffmpeg
        ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    for source, destination in pending:
        destination.parent.mkdir(parents=True, exist_ok=True)
        temporary = destination.with_name(destination.name + ".tmp")
        extension = destination.suffix[1:]
        codec = ["-c:a", "libvorbis", "-q:a", "5"] if extension == "ogg" else ["-c:a", "pcm_s16le"]
        try:
            subprocess.run([ffmpeg, "-nostdin", "-y", "-loglevel", "error", "-i", str(source),
                            "-vn", "-ar", "44100", "-ac", "2", *codec, "-f", extension, str(temporary)], check=True)
            os.replace(temporary, destination)
        finally:
            temporary.unlink(missing_ok=True)
        print("Converted:", destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT / "sound")
    parser.add_argument("--output", type=Path, default=ROOT / "src" / "Anthro.Client.Xna" / "Content" / "Audio")
    args = parser.parse_args()
    if not args.source.is_dir():
        parser.error(f"Source folder does not exist: {args.source}")
    convert(collect_jobs(args.source, args.output))
