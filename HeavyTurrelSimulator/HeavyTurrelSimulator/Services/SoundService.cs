using HeavyTurrelSimulator.Models;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace HeavyTurrelSimulator.Services;

public enum SoundCue
{
    MarkerPlaced,
    PencilTouch,
    LineDrawn,
    CompassPin,
    CircleDrawn,
    PaperMoved,
    LoadShell,
    LoadPropellant,
    Traverse,
    TraverseStop,
    Fire,
    Error,
    TeleprinterStrike,
    CarriageReturn,
    SelectStar,
    SelectHighExplosive,
    PanelButton,
    RangeDrums
}

public readonly record struct ImpactSound(ShellType Shell, double DistanceKm)
{
    // Compress propagation time to match the game's short projectile flights.
    public long DelayMilliseconds => (long)Math.Round(130 * DistanceKm);
    public double Volume => 0.6 / (1 + DistanceKm / 12);
    public string AssetName
    {
        get
        {
            var name = Shell == ShellType.HE ? "he-impact" : "star-impact";
            var band = DistanceKm switch { < 5 => "", < 12 => "-mid", _ => "-far" };
            return name + band + ".wav";
        }
    }
}

public interface ISoundService
{
    bool IsEnabled { get; set; }
    void Play(SoundCue cue);
    void PlayImpact(ImpactSound impact);
}

/// <summary>
/// Central sound gateway. Drop matching WAV/MP3 files into Assets/Sounds to replace
/// the development fallbacks without touching gameplay code.
/// </summary>
public sealed class WpfSoundService : ISoundService
{
    private readonly Dictionary<SoundCue, string> _assetNames = new()
    {
        [SoundCue.LoadShell] = "shell-load.wav",
        [SoundCue.LoadPropellant] = "propellant-load.wav",
        [SoundCue.Fire] = "cannon-fire.wav",
        [SoundCue.Error] = "error.wav"
    };

    private readonly List<MediaPlayer> _activePlayers = [];

    // A letter arrives every 34 ms. Keep both hammers open so their tails can overlap.
    private readonly MediaPlayer?[] _strikes =
        [OpenClip("teleprinter-strike-a.wav"), OpenClip("teleprinter-strike-b.wav")];
    private readonly MediaPlayer?[] _paper = [OpenClip("map-paper-a.wav"), OpenClip("map-paper-b.wav")];
    private int _nextPaper;
    private readonly Dictionary<SoundCue, MediaPlayer?> _mechanisms = new()
    {
        [SoundCue.MarkerPlaced] = OpenClip("map-mark.wav"),
        [SoundCue.PencilTouch] = OpenClip("map-pencil.wav"),
        [SoundCue.LineDrawn] = OpenClip("map-line.wav"),
        [SoundCue.CompassPin] = OpenClip("map-pin.wav"),
        [SoundCue.CircleDrawn] = OpenClip("map-circle.wav"),
        [SoundCue.CarriageReturn] = OpenClip("teleprinter-return.wav"),
        [SoundCue.SelectStar] = OpenClip("panel-toggle-on.wav"),
        [SoundCue.SelectHighExplosive] = OpenClip("panel-toggle-off.wav"),
        [SoundCue.PanelButton] = OpenClip("panel-button.wav"),
        [SoundCue.RangeDrums] = OpenClip("panel-drums.wav"),
        [SoundCue.Traverse] = OpenClip("turret-traverse.wav"),
        [SoundCue.TraverseStop] = OpenClip("turret-brake.wav")
    };
    private int _nextStrike;
    private readonly InteriorAmbience _interior = new();

    public bool IsEnabled
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (value)
            {
                _interior.Start();
                return;
            }
            _interior.Stop();
            foreach (var player in _mechanisms.Values) player?.Stop();
            foreach (var player in _strikes) player?.Stop();
            foreach (var player in _paper) player?.Stop();
            foreach (var player in _activePlayers.ToArray()) DisposePlayer(player);
        }
    }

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

        if (cue == SoundCue.PaperMoved)
        {
            Restart(_paper[_nextPaper]);
            _nextPaper = 1 - _nextPaper;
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

        if (cue == SoundCue.Error) _ = Task.Run(SystemSounds.Hand.Play);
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

    public void PlayImpact(ImpactSound impact)
    {
        if (!IsEnabled) return;
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", impact.AssetName);
        if (File.Exists(path)) PlayMedia(path, impact.Volume);
    }

    private void PlayMedia(string filePath, double volume = 0.5)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var player = new MediaPlayer { Volume = volume };
            _activePlayers.Add(player);
            player.MediaEnded += (_, _) => DisposePlayer(player);
            player.MediaFailed += (_, _) => DisposePlayer(player);
            player.Open(new Uri(filePath, UriKind.Absolute));
            player.Play();
        });
    }

    private sealed class InteriorAmbience
    {
        private readonly OverlappingLoop _engine = new("nest-engine.wav");
        private readonly OverlappingLoop _vent = new("nest-vent.wav");
        private readonly MediaPlayer?[] _hull = [OpenClip("nest-hull-a.wav"), OpenClip("nest-hull-b.wav")];
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
        private long _nextCreak;

        public InteriorAmbience() => _timer.Tick += Update;

        public void Start()
        {
            _engine.Start();
            _vent.Start();
            _nextCreak = Environment.TickCount64 + Random.Shared.Next(6000, 13000);
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
            _engine.Stop();
            _vent.Stop();
            foreach (var player in _hull) player?.Stop();
        }

        private void Update(object? sender, EventArgs args)
        {
            _engine.Update();
            _vent.Update();
            var now = Environment.TickCount64;
            if (now < _nextCreak) return;
            _nextCreak = now + Random.Shared.Next(14000, 33000);
            var creak = _hull[Random.Shared.Next(_hull.Length)];
            if (creak == null) return;
            creak.Balance = Random.Shared.NextDouble() - 0.5;
            creak.Volume = 0.35 + Random.Shared.NextDouble() * 0.15;
            Restart(creak);
        }
    }

    // Both ends of the WAV have 1.5 s equal-power fades. Start the next copy
    // during the outgoing fade so a seek at MediaEnded cannot leave a gap.
    private sealed class OverlappingLoop(string file)
    {
        private MediaPlayer? _current = OpenClip(file);
        private MediaPlayer? _next = OpenClip(file);

        public void Start() => Restart(_current);

        public void Update()
        {
            if (_current == null || !_current.NaturalDuration.HasTimeSpan) return;
            var duration = _current.NaturalDuration.TimeSpan;
            if (duration <= TimeSpan.FromSeconds(3) ||
                duration - _current.Position > TimeSpan.FromSeconds(1.5)) return;
            (_current, _next) = (_next, _current);
            Start();
        }

        public void Stop()
        {
            _current?.Stop();
            _next?.Stop();
        }
    }

    private void DisposePlayer(MediaPlayer player)
    {
        player.Close();
        _activePlayers.Remove(player);
    }
}
