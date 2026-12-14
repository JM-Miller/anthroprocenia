import importlib.util
from pathlib import Path
import os
import shutil
import subprocess
import tempfile
import unittest
import wave

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("prepare_audio", ROOT / "tools" / "prepare-audio.py")
audio = importlib.util.module_from_spec(spec)
spec.loader.exec_module(audio)


class AudioConversionTests(unittest.TestCase):
    def test_loose_era_recordings_are_assigned_to_their_era(self):
        with tempfile.TemporaryDirectory(prefix="anthro-audio-check-") as temporary:
            base = Path(temporary)
            music = base / "sound" / "music"
            music.mkdir(parents=True)
            names = ("EarlyAncientEraBgMusic1.mp3", "LateAncientEraBgMusic1.mp3",
                     "LateClassicalEraBgMusic1.wav", "EarlyContemporaryEraMusic.ogg")
            for name in names:
                (music / name).touch()
            jobs = audio.collect_jobs(base / "sound", base / "output")
            self.assertEqual({(source.name, destination.relative_to(base / "output").as_posix())
                              for source, destination in jobs}, {
                (names[0], "Music/EarlyAncient/EarlyAncientEraBgMusic1.ogg"),
                (names[1], "Music/LateAncient/LateAncientEraBgMusic1.ogg"),
                (names[2], "Music/LateClassical/LateClassicalEraBgMusic1.ogg"),
                (names[3], "Music/EarlyContemporary/EarlyContemporaryEraMusic.ogg")})

    def test_folder_inputs_convert_and_preserve_sources(self):
        with tempfile.TemporaryDirectory(prefix="anthro-audio-check-") as temporary:
            base = Path(temporary)
            music = base / "sound" / "music" / "LateAncient" / "score.wav"
            effect = base / "sound" / "sfx" / "Major" / "click.mp3"
            music.parent.mkdir(parents=True)
            effect.parent.mkdir(parents=True)
            shutil.copyfile(ROOT / "sound" / "sfx" / "MinorClick.wav", music)
            shutil.copyfile(ROOT / "sound" / "sfx" / "MajorClick.mp3", effect)
            original = music.read_bytes(), effect.read_bytes()
            jobs = audio.collect_jobs(base / "sound", base / "output")
            audio.convert(jobs)
            score = base / "output" / "Music" / "LateAncient" / "score.ogg"
            click = base / "output" / "Effects" / "Major" / "click.wav"
            self.assertEqual(score.read_bytes()[:4], b"OggS")
            with wave.open(str(click)) as sound:
                self.assertEqual((sound.getnchannels(), sound.getsampwidth(), sound.getframerate()), (2, 2, 44100))
                self.assertGreater(sound.getnframes(), 0)
            self.assertEqual((music.read_bytes(), effect.read_bytes()), original)
            times = score.stat().st_mtime_ns, click.stat().st_mtime_ns
            audio.convert(jobs)
            self.assertEqual((score.stat().st_mtime_ns, click.stat().st_mtime_ns), times)

    def test_collisions_fail_before_overwriting(self):
        with tempfile.TemporaryDirectory(prefix="anthro-audio-check-") as temporary:
            source = Path(temporary) / "sound"
            folder = source / "music" / "MainMenu"
            folder.mkdir(parents=True)
            (folder / "same.mp3").touch()
            (folder / "same.wav").touch()
            with self.assertRaisesRegex(ValueError, "Two recordings target"):
                audio.collect_jobs(source, Path(temporary) / "output")

    def test_missing_recordings_fail_explicitly(self):
        with tempfile.TemporaryDirectory(prefix="anthro-audio-check-") as temporary:
            with self.assertRaisesRegex(ValueError, "No audio recordings"):
                audio.collect_jobs(Path(temporary), Path(temporary) / "output")

    def test_failed_conversion_preserves_existing_output(self):
        with tempfile.TemporaryDirectory(prefix="anthro-audio-check-") as temporary:
            base = Path(temporary)
            source, destination = base / "invalid.mp3", base / "existing.wav"
            source.write_bytes(b"not an audio recording")
            destination.write_bytes(b"previous output")
            os.utime(destination, (0, 0))
            with self.assertRaises(subprocess.CalledProcessError):
                audio.convert([(source, destination)])
            self.assertEqual(destination.read_bytes(), b"previous output")
            self.assertFalse(destination.with_name(destination.name + ".tmp").exists())


if __name__ == "__main__":
    unittest.main()
