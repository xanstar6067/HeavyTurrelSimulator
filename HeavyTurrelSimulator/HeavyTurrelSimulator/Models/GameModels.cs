using System.Collections.ObjectModel;
using System.Windows;
using HeavyTurrelSimulator.Infrastructure;

namespace HeavyTurrelSimulator.Models;

public sealed record MapSettings(
    int Columns = 25,
    int Rows = 11,
    int Subdivisions = 10,
    double MajorCellWorldSize = 100.0)
{
    public double Width => Columns * MajorCellWorldSize;
    public double Height => Rows * MajorCellWorldSize;
    public double KilometresPerWorldUnit => 1.0 / MajorCellWorldSize;
}

public enum MarkerType
{
    OwnGun,
    Observer,
    Enemy,
    Evacuation,
    Friendly,
    FriendlyDeath,
    EnemyDeath
}

public static class MarkerTypeNames
{
    public static string ToDisplayName(this MarkerType value) => value switch
    {
        MarkerType.OwnGun => "Своя артмашина",
        MarkerType.Observer => "Наблюдатель",
        MarkerType.Enemy => "Противник",
        MarkerType.Evacuation => "Эвакуация",
        MarkerType.Friendly => "Союзник",
        MarkerType.FriendlyDeath => "Потеря союзника",
        MarkerType.EnemyDeath => "Уничтоженный враг",
        _ => value.ToString()
    };
}

public sealed class MapMarker : ObservableObject
{
    private Point _position;
    private bool _isDestroyed;

    public required Guid Id { get; init; }
    public required MarkerType Type { get; init; }
    public int Number { get; init; }

    public Point Position
    {
        get => _position;
        set => SetProperty(ref _position, value);
    }

    public bool IsDestroyed
    {
        get => _isDestroyed;
        set => SetProperty(ref _isDestroyed, value);
    }

    public string Caption => Number > 0 ? Number.ToString() : Type.ToDisplayName();
}

public enum ConstructionType
{
    FiringLine,
    ReferenceLine,
    Radius
}

public sealed record MapConstruction(
    Guid Id,
    ConstructionType Type,
    Point Start,
    Point End);

public enum MapTool
{
    PlaceMarker,
    FiringLine,
    ReferenceLine,
    Radius
}

public enum ShellType
{
    HE,
    STAR
}

public enum WeaponPhase
{
    Empty,
    LoadingShell,
    ShellLoaded,
    LoadingPropellant,
    Charged,
    Aiming,
    Laid
}

public sealed class WeaponState : ObservableObject
{
    private WeaponPhase _phase;
    private ShellType? _loadedShell;
    private int _propellantCharges;
    private double _elevation;
    private double _targetElevation;
    private string _status = "Пусто — сначала зарядите снаряд";

    public required string Name { get; init; }

    public WeaponPhase Phase
    {
        get => _phase;
        set => SetProperty(ref _phase, value);
    }

    public ShellType? LoadedShell
    {
        get => _loadedShell;
        set
        {
            if (SetProperty(ref _loadedShell, value))
            {
                OnPropertyChanged(nameof(LoadedShellLabel));
            }
        }
    }

    public int PropellantCharges
    {
        get => _propellantCharges;
        set => SetProperty(ref _propellantCharges, value);
    }

    public double Elevation
    {
        get => _elevation;
        set => SetProperty(ref _elevation, value);
    }

    public double TargetElevation
    {
        get => _targetElevation;
        set => SetProperty(ref _targetElevation, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string LoadedShellLabel => LoadedShell?.ToString() ?? "—";
}

public sealed class ProjectileState
{
    public required Guid Id { get; init; }
    public required int WeaponIndex { get; init; }
    public required ShellType Shell { get; init; }
    public required Point Start { get; init; }
    public required Point Target { get; init; }
    public required double FlightDurationSeconds { get; init; }
    public double ElapsedSeconds { get; set; }
    public double Progress => Math.Clamp(ElapsedSeconds / FlightDurationSeconds, 0.0, 1.0);
}

public sealed record PhotoMark(Point Position, MarkerType Type, int Number);

public sealed class ImpactEffect
{
    public required Point Position { get; init; }
    public required ShellType Shell { get; init; }
    public required double RevealRadiusWorld { get; init; }
    public string Time { get; init; } = "";
    public List<PhotoMark> Marks { get; init; } = [];
}

public sealed class GameScene
{
    public ObservableCollection<MapMarker> Markers { get; } = [];
    public ObservableCollection<MapConstruction> Constructions { get; } = [];
    public ObservableCollection<ProjectileState> Projectiles { get; } = [];
    public ObservableCollection<ImpactEffect> Impacts { get; } = [];
}
