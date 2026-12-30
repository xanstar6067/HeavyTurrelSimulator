using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;

namespace HeavyTurrelSimulator.Services;

public enum SoundCue
{
    MarkerPlaced,
    ConstructionPlaced,
    LoadShell,
    LoadPropellant,
    Traverse,
    TraverseStop,
    Fire,
    HighExplosiveImpact,
    StarImpact,
    Error,
    TeleprinterStrike,
    CarriageReturn,
    SelectStar,
    SelectHighExplosive,
    PanelButton,
    RangeDrums
}

public interface ISoundService
{
    bool IsEnabled { get; set; }
    void Play(SoundCue cue);
}

/// <summary>
/// Central sound gateway. Drop matching WAV/MP3 files into Assets/Sounds to replace
/// the development fallbacks without touching gameplay code.
/// </summary>
public sealed class WpfSoundService : ISoundService
{
    private readonly Dictionary<SoundCue, string> _assetNames = new()
    {
        [SoundCue.MarkerPlaced] = "marker.wav",
        [SoundCue.ConstructionPlaced] = "construction.wav",
        [SoundCue.LoadShell] = "shell-load.wav",
        [SoundCue.LoadPropellant] = "propellant-load.wav",
        [SoundCue.Fire] = "cannon-fire.wav",
        [SoundCue.HighExplosiveImpact] = "he-impact.wav",
        [SoundCue.StarImpact] = "star-impact.wav",
        [SoundCue.Error] = "error.wav"
    };

    private readonly List<MediaPlayer> _activePlayers = [];

    // A letter arrives every 34 ms. Keep both hammers open so their tails can overlap.
    private readonly MediaPlayer?[] _strikes =
        [OpenClip("teleprinter-strike-a.wav"), OpenClip("teleprinter-strike-b.wav")];
    private readonly Dictionary<SoundCue, MediaPlayer?> _mechanisms = new()
    {
        [SoundCue.CarriageReturn] = OpenClip("teleprinter-return.wav"),
        [SoundCue.SelectStar] = OpenClip("panel-toggle-on.wav"),
        [SoundCue.SelectHighExplosive] = OpenClip("panel-toggle-off.wav"),
        [SoundCue.PanelButton] = OpenClip("panel-button.wav"),
        [SoundCue.RangeDrums] = OpenClip("panel-drums.wav"),
        [SoundCue.Traverse] = OpenClip("turret-traverse.wav"),
        [SoundCue.TraverseStop] = OpenClip("turret-brake.wav")
    };
    private int _nextStrike;

    public bool IsEnabled
    {
        get;
        set
        {
            field = value;
            if (value) return;
            foreach (var player in _mechanisms.Values) player?.Stop();
            foreach (var player in _strikes) player?.Stop();
            foreach (var player in _activePlayers.ToArray()) DisposePlayer(player);
        }
    } = true;

    private static MediaPlayer? OpenClip(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", name);
        if (!File.Exists(path)) return null;
        var player = new MediaPlayer();
        player.Open(new Uri(path));
        return player;
    }

    public void Play(SoundCue cue)
    {
        if (!IsEnabled)
        {
            return;
        }

        if (cue == SoundCue.TeleprinterStrike)
        {
            Restart(_strikes[_nextStrike]);
            _nextStrike = 1 - _nextStrike;
            return;
        }

        if (_mechanisms.TryGetValue(cue, out var player))
        {
            if (cue == SoundCue.TraverseStop) _mechanisms[SoundCue.Traverse]?.Stop();
            Restart(player);
            return;
        }

        var filePath = GetAssetPath(cue);
        if (filePath is not null)
        {
            PlayMedia(filePath);
            return;
        }

        // Avoid a second Windows chime over the physical button if no action asset exists.
        if (cue is SoundCue.LoadShell or SoundCue.LoadPropellant or SoundCue.Fire)
            return;

        // Audible placeholders make the integration testable before final assets arrive.
        _ = Task.Run(() =>
        {
            if (cue == SoundCue.Error)
            {
                SystemSounds.Hand.Play();
            }
            else if (cue == SoundCue.HighExplosiveImpact)
            {
                SystemSounds.Exclamation.Play();
            }
            else
            {
                SystemSounds.Asterisk.Play();
            }
        });
    }

    private static void Restart(MediaPlayer? player)
    {
        if (player == null) return;
        player.Position = TimeSpan.Zero;
        player.Play();
    }

    private string? GetAssetPath(SoundCue cue)
    {
        if (!_assetNames.TryGetValue(cue, out var assetName))
        {
            return null;
        }

        var baseDirectory = AppContext.BaseDirectory;
        var path = Path.Combine(baseDirectory, "Assets", "Sounds", assetName);
        return File.Exists(path) ? path : null;
    }

    private void PlayMedia(string filePath)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var player = new MediaPlayer();
            _activePlayers.Add(player);
            player.MediaEnded += (_, _) => DisposePlayer(player);
            player.MediaFailed += (_, _) => DisposePlayer(player);
            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Play();
        });
    }

    private void DisposePlayer(MediaPlayer player)
    {
        player.Close();
        _activePlayers.Remove(player);
    }
}
