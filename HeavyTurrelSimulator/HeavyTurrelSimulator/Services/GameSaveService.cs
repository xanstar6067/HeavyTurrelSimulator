using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using HeavyTurrelSimulator.Models;

namespace HeavyTurrelSimulator.Services;

public sealed class SaveGameSnapshot
{
    public int FormatVersion { get; init; } = 1;
    public DateTimeOffset SavedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public double TurretAzimuth { get; init; }
    public double CalculationDistanceKm { get; init; }
    // Additive fields: version-1 saves without a journal still load with an empty briefing.
    public int ReceivedReportCount { get; init; }
    public int SelectedReportNumber { get; init; }
    public List<ImpactEffect> Photos { get; init; } = [];
    public List<MarkerSnapshot> Markers { get; init; } = [];
    public List<ConstructionSnapshot> Constructions { get; init; } = [];
    public List<WeaponSnapshot> Weapons { get; init; } = [];
}

public sealed record MarkerSnapshot(Guid Id, MarkerType Type, int Number, double X, double Y, bool IsDestroyed);

public sealed record ConstructionSnapshot(
    Guid Id,
    ConstructionType Type,
    double StartX,
    double StartY,
    double EndX,
    double EndY);

public sealed record WeaponSnapshot(
    string Name,
    WeaponPhase Phase,
    ShellType? LoadedShell,
    int PropellantCharges,
    double Elevation,
    double TargetElevation);

public interface IGameSaveService
{
    string SavePath { get; }
    bool HasSave { get; }
    Task SaveAsync(SaveGameSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<SaveGameSnapshot?> LoadAsync(CancellationToken cancellationToken = default);
}

public sealed class JsonGameSaveService : IGameSaveService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public JsonGameSaveService(string slotName = "quicksave")
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HeavyTurrelSimulator",
            "Saves");
        SavePath = Path.Combine(root, $"{slotName}.json");
    }

    public string SavePath { get; }
    public bool HasSave => File.Exists(SavePath);

    public async Task SaveAsync(SaveGameSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(SavePath)
            ?? throw new InvalidOperationException("Не удалось определить каталог сохранений.");
        Directory.CreateDirectory(directory);

        // Write-then-replace keeps the previous slot intact if the process is interrupted.
        var temporaryPath = SavePath + ".tmp";
        await using (var stream = new FileStream(
            temporaryPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            4096,
            FileOptions.Asynchronous))
        {
            await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, cancellationToken);
        }

        File.Move(temporaryPath, SavePath, true);
    }

    public async Task<SaveGameSnapshot?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!HasSave)
        {
            return null;
        }

        await using var stream = new FileStream(
            SavePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous);
        var snapshot = await JsonSerializer.DeserializeAsync<SaveGameSnapshot>(stream, JsonOptions, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        return snapshot.FormatVersion switch
        {
            1 => snapshot,
            _ => throw new InvalidDataException($"Версия сохранения {snapshot.FormatVersion} пока не поддерживается.")
        };
    }
}
