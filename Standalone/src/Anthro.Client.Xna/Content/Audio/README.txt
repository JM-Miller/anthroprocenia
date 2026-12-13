OPTIONAL AUDIO - INACTIVE UNTIL THE CODE IS UNCOMMENTED

Assets\AudioCatalog.json is the single source of truth for all folder locations.
Paths in that catalog are relative to the Content directory, not this directory.
The publish script creates the catalog's empty folders in the published output.
The catalog also covers every UI interaction family and menu/modal transition.
Hooks follow actual input/state changes, including keyboard paths; animation
frames are silent. Pan/zoom/scroll/text cues are rate-limited when enabled.

Put original/licensed music through MonoGame SongProcessor and keep its .xnb
and streaming sidecar outputs. Put effects through SoundEffectProcessor.
Populate each catalog folder with at least one corresponding compiled asset.
Do not rename an MP3/WAV file to .xnb or use Civilization VII recordings.

Read OptionalAudio.cs before enabling its CODE block and matching hooks.
Music and effects stay disabled in the default build; no audio is supplied.
