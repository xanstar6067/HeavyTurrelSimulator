using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HeavyTurrelSimulator.Infrastructure;
using HeavyTurrelSimulator.Models;
using HeavyTurrelSimulator.Services;

namespace HeavyTurrelSimulator.ViewModels;

public sealed record MarkerOption(MarkerType Value, string Label);

public sealed class GameSessionViewModel : ObservableObject
{
    private readonly IBallisticsService _ballistics;
    private readonly ISoundService _sound;
    private readonly PriorityQueue<ImpactSound, long> _pendingImpacts = new();
    private readonly IGameSaveService _saveService;
    private readonly DispatcherTimer _simulationTimer;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private DateTime _lastSimulationTick = DateTime.UtcNow;
    private MapTool _selectedTool = MapTool.FiringLine;
    private MarkerOption _selectedMarkerOption;
    private MapConstruction? _firingSolution;
    private double _calculationDistanceKm;
    private double _turretAzimuth;
    private string _statusMessage = "Планшет подготовлен. Примите первое донесение в журнале справа.";
    private bool _soundEnabled = true;

    public GameSessionViewModel(
        IBallisticsService ballistics,
        ISoundService sound,
        IGameSaveService saveService)
    {
        _ballistics = ballistics;
        _sound = sound;
        _saveService = saveService;

        MarkerOptions =
        [
            new(MarkerType.OwnGun, MarkerType.OwnGun.ToDisplayName()),
            new(MarkerType.Observer, MarkerType.Observer.ToDisplayName()),
            new(MarkerType.Enemy, MarkerType.Enemy.ToDisplayName()),
            new(MarkerType.Evacuation, MarkerType.Evacuation.ToDisplayName()),
            new(MarkerType.Friendly, MarkerType.Friendly.ToDisplayName()),
            new(MarkerType.FriendlyDeath, MarkerType.FriendlyDeath.ToDisplayName()),
            new(MarkerType.EnemyDeath, MarkerType.EnemyDeath.ToDisplayName())
        ];
        _selectedMarkerOption = MarkerOptions[2];

        Weapons =
        [
            new WeaponStationViewModel(0, "ОРУДИЕ 1", this),
            new WeaponStationViewModel(1, "ОРУДИЕ 2", this)
        ];

        SelectToolCommand = new RelayCommand(SelectTool);
        ClearConstructionsCommand = new RelayCommand(_ => ClearConstructions());
        QuickSaveCommand = new AsyncRelayCommand(_ => SaveAsync(false));
        QuickLoadCommand = new AsyncRelayCommand(_ => LoadAsync());

        Briefing = new BattleBriefingViewModel(MapSettings, sound);
        Briefing.PresentationChanged += (_, _) => SceneChanged?.Invoke(this, EventArgs.Empty);
        Briefing.ReportReceived += ReceiveReport;
        EnsureTargets();

        _simulationTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _simulationTimer.Tick += OnSimulationTick;
        _sound.IsEnabled = SoundEnabled;
        _simulationTimer.Start();
    }

    public event EventHandler? SceneChanged;

    public MapSettings MapSettings { get; } = new();
    public GameScene Scene { get; } = new();
    public BattleBriefingViewModel Briefing { get; }
    public ObservableCollection<WeaponStationViewModel> Weapons { get; }
    public IReadOnlyList<MarkerOption> MarkerOptions { get; }

    public ICommand SelectToolCommand { get; }
    public ICommand ClearConstructionsCommand { get; }
    public ICommand QuickSaveCommand { get; }
    public ICommand QuickLoadCommand { get; }

    public MapTool SelectedTool
    {
        get => _selectedTool;
        set
        {
            if (SetProperty(ref _selectedTool, value))
            {
                OnPropertyChanged(nameof(SelectedToolLabel));
                SceneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string SelectedToolLabel => SelectedTool switch
    {
        MapTool.PlaceMarker => $"Размещение: {SelectedMarkerOption.Label}",
        MapTool.FiringLine => "Красная линейка — огневое решение",
        MapTool.ReferenceLine => "Азимут от начальной точки",
        MapTool.Radius => "Циркуль — радиус от начальной точки",
        _ => SelectedTool.ToString()
    };

    public MarkerOption SelectedMarkerOption
    {
        get => _selectedMarkerOption;
        set
        {
            if (SetProperty(ref _selectedMarkerOption, value))
            {
                OnPropertyChanged(nameof(SelectedToolLabel));
            }
        }
    }

    public double CalculationDistanceKm
    {
        get => _calculationDistanceKm;
        set => SetDistance(value, playSound: true);
    }

    private void SetDistance(double value, bool playSound)
    {
        var previous = _calculationDistanceKm;
        if (!SetProperty(ref _calculationDistanceKm, Math.Max(0, value), nameof(CalculationDistanceKm))) return;

        if (playSound && previous.ToString("00.00", CultureInfo.InvariantCulture) !=
            _calculationDistanceKm.ToString("00.00", CultureInfo.InvariantCulture))
            _sound.Play(SoundCue.RangeDrums);

        OnPropertyChanged(nameof(RecommendedCharges));
        OnPropertyChanged(nameof(CalculationSummary));
        foreach (var weapon in Weapons) weapon.RefreshCalculation();
    }

    public int RecommendedCharges => _ballistics.GetRecommendedCharges(CalculationDistanceKm);

    public string CalculationSummary => CalculationDistanceKm <= 0
        ? "Нет дистанции"
        : $"{CalculationDistanceKm:0.00} км · рекомендуемый заряд: {RecommendedCharges}";

    public double TurretAzimuth
    {
        get => _turretAzimuth;
        private set
        {
            if (SetProperty(ref _turretAzimuth, NormalizeAngle(value)))
            {
                OnPropertyChanged(nameof(TurretAzimuthLabel));
            }
        }
    }

    public string TurretAzimuthLabel => $"АЗИМУТ БАШНИ {TurretAzimuth:000.0}°";

    public string FiringSolutionLabel
    {
        get
        {
            if (_firingSolution is null)
            {
                return "ОГНЕВОЕ РЕШЕНИЕ НЕ ЗАДАНО";
            }

            return $"КРАСНАЯ ЛИНИЯ  {GetAzimuth(_firingSolution.Start, _firingSolution.End):000.0}°  /  {GetDistanceKm(_firingSolution.Start, _firingSolution.End):0.00} км";
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool SoundEnabled
    {
        get => _soundEnabled;
        set
        {
            if (SetProperty(ref _soundEnabled, value))
            {
                _sound.IsEnabled = value;
                if (!value) _pendingImpacts.Clear();
            }
        }
    }

    internal void RustleMap() => _sound.Play(SoundCue.PaperMoved);

    internal void TouchMapTool() =>
        _sound.Play(SelectedTool == MapTool.Radius ? SoundCue.CompassPin : SoundCue.PencilTouch);

    public void AddMarker(Point worldPosition)
    {
        var type = SelectedMarkerOption.Value;
        if (type == MarkerType.OwnGun)
        {
            var existing = Scene.Markers.FirstOrDefault(marker => marker.Type == MarkerType.OwnGun);
            if (existing is not null)
            {
                existing.Position = worldPosition;
                StatusMessage = "Маркер артмашины перемещён (он может быть только один)";
                _sound.Play(SoundCue.MarkerPlaced);
                NotifySceneChangedAndAutosave();
                return;
            }
        }

        var numbered = type is MarkerType.Observer or MarkerType.Enemy or MarkerType.Evacuation;
        var number = numbered ? GetAvailableNumber(type) : 0;
        if (numbered && number == 0)
        {
            StatusMessage = $"Для типа «{type.ToDisplayName()}» уже заняты номера 1–10";
            _sound.Play(SoundCue.Error);
            return;
        }

        Scene.Markers.Add(new MapMarker
        {
            Id = Guid.NewGuid(),
            Type = type,
            Number = number,
            Position = worldPosition
        });
        StatusMessage = $"Размещён маркер «{type.ToDisplayName()}»{(number > 0 ? $" №{number}" : string.Empty)}";
        _sound.Play(SoundCue.MarkerPlaced);
        NotifySceneChangedAndAutosave();
    }

    public void AddConstruction(ConstructionType type, Point start, Point end)
    {
        if ((end - start).Length < 2)
        {
            StatusMessage = "Построение слишком короткое";
            _sound.Play(SoundCue.Error);
            return;
        }

        var construction = new MapConstruction(Guid.NewGuid(), type, start, end);
        Scene.Constructions.Add(construction);
        if (type == ConstructionType.FiringLine)
        {
            _firingSolution = construction;
            CalculationDistanceKm = GetDistanceKm(start, end);
            OnPropertyChanged(nameof(FiringSolutionLabel));
            StatusMessage = "Огневое решение принято. Теперь зарядите одно из орудий";
        }
        else
        {
            StatusMessage = type == ConstructionType.Radius
                ? "Радиус добавлен; точки пересечений рассчитаны на карте"
                : "Вспомогательная линия добавлена";
        }

        _sound.Play(type == ConstructionType.Radius ? SoundCue.CircleDrawn : SoundCue.LineDrawn);
        NotifySceneChangedAndAutosave();
    }

    public double GetDistanceKm(Point start, Point end) =>
        (end - start).Length * MapSettings.KilometresPerWorldUnit;

    public static double GetAzimuth(Point start, Point end)
    {
        var delta = end - start;
        return NormalizeAngle(Math.Atan2(delta.X, -delta.Y) * 180.0 / Math.PI);
    }

    internal BallisticCalculation GetCalculation(int charges) =>
        _ballistics.CalculateElevation(CalculationDistanceKm, charges);

    internal void PlaySelector(bool star) =>
        _sound.Play(star ? SoundCue.SelectStar : SoundCue.SelectHighExplosive);

    internal async Task LoadShellAsync(WeaponStationViewModel station)
    {
        _sound.Play(SoundCue.PanelButton);
        if (station.State.Phase != WeaponPhase.Empty)
        {
            ReportWeaponError(station, "Ствол уже заряжен — разрядка до выстрела невозможна");
            return;
        }

        station.State.Phase = WeaponPhase.LoadingShell;
        station.State.Status = $"Заряжаем {station.SelectedShell}…";
        _sound.Play(SoundCue.LoadShell);
        await Task.Delay(650);
        station.State.LoadedShell = station.SelectedShell;
        station.State.Phase = WeaponPhase.ShellLoaded;
        station.State.Status = $"{station.SelectedShell} в стволе · добавьте порох";
        station.RefreshCalculation();
        _ = SaveAsync(true);
    }

    internal async Task AddPropellantAsync(WeaponStationViewModel station)
    {
        _sound.Play(SoundCue.PanelButton);
        if (station.State.LoadedShell is null)
        {
            ReportWeaponError(station, "Сначала заряжается снаряд");
            return;
        }

        if (station.State.Phase is WeaponPhase.Aiming or WeaponPhase.Laid)
        {
            ReportWeaponError(station, "Наведение началось — заряд уже зафиксирован");
            return;
        }

        if (station.State.PropellantCharges >= BallisticsService.MaximumCharges)
        {
            ReportWeaponError(station, "Достигнут максимум: 6 брикетов");
            return;
        }

        station.State.Phase = WeaponPhase.LoadingPropellant;
        station.State.Status = "Добавляем пороховой брикет…";
        _sound.Play(SoundCue.LoadPropellant);
        await Task.Delay(350);
        station.State.PropellantCharges++;
        station.State.Phase = WeaponPhase.Charged;
        station.State.Status = $"Заряд: {station.State.PropellantCharges}/6 брикетов";
        station.RefreshCalculation();
        _ = SaveAsync(true);
    }

    internal async Task AimAsync(WeaponStationViewModel station)
    {
        _sound.Play(SoundCue.PanelButton);
        if (_firingSolution is null)
        {
            ReportWeaponError(station, "Сначала постройте красную огневую линию");
            return;
        }

        if (station.State.LoadedShell is null || station.State.PropellantCharges == 0)
        {
            ReportWeaponError(station, "Нужны снаряд и хотя бы один брикет");
            return;
        }

        if (station.State.Phase == WeaponPhase.Laid)
        {
            ReportWeaponError(station, "Орудие уже наведено и ожидает выстрела");
            return;
        }

        var calculation = GetCalculation(station.State.PropellantCharges);
        station.SetCalculation(calculation);
        if (!calculation.IsPossible)
        {
            ReportWeaponError(station, calculation.Message);
            return;
        }

        var targetAzimuth = GetAzimuth(_firingSolution.Start, _firingSolution.End);
        station.State.TargetElevation = calculation.ElevationDegrees;
        station.State.Phase = WeaponPhase.Aiming;
        station.State.Status = $"Поворот к {targetAzimuth:000.0}° · подъём до {calculation.ElevationDegrees:0.00}°";
        // Both guns share one traverse drive.
        if (Weapons.Count(w => w.State.Phase == WeaponPhase.Aiming) == 1)
            _sound.Play(SoundCue.Traverse);

        var startAzimuth = TurretAzimuth;
        var startElevation = station.State.Elevation;
        var azimuthDelta = ShortestAngleDelta(startAzimuth, targetAzimuth);
        var duration = Math.Clamp(Math.Max(Math.Abs(azimuthDelta) / 45.0, Math.Abs(calculation.ElevationDegrees - startElevation) / 25.0), 0.45, 3.0);
        var started = DateTime.UtcNow;

        while (true)
        {
            var progress = Math.Clamp((DateTime.UtcNow - started).TotalSeconds / duration, 0, 1);
            var eased = progress * progress * (3 - 2 * progress);
            TurretAzimuth = startAzimuth + azimuthDelta * eased;
            station.State.Elevation = startElevation + (calculation.ElevationDegrees - startElevation) * eased;
            SceneChanged?.Invoke(this, EventArgs.Empty);
            if (progress >= 1)
            {
                break;
            }

            await Task.Delay(16);
        }

        TurretAzimuth = targetAzimuth;
        station.State.Elevation = calculation.ElevationDegrees;
        station.State.Phase = WeaponPhase.Laid;
        if (!Weapons.Any(w => w.State.Phase == WeaponPhase.Aiming))
            _sound.Play(SoundCue.TraverseStop);
        station.State.Status = "НАВЕДЕНО · выстрел обязателен";
        StatusMessage = $"{station.State.Name} наведено: {targetAzimuth:000.0}° / {calculation.ElevationDegrees:0.00}°";
        station.RefreshCalculation();
        _ = SaveAsync(true);
    }

    internal void Fire(WeaponStationViewModel station)
    {
        _sound.Play(SoundCue.PanelButton);
        if (_firingSolution is null || station.State.Phase != WeaponPhase.Laid || station.State.LoadedShell is null)
        {
            ReportWeaponError(station, "Орудие не готово к выстрелу");
            return;
        }

        var shell = station.State.LoadedShell.Value;
        var charges = station.State.PropellantCharges;
        var actualDistanceKm = _ballistics.CalculateDistance(station.State.Elevation, charges);
        var direction = _firingSolution.End - _firingSolution.Start;
        direction.Normalize();
        var target = _firingSolution.Start + direction * (actualDistanceKm / MapSettings.KilometresPerWorldUnit);

        Scene.Projectiles.Add(new ProjectileState
        {
            Id = Guid.NewGuid(),
            WeaponIndex = station.Index,
            Shell = shell,
            Start = _firingSolution.Start,
            Target = target,
            FlightDurationSeconds = Math.Clamp(1.0 + actualDistanceKm * 0.16, 1.2, 5.5)
        });

        _sound.Play(SoundCue.Fire);
        StatusMessage = $"{station.State.Name}: ВЫСТРЕЛ · {shell} · расчётная дальность {actualDistanceKm:0.00} км";
        station.ResetAfterShot();
        NotifySceneChangedAndAutosave();
    }

    public async Task SaveAsync(bool automatic)
    {
        if (!await _saveGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            var snapshot = CreateSnapshot();
            await _saveService.SaveAsync(snapshot);
            if (!automatic)
            {
                StatusMessage = $"Быстрое сохранение создано: {snapshot.SavedAtUtc.ToLocalTime():HH:mm:ss}";
            }
        }
        catch (Exception exception)
        {
            StatusMessage = $"Ошибка сохранения: {exception.Message}";
            _sound.Play(SoundCue.Error);
        }
        finally
        {
            _saveGate.Release();
        }
    }

    public async Task LoadAsync()
    {
        try
        {
            var snapshot = await _saveService.LoadAsync();
            if (snapshot is null)
            {
                StatusMessage = "Сохранение ещё не создано";
                _sound.Play(SoundCue.Error);
                return;
            }

            RestoreSnapshot(snapshot);
            StatusMessage = $"Сохранение загружено: {snapshot.SavedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm:ss}";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Ошибка загрузки: {exception.Message}";
            _sound.Play(SoundCue.Error);
        }
    }

    public void StopSimulation()
    {
        _simulationTimer.Stop();
        _sound.IsEnabled = false;
        _pendingImpacts.Clear();
    }

    private void SelectTool(object? parameter)
    {
        if (parameter is string value && Enum.TryParse<MapTool>(value, out var tool))
        {
            SelectedTool = tool;
            StatusMessage = tool switch
            {
                MapTool.PlaceMarker => "Щёлкните по точке, куда должна указывать стрелка маркера",
                MapTool.FiringLine => "Красная линия: щёлкните начало, затем цель",
                MapTool.ReferenceLine => "Азимут: щёлкните начало, затем конец",
                MapTool.Radius => "Радиус: щёлкните центр, затем точку окружности",
                _ => StatusMessage
            };
        }
    }

    private void ClearConstructions()
    {
        Scene.Constructions.Clear();
        _firingSolution = null;
        CalculationDistanceKm = 0;
        OnPropertyChanged(nameof(FiringSolutionLabel));
        StatusMessage = "Все измерительные построения очищены";
        NotifySceneChangedAndAutosave();
    }

    private int GetAvailableNumber(MarkerType type)
    {
        var used = Scene.Markers.Where(marker => marker.Type == type && !Briefing.IsTarget(marker.Id)).Select(marker => marker.Number).ToHashSet();
        return Enumerable.Range(1, 10).FirstOrDefault(number => !used.Contains(number));
    }

    private void ReportWeaponError(WeaponStationViewModel station, string message)
    {
        station.State.Status = message;
        StatusMessage = $"{station.State.Name}: {message}";
        _sound.Play(SoundCue.Error);
        station.RefreshCalculation();
    }

    private void OnSimulationTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var deltaSeconds = Math.Min((now - _lastSimulationTick).TotalSeconds, 0.1);
        _lastSimulationTick = now;
        var nowMs = Environment.TickCount64;
        while (_pendingImpacts.TryPeek(out _, out var arrival) && arrival <= nowMs)
            _sound.PlayImpact(_pendingImpacts.Dequeue());

        if (Scene.Projectiles.Count == 0)
        {
            return;
        }

        var completed = new List<ProjectileState>();
        foreach (var projectile in Scene.Projectiles)
        {
            projectile.ElapsedSeconds += deltaSeconds;
            if (projectile.Progress >= 1)
            {
                completed.Add(projectile);
            }
        }

        foreach (var projectile in completed)
        {
            Scene.Projectiles.Remove(projectile);
            ResolveImpact(projectile);
        }

        SceneChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ResolveImpact(ProjectileState projectile)
    {
        if (projectile.Shell == ShellType.HE)
        {
            var lethalRadius = 1.5 * MapSettings.MajorCellWorldSize / MapSettings.Subdivisions;
            var victims = Scene.Markers
                .Where(marker => Briefing.IsTarget(marker.Id) && !marker.IsDestroyed)
                .Where(marker => (marker.Position - projectile.Target).Length <= lethalRadius)
                .ToList();

            foreach (var victim in victims)
            {
                victim.IsDestroyed = true;
            }

            StatusMessage = victims.Count > 0
                ? $"ПОПАДАНИЕ · уничтожено целей: {victims.Count}"
                : "Разрыв HE · целей в зоне поражения нет";
        }
        else
        {
            StatusMessage = "STAR раскрыл район диаметром три большие клетки";
        }

        if (SoundEnabled)
        {
            var listener = Scene.Markers.FirstOrDefault(m => m.Type == MarkerType.OwnGun)?.Position ?? projectile.Start;
            var sound = new ImpactSound(projectile.Shell, GetDistanceKm(listener, projectile.Target));
            _pendingImpacts.Enqueue(sound, Environment.TickCount64 + sound.DelayMilliseconds);
        }

        var radius = 1.5 * MapSettings.MajorCellWorldSize;
        Scene.Impacts.Add(new ImpactEffect
        {
            Position = projectile.Target,
            Shell = projectile.Shell,
            RevealRadiusWorld = radius,
            Time = Briefing.HasReports ? Briefing.CurrentTime : "22:13",
            Marks = Scene.Markers
                .Where(m => Briefing.IsTarget(m.Id) || m.Type is MarkerType.Observer or MarkerType.OwnGun)
                .Where(m => (m.Position - projectile.Target).Length <= radius)
                .Select(m => new PhotoMark(m.Position, m.IsDestroyed ? MarkerType.EnemyDeath : m.Type, m.Number))
                .ToList()
        });
        _ = SaveAsync(true);
    }

    private SaveGameSnapshot CreateSnapshot()
    {
        return new SaveGameSnapshot
        {
            Photos = Scene.Impacts.ToList(),
            TurretAzimuth = TurretAzimuth,
            CalculationDistanceKm = CalculationDistanceKm,
            ReceivedReportCount = Briefing.Reports.Count,
            SelectedReportNumber = Briefing.SelectedReport?.Number ?? 0,
            Markers = Scene.Markers.Select(marker => new MarkerSnapshot(
                marker.Id,
                marker.Type,
                marker.Number,
                marker.Position.X,
                marker.Position.Y,
                marker.IsDestroyed)).ToList(),
            Constructions = Scene.Constructions.Select(construction => new ConstructionSnapshot(
                construction.Id,
                construction.Type,
                construction.Start.X,
                construction.Start.Y,
                construction.End.X,
                construction.End.Y)).ToList(),
            Weapons = Weapons.Select(station =>
            {
                var phase = station.State.Phase switch
                {
                    WeaponPhase.LoadingShell => WeaponPhase.Empty,
                    WeaponPhase.LoadingPropellant => station.State.PropellantCharges > 0 ? WeaponPhase.Charged : WeaponPhase.ShellLoaded,
                    WeaponPhase.Aiming => WeaponPhase.Charged,
                    _ => station.State.Phase
                };
                return new WeaponSnapshot(
                    station.State.Name,
                    phase,
                    station.State.LoadedShell,
                    station.State.PropellantCharges,
                    station.State.Elevation,
                    station.State.TargetElevation);
            }).ToList()
        };
    }

    private void RestoreSnapshot(SaveGameSnapshot snapshot)
    {
        Scene.Markers.Clear();
        foreach (var marker in snapshot.Markers)
        {
            Scene.Markers.Add(new MapMarker
            {
                Id = marker.Id,
                Type = marker.Type,
                Number = marker.Number,
                Position = new Point(marker.X, marker.Y),
                IsDestroyed = marker.IsDestroyed
            });
        }

        Scene.Constructions.Clear();
        foreach (var construction in snapshot.Constructions)
        {
            Scene.Constructions.Add(new MapConstruction(
                construction.Id,
                construction.Type,
                new Point(construction.StartX, construction.StartY),
                new Point(construction.EndX, construction.EndY)));
        }

        Scene.Projectiles.Clear();
        _pendingImpacts.Clear();
        EnsureTargets();
        Scene.Impacts.Clear();
        foreach (var photo in snapshot.Photos) Scene.Impacts.Add(photo);
        _firingSolution = Scene.Constructions.LastOrDefault(item => item.Type == ConstructionType.FiringLine);
        TurretAzimuth = snapshot.TurretAzimuth;
        SetDistance(snapshot.CalculationDistanceKm, playSound: false);

        for (var i = 0; i < Math.Min(Weapons.Count, snapshot.Weapons.Count); i++)
        {
            Weapons[i].Restore(snapshot.Weapons[i]);
        }

        OnPropertyChanged(nameof(FiringSolutionLabel));
        Briefing.Restore(snapshot.ReceivedReportCount, snapshot.SelectedReportNumber);
        SceneChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureTargets()
    {
        foreach (var target in Briefing.Targets.Where(t => Scene.Markers.All(m => m.Id != t.Id)))
            Scene.Markers.Add(new MapMarker { Id = target.Id, Type = target.Type, Position = target.Position, Number = target.Number });
    }

    private bool _showPhotos = true;
    public bool ShowPhotos
    {
        get => _showPhotos;
        set { if (SetProperty(ref _showPhotos, value)) SceneChanged?.Invoke(this, EventArgs.Empty); }
    }

    private void ReceiveReport(BattleReport report)
    {
        foreach (var marker in report.Markers)
        {
            if (Scene.Markers.Any(existing => existing.Id == marker.Id))
            {
                continue;
            }
            // Do not relocate a gun placed manually before the first report.
            if (marker.Type == MarkerType.OwnGun && Scene.Markers.Any(existing => existing.Type == MarkerType.OwnGun))
            {
                continue;
            }
            var number = marker.Number > 0 ? GetAvailableNumber(marker.Type) : 0;
            if (marker.Number > 0 && number == 0)
            {
                continue;
            }
            Scene.Markers.Add(new MapMarker
            {
                Id = marker.Id,
                Type = marker.Type,
                Number = number,
                Position = marker.Position
            });
        }
        StatusMessage = $"{report.Time} / {report.Sender}: {report.Title}";
        NotifySceneChangedAndAutosave();
    }

    private void NotifySceneChangedAndAutosave()
    {
        SceneChanged?.Invoke(this, EventArgs.Empty);
        _ = SaveAsync(true);
    }

    private static double NormalizeAngle(double value)
    {
        value %= 360;
        return value < 0 ? value + 360 : value;
    }

    private static double ShortestAngleDelta(double from, double to)
    {
        var delta = NormalizeAngle(to) - NormalizeAngle(from);
        if (delta > 180)
        {
            delta -= 360;
        }
        else if (delta < -180)
        {
            delta += 360;
        }

        return delta;
    }
}

public sealed class WeaponStationViewModel : ObservableObject
{
    private readonly GameSessionViewModel _session;
    private ShellType _selectedShell = ShellType.HE;
    private BallisticCalculation? _calculation;

    public WeaponStationViewModel(int index, string name, GameSessionViewModel session)
    {
        Index = index;
        _session = session;
        State = new WeaponState { Name = name, Phase = WeaponPhase.Empty };
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(WeaponState.Phase)) return;
            OnPropertyChanged(nameof(CanSelectShell));
            OnPropertyChanged(nameof(Indicator));
            OnPropertyChanged(nameof(PhaseLabel));
        };
        LoadShellCommand = new AsyncRelayCommand(_ => _session.LoadShellAsync(this));
        AddPropellantCommand = new AsyncRelayCommand(_ => _session.AddPropellantAsync(this));
        AimCommand = new AsyncRelayCommand(_ => _session.AimAsync(this));
        FireCommand = new RelayCommand(_ => _session.Fire(this));
    }

    public int Index { get; }
    public WeaponState State { get; }
    public bool CanSelectShell => State.Phase == WeaponPhase.Empty;
    public bool IsStar
    {
        get => SelectedShell == ShellType.STAR;
        set
        {
            if (!CanSelectShell || value == IsStar) return;
            SelectedShell = value ? ShellType.STAR : ShellType.HE;
            _session.PlaySelector(value);
        }
    }

    public double Indicator => State.Phase switch
    {
        WeaponPhase.Empty => 0,
        WeaponPhase.Laid => 2,
        _ => 1
    };

    public string PhaseLabel => State.Phase switch
    {
        WeaponPhase.Empty => "ПУСТО",
        WeaponPhase.LoadingShell or WeaponPhase.LoadingPropellant => "ЗАРЯДКА",
        WeaponPhase.Aiming => "НАВОДКА",
        WeaponPhase.Laid => "ГОТОВО",
        _ => "ЗАРЯЖЕНО"
    };

    public ICommand LoadShellCommand { get; }
    public ICommand AddPropellantCommand { get; }
    public ICommand AimCommand { get; }
    public ICommand FireCommand { get; }

    public ShellType SelectedShell
    {
        get => _selectedShell;
        set { if (SetProperty(ref _selectedShell, value)) OnPropertyChanged(nameof(IsStar)); }
    }

    public string CalculationLabel => _calculation?.Message ?? "Расчёт ожидает дистанцию и заряд";
    public bool CalculationIsPossible => _calculation?.IsPossible == true;

    public void RefreshCalculation()
    {
        _calculation = _session.GetCalculation(State.PropellantCharges);
        OnPropertyChanged(nameof(CalculationLabel));
        OnPropertyChanged(nameof(CalculationIsPossible));
    }

    public void SetCalculation(BallisticCalculation calculation)
    {
        _calculation = calculation;
        OnPropertyChanged(nameof(CalculationLabel));
        OnPropertyChanged(nameof(CalculationIsPossible));
    }

    public void ResetAfterShot()
    {
        State.LoadedShell = null;
        State.PropellantCharges = 0;
        State.TargetElevation = 0;
        State.Phase = WeaponPhase.Empty;
        State.Status = "Выстрел произведён · ствол пуст";
        RefreshCalculation();
    }

    public void Restore(WeaponSnapshot snapshot)
    {
        State.LoadedShell = snapshot.LoadedShell;
        State.PropellantCharges = snapshot.PropellantCharges;
        State.Elevation = snapshot.Elevation;
        State.TargetElevation = snapshot.TargetElevation;
        State.Phase = snapshot.Phase;
        State.Status = snapshot.Phase switch
        {
            WeaponPhase.Empty => "Пусто — сначала зарядите снаряд",
            WeaponPhase.ShellLoaded => $"{snapshot.LoadedShell} в стволе · добавьте порох",
            WeaponPhase.Charged => $"Заряд: {snapshot.PropellantCharges}/6 брикетов",
            WeaponPhase.Laid => "НАВЕДЕНО · выстрел обязателен",
            _ => "Состояние восстановлено"
        };
        SelectedShell = snapshot.LoadedShell ?? ShellType.HE;
        RefreshCalculation();
    }
}
