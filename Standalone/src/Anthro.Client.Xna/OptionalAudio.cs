using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Anthro.Client;

public sealed partial class AnthroGame
{
    private enum AudioCue
    {
        MainMenu, War, Peace, Click, Highlight, Shimmer, Reveal, Open, Close,
        Select, Confirm, Cancel, Scroll, Toggle, Input, DragStart, DragEnd,
        Zoom, Pan, Success, Error, Save, Load, Turn, MenuChange, Splash,
        EarlyAncient, LateAncient, EarlyClassical, LateClassical, EarlyMedieval,
        LateMedieval, EarlyModern, LateModern, EarlyContemporary
    }
    private static readonly AudioCue[] EraMusic =
    [
        AudioCue.EarlyAncient, AudioCue.LateAncient, AudioCue.EarlyClassical,
        AudioCue.LateClassical, AudioCue.EarlyMedieval, AudioCue.LateMedieval,
        AudioCue.EarlyModern, AudioCue.LateModern, AudioCue.EarlyContemporary
    ];
    private sealed record AudioDefinition(string Folder, bool IsMusic, bool Optional = false);
    private OptionalAudioPlayer optionalAudio = null!;
    private bool campaignMusicStarted;

    private sealed class OptionalAudioPlayer : IDisposable
    {
        private readonly Dictionary<AudioCue, Song[]> songs = [];
        private readonly Dictionary<AudioCue, SoundEffect[]> effects = [];
        private readonly Dictionary<string, Song> songAssets = [];
        private readonly Dictionary<string, SoundEffect> effectAssets = [];
        private readonly Dictionary<AudioCue, int> variations = [];
        private readonly Dictionary<AudioCue, long> lastEffect = [];
        private readonly HashSet<AudioCue> missingEraWarnings = [];
        private AudioCue? currentMusic;
        private int track;
        private string? hoveredButton;

        public OptionalAudioPlayer(Microsoft.Xna.Framework.Content.ContentManager content)
        {
            var options = new JsonSerializerOptions
            {
                Converters = { new JsonStringEnumConverter<AudioCue>(allowIntegerValues: false) },
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
            };
            var catalog = JsonSerializer.Deserialize<Dictionary<AudioCue, AudioDefinition>>(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "AudioCatalog.json")), options)
                ?? throw new InvalidDataException("The audio catalog is empty.");
            if (catalog.Count != Enum.GetValues<AudioCue>().Length || Enum.GetValues<AudioCue>().Any(cue => !catalog.ContainsKey(cue)))
                throw new InvalidDataException("The audio catalog must define every cue.");
            foreach (var (cue, definition) in catalog)
            {
                if (definition is null || !definition.Folder.StartsWith("Audio/", StringComparison.Ordinal) ||
                    definition.Folder.Split('/').Any(part => part is "" or "." or ".." || part.Contains('\\')) ||
                    definition.IsMusic != (cue is AudioCue.MainMenu or AudioCue.War or AudioCue.Peace || EraMusic.Contains(cue)) ||
                    definition.Optional && !EraMusic.Contains(cue))
                    throw new InvalidDataException("Invalid audio definition for " + cue);
                string directory = Path.Combine(AppContext.BaseDirectory, content.RootDirectory,
                    definition.Folder.Replace('/', Path.DirectorySeparatorChar));
                string[] files = (definition.Optional && !Directory.Exists(directory) ? [] :
                    Directory.GetFiles(directory, definition.IsMusic ? "*.ogg" : "*.wav"))
                    .Order(StringComparer.Ordinal).ToArray();
                if (files.Length == 0 && !definition.Optional) throw new InvalidDataException("No prepared audio in " + directory);
                if (definition.IsMusic)
                {
                    foreach (string file in files)
                        if (!songAssets.ContainsKey(file))
                            songAssets.Add(file, Song.FromUri(Path.GetFileNameWithoutExtension(file), new Uri(file)));
                    songs.Add(cue, files.Select(file => songAssets[file]).ToArray());
                }
                else
                {
                    foreach (string file in files)
                        if (!effectAssets.ContainsKey(file))
                        {
                            using var stream = File.OpenRead(file);
                            effectAssets.Add(file, SoundEffect.FromStream(stream));
                        }
                    effects.Add(cue, files.Select(file => effectAssets[file]).ToArray());
                    variations.Add(cue, 0);
                }
            }
            MediaPlayer.Volume = .35f;
            MediaPlayer.IsRepeating = false;
        }

        public void SetScene(bool inChronicle, bool atWar, int era = 0)
        {
            if (inChronicle && (uint)era >= EraMusic.Length) throw new ArgumentOutOfRangeException(nameof(era));
            AudioCue cue = !inChronicle ? AudioCue.MainMenu : atWar ? AudioCue.War : AudioCue.Peace;
            if (inChronicle)
            {
                AudioCue eraCue = EraMusic[era];
                if (songs[eraCue].Length > 0) cue = eraCue;
                else if (missingEraWarnings.Add(eraCue))
                    Console.WriteLine($"[Audio] No {eraCue} score supplied; using the Early Ancient campaign score.");
            }
            if (currentMusic == cue || currentMusic is { } old && songs[old].SequenceEqual(songs[cue])) return;
            MediaPlayer.Stop();
            currentMusic = cue;
            track = 0;
            MediaPlayer.Play(songs[cue][track]);
        }

        public void Update()
        {
            if (currentMusic is not { } cue || MediaPlayer.State != MediaState.Stopped) return;
            track = (track + 1) % songs[cue].Length;
            MediaPlayer.Play(songs[cue][track]);
        }

        public void PlayEffect(AudioCue cue)
        {
            if (!effects.TryGetValue(cue, out var clips)) throw new ArgumentException("Not an effect cue.", nameof(cue));
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (lastEffect.TryGetValue(cue, out long previous) &&
                System.Diagnostics.Stopwatch.GetElapsedTime(previous, now).TotalMilliseconds < 80) return;
            int index = variations[cue];
            if (!clips[index].Play(.65f, 0, 0)) throw new InvalidOperationException("No audio voice available for " + cue);
            variations[cue] = (index + 1) % clips.Length;
            lastEffect[cue] = now;
        }

        public void Hover(string? button)
        {
            if (button == hoveredButton) return;
            hoveredButton = button;
            if (button is not null) PlayEffect(AudioCue.Highlight);
        }

        public void Dispose()
        {
            MediaPlayer.Stop();
            foreach (var song in songAssets.Values) song.Dispose();
            foreach (var effect in effectAssets.Values) effect.Dispose();
        }
    }

    private (bool Selection, bool Help, string? Confirmation, bool Chrome)? optionalUiState;

    private void PlayOptionalUiTransition(Screen from, Screen to)
    {
        if (from != to) optionalAudio.PlayEffect(to == Screen.World ? AudioCue.Close :
            from == Screen.World ? AudioCue.Open : AudioCue.MenuChange);
    }

    private void UpdateOptionalAudio()
    {
        var state = (Selection: selectionPopup, Help: help, Confirmation: confirmation, Chrome: mapChrome);
        if (optionalUiState is { } old)
        {
            if (old.Selection != state.Selection || old.Help != state.Help || old.Confirmation != state.Confirmation)
                optionalAudio.PlayEffect(AudioCue.Open);
            if (old.Chrome != state.Chrome) optionalAudio.PlayEffect(AudioCue.Toggle);
        }
        optionalUiState = state;
        var point = UiPoint(screen == Screen.World && !selectionPopup ? hudSurface : menuSurface, mouse);
        optionalAudio.Hover(help ? null :
            buttons.FirstOrDefault(b => b.Enabled && b.Contains(point))?.Caption ??
            scrollbars.FirstOrDefault(bar => bar.Bounds.Contains(point))?.Id);
    }

    private void UpdateOptionalMusic(bool mapVisible)
    {
        if (hasCampaign && mapVisible) campaignMusicStarted = true;
        bool atWar = campaignMusicStarted && campaign.State.Nations.Any(n => n.Id != 0 &&
            Anthro.Core.Campaign.AreHostile(campaign.State, 0, n.Id) &&
            (campaign.State.Units.Any(u => u.Owner == n.Id) || campaign.State.Settlements.Any(c => c.Owner == n.Id)));
        optionalAudio.SetScene(campaignMusicStarted, atWar, campaign.State.Era);
        optionalAudio.Update();
    }
}
