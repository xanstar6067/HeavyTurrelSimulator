using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HeavyTurrelSimulator;
using HeavyTurrelSimulator.Models;
using HeavyTurrelSimulator.Services;
using HeavyTurrelSimulator.ViewModels;

namespace HeavyTurrelSimulator.SmokeTests;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var bindings = new BindingFailures();
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        PresentationTraceSources.DataBindingSource.Listeners.Add(bindings);
        var store = new MemorySaveService();
        var sound = new RecordingSound();
        var session = new GameSessionViewModel(new BallisticsService(), sound, store);
        MainWindow? window = null;
        try
        {
            window = new MainWindow
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000
            };
            ((GameSessionViewModel)window.DataContext).StopSimulation();
            window.DataContext = session;
            window.Show();
            Pump();
            var output = Path.GetFullPath(args.FirstOrDefault() ?? "output/native-checks");
            Directory.CreateDirectory(output);
            Check(session.Scene.Markers.All(m => session.Briefing.IsTarget(m.Id)) && session.Briefing.Reports.Count == 0, "New sheet has no visible unit marks");
            Capture(window, Path.Combine(output, "01-empty-table.png"));

            Check(sound.IsEnabled, "Interior audio starts with the session");
            Receive(session);
            var printer = (Controls.Teleprinter)window.FindName("Printer");
            WaitUntil(() => printer.PrintedCharacters >= 99, "Print head advances");
            Check(printer.IsPrinting, "Incoming order prints progressively");
            Capture(window, Path.Combine(output, "07-printing.png"));
            Check(sound.Cues.Count(c => c == SoundCue.TeleprinterStrike) > 50 &&
                sound.Cues.Count(c => c == SoundCue.CarriageReturn) >= 2, "Printing plays strikes and carriage returns");
            sound.Cues.Clear();
            ((System.Windows.Controls.Button)printer.FindName("Receive")).RaiseEvent(
                new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Pump();
            Check(sound.Cues.Count == 0, "Skipping does not play the remaining characters");
            Check(!printer.IsPrinting && session.Briefing.Reports.Count == 1, "Fast finish does not receive another report");
            Check(session.Scene.Markers.Count == 4, "First report places the gun and observer");
            Check(session.Briefing.Reports[0].Text.Contains("НП-1 «Сосна» — H7"), "HQ gives observer coordinates");
            Receive(session);
            Check(session.Scene.Markers.All(marker => marker.Type != MarkerType.Enemy || session.Briefing.IsTarget(marker.Id)), "Approximate report does not invent an exact enemy marker");
            Receive(session);
            Check(session.Scene.Markers.Count(marker => marker.Type == MarkerType.Enemy) == 2, "Reports do not duplicate static targets");
            Capture(window, Path.Combine(output, "02-confirmed-contacts.png"));
            var countBeforeSelection = session.Scene.Markers.Count;
            session.Briefing.SelectedReport = session.Briefing.Reports[0];
            Pump();
            Check(session.Briefing.Reports.Count == 3 && session.Scene.Markers.Count == countBeforeSelection,
                "Selecting an old source does not roll back the map");

            var gun = session.Scene.Markers.Single(marker => marker.Type == MarkerType.OwnGun);
            var target = session.Scene.Markers.First(marker => marker.Type == MarkerType.Enemy);
            var secondTarget = session.Scene.Markers.Last(marker => marker.Type == MarkerType.Enemy);
            session.AddMarker(target.Position);
            Check(sound.Cues.Last() == SoundCue.MarkerPlaced, "Marker has a short pencil stroke");
            var annotation = session.Scene.Markers.Last();
            session.AddConstruction(ConstructionType.FiringLine, gun.Position, target.Position);
            Check(sound.Cues.Last() == SoundCue.LineDrawn, "Firing line uses the pencil");
            var input = (System.Windows.Controls.TextBox)window.FindName("RangeInput");
            var measured = session.CalculationDistanceKm;
            void EditRange(string? text)
            {
                input.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, input)
                    { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
                if (text != null) input.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, text);
                input.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, input, null)
                    { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            }
            Check(sound.Cues.Contains(SoundCue.RangeDrums), "Plotting a firing line turns the drums");
            sound.Cues.Clear();
            EditRange(null);
            Check(session.CalculationDistanceKm == measured, "Viewing the counter preserves unrounded distance");
            EditRange("7,25");
            Check(session.CalculationDistanceKm == 7.25, "Counter accepts a decimal comma");
            EditRange("8.50");
            Check(session.CalculationDistanceKm == 8.5, "Counter accepts a decimal point");
            EditRange("oops");
            Check(session.CalculationDistanceKm == 8.5 && input.Text == "08,50", "Invalid input restores the reading");
            session.CalculationDistanceKm = 8.501;
            Check(sound.Cues.SequenceEqual(new[] { SoundCue.RangeDrums, SoundCue.RangeDrums }),
                "Only changes to displayed digits play the drum sound");
            session.CalculationDistanceKm = measured;
            var station = session.Weapons[0];
            sound.Cues.Clear();
            station.IsStar = true;
            station.IsStar = true;
            station.IsStar = false;
            station.LoadShellCommand.Execute(null);
            station.IsStar = true;
            Check(sound.Cues.SequenceEqual(new[] { SoundCue.SelectStar, SoundCue.SelectHighExplosive, SoundCue.PanelButton, SoundCue.LoadShell }),
                "Selector clicks once per actual change and locks while loading");
            WaitUntil(() => station.State.Phase == WeaponPhase.ShellLoaded, "Shell loading");
            var charges = session.RecommendedCharges;
            for (var index = 0; index < charges; index++)
            {
                station.AddPropellantCommand.Execute(null);
                var expected = index + 1;
                WaitUntil(() => station.State.Phase == WeaponPhase.Charged && station.State.PropellantCharges == expected, "Propellant loading");
            }
            Check(sound.Cues.Count(c => c == SoundCue.LoadPropellant) == charges, "Each block has a loading sound");
            station.AimCommand.Execute(null);
            Check(sound.Cues.Last() == SoundCue.Traverse, "Drive starts with the aiming motion");
            WaitUntil(() => station.State.Phase == WeaponPhase.Laid, "Turret aiming");
            Check(sound.Cues.Last() == SoundCue.TraverseStop, "Brake engages when aiming ends");
            session.Weapons[1].IsStar = true;
            Capture(window, Path.Combine(output, "06-ready-to-fire.png"));
            station.FireCommand.Execute(null);
            Check(sound.Cues.Count(c => c == SoundCue.PanelButton) == charges + 3,
                "Loading, charging, aiming and firing each click once");
            Check(sound.Cues.Last() == SoundCue.Fire, "Cannon sounds at launch");
            station.FireCommand.Execute(null);
            Check(sound.Cues.Count(c => c == SoundCue.Fire) == 1, "An empty gun cannot sound a second shot");
            Check(session.Scene.Projectiles.Count == 1, "Original fire command launches a projectile");
            WaitUntil(() => target.IsDestroyed, "HE impact on a reported target");
            Check(session.Scene.Impacts.Single().Marks.Single().Type == MarkerType.EnemyDeath && station.State.Phase == WeaponPhase.Empty,
                "Existing HE damage and weapon reset still work");

            WaitUntil(() => sound.Impacts.Count == 1, "HE sound arrives after impact");
            var blast = sound.Impacts.Single();
            Check(blast.Shell == ShellType.HE && Math.Abs(blast.DistanceKm - measured) < 0.001,
                "Blast uses distance from the gun to the impact");
            Check(!annotation.IsDestroyed, "Pencil notes are not targets");
            Receive(session);
            Receive(session);
            Check(session.Briefing.IsStale(session.Scene.Markers.Single(m => m.Type == MarkerType.Observer)), "Lost radio contact changes the presentation of old observations");
            Check(session.Briefing.Reports.SelectMany(report => report.Sketches).Any(sketch => sketch.Kind == ReportSketchKind.Ravine),
                "Known terrain survives lost contact");
            Capture(window, Path.Combine(output, "03-lost-contact.png"));
            Receive(session);
            Check(target.IsDestroyed && !secondTarget.IsDestroyed, "Later reports neither revive killed targets nor refresh unobserved ones");
            Check(!session.Briefing.ReceiveNextReportCommand.CanExecute(null), "End of briefing disables the receive action");

            session.Briefing.SelectedReport = session.Briefing.Reports[0];
            session.SaveAsync(false).GetAwaiter().GetResult();
            var snapshot = store.Snapshot!;
            store.Snapshot = JsonSerializer.Deserialize<SaveGameSnapshot>(JsonSerializer.Serialize(snapshot));
            Check(snapshot.ReceivedReportCount == 6 && snapshot.SelectedReportNumber == 1, "Save includes briefing progress and selection");
            session.CalculationDistanceKm = 0;
            sound.Cues.Clear();
            session.Briefing.Restore(0, 0);
            session.Scene.Markers.Clear();
            session.LoadAsync().GetAwaiter().GetResult();
            Check(!printer.IsPrinting, "Loading a journal does not replay the printer");
            Check(session.Scene.Impacts.Single().Position == target.Position, "Print survives JSON round trip");
            Check(session.Briefing.Reports.Count == 6 && session.Briefing.SelectedReport?.Number == 1, "Loading restores the full journal and its selected source");
            Check(session.Scene.Markers.Count == snapshot.Markers.Count && session.Scene.Markers.Any(marker => marker.IsDestroyed),
                "Loading preserves combat state without duplicate report markers");
            var next = (System.Windows.Controls.Button)printer.FindName("Next");
            next.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(session.Briefing.SelectedReport?.Number == 2 && !printer.IsPrinting, "Tape navigation selects an archived report");
            Check(sound.Cues.Count == 0, "Restoring and browsing the tape are silent");
            session.Briefing.SelectedReport = session.Briefing.Reports[^1];
            session.ClearConstructionsCommand.Execute(null);
            Check(session.Scene.Constructions.Count == 0 && session.Briefing.Reports.Count == 6, "Clearing measurements preserves radio annotations");
            Capture(window, Path.Combine(output, "04-completed-journal.png"));

            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            Pump();
            var map = (FrameworkElement)window.FindName("TacticalMap");
            Check(map.ActualWidth > 500 && map.ActualHeight > 180, "Tablet remains usable at the minimum window size");
            Capture(window, Path.Combine(output, "05-minimum-window.png"));

            var legacy = JsonSerializer.Deserialize<SaveGameSnapshot>("{\"FormatVersion\":1,\"Markers\":[],\"Weapons\":[]}")!;
            Check(legacy.ReceivedReportCount == 0, "Old version-1 JSON defaults to an empty journal");
            store.Snapshot = legacy;
            session.LoadAsync().GetAwaiter().GetResult();
            Check(!session.Briefing.HasReports && session.Scene.Markers.All(m => session.Briefing.IsTarget(m.Id)), "Loading legacy state clears later briefing data");
            Pump();
            sound.Cues.Clear();
            for (int i = 0; i < 3; i++)
                map.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 120)
                    { RoutedEvent = Mouse.MouseWheelEvent });
            Check(sound.Cues.SequenceEqual(new[] { SoundCue.PaperMoved }), "One rustle for a burst of zoom events");
            void MapClick(MouseButton button) =>
                map.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button)
                    { RoutedEvent = Mouse.MouseDownEvent });
            sound.Cues.Clear();
            session.SelectToolCommand.Execute("ReferenceLine");
            MapClick(MouseButton.Left);
            MapClick(MouseButton.Right);
            Check(sound.Cues.SequenceEqual(new[] { SoundCue.PencilTouch }), "Cancelled draft only touches the paper");
            session.AddConstruction(ConstructionType.ReferenceLine, new Point(), new Point(50, 0));
            Check(sound.Cues.Last() == SoundCue.LineDrawn, "Azimuth uses the pencil");
            sound.Cues.Clear();
            session.SelectToolCommand.Execute("Radius");
            MapClick(MouseButton.Left);
            session.AddConstruction(ConstructionType.Radius, new Point(), new Point(50, 0));
            Check(sound.Cues.SequenceEqual(new[] { SoundCue.CompassPin, SoundCue.CircleDrawn }),
                "Compass plants the pin before sweeping the circle");
            sound.Impacts.Clear();
            void Launch(ShellType shell, double km)
            {
                session.Scene.Projectiles.Add(new ProjectileState
                {
                    Id = Guid.NewGuid(), WeaponIndex = 0, Shell = shell, Start = new Point(),
                    Target = new Point(km * session.MapSettings.MajorCellWorldSize, 0),
                    FlightDurationSeconds = 0.01
                });
            }

            Launch(ShellType.HE, 6);
            Launch(ShellType.STAR, 2);
            WaitUntil(() => session.Scene.Projectiles.Count == 0, "Both impacts resolved");
            Check(sound.Impacts.Count == 0, "Photos appear before delayed sound");
            WaitUntil(() => sound.Impacts.Count == 2, "Overlapping impacts arrive");
            var near = sound.Impacts[0];
            var mid = sound.Impacts[1];
            var far = new ImpactSound(ShellType.HE, 15);
            Check(near.AssetName == "star-impact.wav" && mid.AssetName == "he-impact-mid.wav" &&
                far.AssetName == "he-impact-far.wav" && near.Volume > mid.Volume && mid.Volume > far.Volume &&
                near.DelayMilliseconds < mid.DelayMilliseconds && mid.DelayMilliseconds < far.DelayMilliseconds,
                "Closer star arrives first and distant bursts are quieter and filtered");

            Launch(ShellType.HE, 1);
            WaitUntil(() => session.Scene.Projectiles.Count == 0, "Impact before mute");
            session.SoundEnabled = false;
            Check(!sound.IsEnabled, "Mute disables ambience and effects together");
            session.SoundEnabled = true;
            Check(sound.IsEnabled, "Unmute restores ambience");
            Launch(ShellType.STAR, 3);
            WaitUntil(() => sound.Impacts.Count >= 3, "Sound after unmute");
            Check(sound.Impacts[2].Shell == ShellType.STAR, "Mute discards pending bursts");
            Check(bindings.Failures.Count == 0, "Native UI has no WPF binding errors");
            session.StopSimulation();
            Check(!sound.IsEnabled, "Ending the session stops background audio");
            Console.WriteLine($"PASS — native UI, report history, HE firing and saves. Screenshots: {output}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            foreach (var error in bindings.Failures) Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            session.StopSimulation();
            window?.Close();
            application.Shutdown();
        }
    }

    private static void Receive(GameSessionViewModel session)
    {
        session.Briefing.ReceiveNextReportCommand.Execute(null);
        Pump();
    }

    private static void Capture(MainWindow window, string path)
    {
        window.UpdateLayout();
        Pump();
        var visual = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth), (int)Math.Ceiling(visual.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void WaitUntil(Func<bool> condition, string operation)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(10)) throw new InvalidOperationException($"Timed out: {operation}");
            Pump();
            Thread.Sleep(10);
        }
        Pump();
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
        Console.WriteLine($"OK — {message}");
    }

    private sealed class MemorySaveService : IGameSaveService
    {
        public SaveGameSnapshot? Snapshot { get; set; }
        public string SavePath => "in-memory";
        public bool HasSave => Snapshot is not null;
        public Task SaveAsync(SaveGameSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            Snapshot = snapshot;
            return Task.CompletedTask;
        }
        public Task<SaveGameSnapshot?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Snapshot);
    }

    private sealed class RecordingSound : ISoundService
    {
        public bool IsEnabled { get; set; }
        public List<ImpactSound> Impacts { get; } = [];
        public void PlayImpact(ImpactSound impact) => Impacts.Add(impact);
        public List<SoundCue> Cues { get; } = [];
        public void Play(SoundCue cue) => Cues.Add(cue);
    }

    private sealed class BindingFailures : TraceListener
    {
        public List<string> Failures { get; } = [];
        public override void Write(string? message) { }
        public override void WriteLine(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message)) Failures.Add(message);
        }
    }
}
