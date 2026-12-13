namespace Anthro.Client;

public sealed partial class AnthroGame
{
    /*
    OPTIONAL AUDIO - DISABLED

    Assets/AudioCatalog.json is the ONLY source of truth for cue-to-folder routing.
    No other code should contain music/effect paths. Add future cues to that file.
    Paths are relative to the deployed Content directory beside the executable.

    1. Supply your own licensed/original audio. Compile music with SongProcessor
       and effects with SoundEffectProcessor in the matching DesktopGL pipeline.
       Keep the music .xnb AND its generated streaming sidecar file.
    2. Populate every catalog folder with one or more matching compiled .xnb
       assets. Folders and file ordering are case-sensitive/ordinal.
    3. Remove ONLY the CODE block's delimiters below. Uncomment optionalAudio
       hooks throughout the client. The 3D example is independent. Run
       tools\check-optional-code.ps1 to compile-check all enabled callers.
    4. SetScene receives authoritative campaign state. Its hook reads actual
       hostility, including peace/alliance agreements, and retains the current
       campaign music while a council or other map overlay is open.

    Music changes only when its requested context changes, advances when a song
    stops, and loops the folder. Effect variations rotate in filename order.
    Hover effects fire only on entering a different enabled control.
    Repeated pan, zoom and scroll sounds are limited to one per 80 milliseconds;
    animation frames alone never produce sounds. Modal observers report actual
    open/close state changes, including keyboard and map-selection paths.
    Missing/empty/invalid enabled folders or assets fail explicitly.
    No songs or recordings are supplied. Assets remain ContentManager-owned.
    */

    /*
    private enum AudioCue
    {
        MainMenu, War, Peace, Click, Highlight, Shimmer, Reveal, Open, Close,
        Select, Confirm, Cancel, Scroll, Toggle, Input, DragStart, DragEnd,
        Zoom, Pan, Success, Error, Save, Load, Turn, MenuChange, Splash
    }
    private sealed record AudioDefinition(string Folder, bool IsMusic);
    private OptionalAudioPlayer optionalAudio = null!;

    private sealed class OptionalAudioPlayer
    {
        private readonly Dictionary<AudioCue, Microsoft.Xna.Framework.Media.Song[]> songs = [];
        private readonly Dictionary<AudioCue, Microsoft.Xna.Framework.Audio.SoundEffect[]> effects = [];
        private readonly Dictionary<AudioCue, int> variations = [];
        private AudioCue? currentMusic;
        private int track;
        private string? hoveredButton;
        private readonly Dictionary<AudioCue, long> lastEffect = [];

        public OptionalAudioPlayer(Microsoft.Xna.Framework.Content.ContentManager content)
        {
            var options = new System.Text.Json.JsonSerializerOptions
            {
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter<AudioCue>(allowIntegerValues: false) },
                UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
            };
            string catalogPath = System.IO.Path.Combine(System.AppContext.BaseDirectory, "Assets", "AudioCatalog.json");
            var catalog = System.Text.Json.JsonSerializer.Deserialize<Dictionary<AudioCue, AudioDefinition>>(
                System.IO.File.ReadAllText(catalogPath), options)
                ?? throw new System.IO.InvalidDataException("The audio catalog is empty.");
            if (catalog.Count != Enum.GetValues<AudioCue>().Length || Enum.GetValues<AudioCue>().Any(cue => !catalog.ContainsKey(cue)))
                throw new System.IO.InvalidDataException("The audio catalog must define every cue exactly once.");
            foreach (var (cue, definition) in catalog)
            {
                if (definition is null || string.IsNullOrWhiteSpace(definition.Folder) ||
                    !definition.Folder.StartsWith("Audio/", StringComparison.Ordinal) ||
                    definition.Folder.Split('/').Any(part => part is "" or "." or ".." || part.Contains('\\')) ||
                    definition.IsMusic != (cue is AudioCue.MainMenu or AudioCue.War or AudioCue.Peace))
                    throw new System.IO.InvalidDataException("Invalid audio definition for " + cue);
                string directory = System.IO.Path.Combine(System.AppContext.BaseDirectory,
                    content.RootDirectory, definition.Folder.Replace('/', System.IO.Path.DirectorySeparatorChar));
                string[] files = System.IO.Directory.GetFiles(directory, "*.xnb")
                    .Order(StringComparer.Ordinal).ToArray();
                if (files.Length == 0)
                    throw new System.IO.InvalidDataException("No compiled audio in " + directory);
                string Asset(string file) => definition.Folder + "/" + System.IO.Path.GetFileNameWithoutExtension(file);
                if (definition.IsMusic)
                    songs.Add(cue, files.Select(file => content.Load<Microsoft.Xna.Framework.Media.Song>(Asset(file))).ToArray());
                else
                {
                    effects.Add(cue, files.Select(file => content.Load<Microsoft.Xna.Framework.Audio.SoundEffect>(Asset(file))).ToArray());
                    variations.Add(cue, 0);
                }
            }
            Microsoft.Xna.Framework.Media.MediaPlayer.Volume = .35f;
            Microsoft.Xna.Framework.Media.MediaPlayer.IsRepeating = false;
        }

        public void SetScene(bool inChronicle, bool atWar)
        {
            AudioCue cue = !inChronicle ? AudioCue.MainMenu : atWar ? AudioCue.War : AudioCue.Peace;
            if (currentMusic == cue) return;
            Microsoft.Xna.Framework.Media.MediaPlayer.Stop();
            currentMusic = cue;
            track = 0;
            Microsoft.Xna.Framework.Media.MediaPlayer.Play(songs[cue][track]);
        }

        public void Update()
        {
            if (currentMusic is not AudioCue cue ||
                Microsoft.Xna.Framework.Media.MediaPlayer.State != Microsoft.Xna.Framework.Media.MediaState.Stopped)
                return;
            track = (track + 1) % songs[cue].Length;
            Microsoft.Xna.Framework.Media.MediaPlayer.Play(songs[cue][track]);
        }

        public void PlayEffect(AudioCue cue)
        {
            if (!effects.TryGetValue(cue, out var clips))
                throw new System.ArgumentException("The cue is not a sound effect.", nameof(cue));
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (cue is AudioCue.Pan or AudioCue.Zoom or AudioCue.Scroll or AudioCue.Input &&
                lastEffect.TryGetValue(cue, out long previous) &&
                System.Diagnostics.Stopwatch.GetElapsedTime(previous, now).TotalMilliseconds < 80)
                return;
            int index = variations[cue];
            if (!clips[index].Play(.65f, 0, 0))
                throw new System.InvalidOperationException("No audio voice available for " + cue);
            variations[cue] = (index + 1) % clips.Length;
            lastEffect[cue] = now;
        }

        public void Hover(string? button)
        {
            if (button == hoveredButton) return;
            hoveredButton = button;
            if (button is not null) PlayEffect(AudioCue.Highlight);
        }

        public void Stop() => Microsoft.Xna.Framework.Media.MediaPlayer.Stop();
    }

    private (bool Selection, bool Help, string? Confirmation, bool Chrome)? optionalUiState;

    private void PlayOptionalUiTransition(Screen from, Screen to)
    {
        if (from == to) return;
        optionalAudio.PlayEffect(to == Screen.World ? AudioCue.Close :
            from == Screen.World ? AudioCue.Open : AudioCue.MenuChange);
        if (to == Screen.Title) optionalAudio.PlayEffect(AudioCue.Shimmer);
    }

    private void UpdateOptionalAudio()
    {
        bool inChronicle = hasCampaign && screen != Screen.Title;
        bool atWar = campaign.State.Winner is null && campaign.State.Nations.Any(n => n.Id != 0 &&
            Anthro.Core.Campaign.AreHostile(campaign.State, 0, n.Id) &&
            (campaign.State.Units.Any(u => u.Owner == n.Id) || campaign.State.Settlements.Any(c => c.Owner == n.Id)));
        optionalAudio.SetScene(inChronicle, atWar);
        var state = (Selection: selectionPopup, Help: help, Confirmation: confirmation, Chrome: mapChrome);
        if (optionalUiState is { } old)
        {
            if (old.Selection != state.Selection)
                optionalAudio.PlayEffect(state.Selection ? AudioCue.Open : AudioCue.Close);
            if (old.Help != state.Help)
                optionalAudio.PlayEffect(state.Help ? AudioCue.Open : AudioCue.Close);
            if (old.Confirmation != state.Confirmation)
                optionalAudio.PlayEffect(state.Confirmation is null ? AudioCue.Close : AudioCue.Open);
            if (old.Chrome != state.Chrome) optionalAudio.PlayEffect(AudioCue.Toggle);
        }
        optionalUiState = state;
        optionalAudio.Hover(help || confirmation is not null ? null :
            buttons.FirstOrDefault(b => b.Enabled && b.Contains(mouse))?.Caption ??
            scrollbars.FirstOrDefault(bar => bar.Bounds.Contains(mouse))?.Id);
        optionalAudio.Update();
    }
    */
}
