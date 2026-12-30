using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using HeavyTurrelSimulator.Infrastructure;
using HeavyTurrelSimulator.Models;
using HeavyTurrelSimulator.Services;

namespace HeavyTurrelSimulator.ViewModels;

/// <summary>Presentation of scripted radio reports; it does not advance combat simulation.</summary>
public sealed class BattleBriefingViewModel : ObservableObject
{
    private readonly IReadOnlyList<BattleReport> _catalog;
    private BattleReport? _selectedReport;

    internal ISoundService Sound { get; }

    public BattleBriefingViewModel(MapSettings settings, ISoundService sound)
    {
        Sound = sound;
        (_catalog, Targets) = CreateReports(settings);
        ReceiveNextReportCommand = new RelayCommand(_ => ReceiveNextReport(), _ => Reports.Count < _catalog.Count);
    }

    public event EventHandler? PresentationChanged;
    public event Action<BattleReport>? ReportReceived;

    public ObservableCollection<BattleReport> Reports { get; } = [];
    public ICommand ReceiveNextReportCommand { get; }
    public IReadOnlyList<ReportMarker> Targets { get; }
    public bool IsTarget(Guid id) => Targets.Any(target => target.Id == id);
    public bool HasReports => Reports.Count > 0;
    public string ReportCounter => $"{Reports.Count:00} / {_catalog.Count:00}";
    public string CurrentTime => Reports.LastOrDefault()?.Time ?? "— — : — —";
    public string Mission => HasReports
        ? "Прикрыть отход колонны. Дорогу держать свободной."
        : "Ожидание распоряжений штаба. Приёмник включён.";
    public string NextReportLabel => Reports.Count switch
    {
        0 => "ПРИНЯТЬ ПЕРВОЕ ДОНЕСЕНИЕ  →",
        6 => "ВСЕ ДОНЕСЕНИЯ ПРИНЯТЫ",
        _ => "ПРИНЯТЬ ДОНЕСЕНИЕ  →"
    };
    public string BoardStatus => Reports.Count switch
    {
        0 => "СВЕДЕНИЙ НЕТ",
        1 => "ПЕРВЫЕ ОРИЕНТИРЫ",
        2 => "ПОЛОЖЕНИЕ ПРИБЛИЗИТЕЛЬНОЕ",
        3 => "НАБЛЮДЕНИЕ / 22:16",
        4 => "МАРШРУТ ИСПРАВЛЕН",
        5 => "СВЯЗЬ С «СОСНОЙ» ПОТЕРЯНА",
        _ => "СВЯЗЬ / ШТАБ"
    };
    public string SelectedMapSummary => SelectedReport?.MapSummary
        ?? "Лист VII   /   Сухое русло. Примите приказ штаба для привязки позиции.";

    public BattleReport? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (SetProperty(ref _selectedReport, value))
            {
                OnPropertyChanged(nameof(SelectedMapSummary));
                PresentationChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public int GetMarkerSource(Guid id) => Reports
        .FirstOrDefault(report => report.Markers.Any(marker => marker.Id == id))?.Number ?? 0;

    public bool IsStale(MapMarker marker) =>
        Reports.Count >= 5 && marker.Type == MarkerType.Observer && GetMarkerSource(marker.Id) == 1;

    public int GetMarkerDisplaySource(MapMarker marker) => IsStale(marker) ? 5 : GetMarkerSource(marker.Id);

    public void Restore(int count, int selectedNumber)
    {
        Reports.Clear();
        foreach (var report in _catalog.Take(Math.Clamp(count, 0, _catalog.Count)))
        {
            Reports.Add(report);
        }
        SelectedReport = Reports.FirstOrDefault(report => report.Number == selectedNumber) ?? Reports.LastOrDefault();
        NotifyReportProperties();
    }

    private void ReceiveNextReport()
    {
        if (Reports.Count >= _catalog.Count)
        {
            return;
        }
        var report = _catalog[Reports.Count];
        Reports.Add(report);
        SelectedReport = report;
        NotifyReportProperties();
        ReportReceived?.Invoke(report);
    }

    private void NotifyReportProperties()
    {
        OnPropertyChanged(nameof(HasReports));
        OnPropertyChanged(nameof(ReportCounter));
        OnPropertyChanged(nameof(CurrentTime));
        OnPropertyChanged(nameof(Mission));
        OnPropertyChanged(nameof(NextReportLabel));
        OnPropertyChanged(nameof(BoardStatus));
        OnPropertyChanged(nameof(SelectedMapSummary));
        ((RelayCommand)ReceiveNextReportCommand).RaiseCanExecuteChanged();
        PresentationChanged?.Invoke(this, EventArgs.Empty);
    }

    private static (IReadOnlyList<BattleReport>, IReadOnlyList<ReportMarker>) CreateReports(MapSettings settings)
    {
        // Use the existing A–Y / 0–10 coordinates, including its bottom-up row numbering.
        Point Cell(char column, double row) => new(
            (column - 'A' + .5) * settings.MajorCellWorldSize,
            (settings.Rows - row - .5) * settings.MajorCellWorldSize);
        var ownGun = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350001"), MarkerType.OwnGun, 0, Cell('E', 2));
        var observer = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350002"), MarkerType.Observer, 1, Cell('H', 7));
        var firstContact = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350003"), MarkerType.Enemy, 1, Cell('P', 5));
        var secondContact = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350004"), MarkerType.Enemy, 2, Cell('R', 6));

        ReportMarker[] positions = [ownGun, observer];
        string Coordinate(ReportMarker post) =>
            $"{(char)('A' + (int)(post.Position.X / settings.MajorCellWorldSize))}{settings.Rows - 1 - (int)(post.Position.Y / settings.MajorCellWorldSize)}";
        var posts = string.Join("; ", positions.Where(p => p.Type == MarkerType.Observer)
            .Select(p => $"НП-{p.Number} «Сосна» — {Coordinate(p)}"));

        return (
        [
            new(1, "22:14", "ШТАБ", "Прикрыть колонну",
                $"Гнездо — {Coordinate(ownGun)}. {posts}. Позиции в центрах квадратов. Прикрыть отход колонны по дороге H2 — S2. Огонь по дороге запрещён.",
                "№ 01 · Штаб: позиция E2, пост H7 и известный участок дороги H2 — S2.",
                [new(ReportSketchKind.Road, [Cell('H', 2), Cell('K', 2.2), Cell('N', 1.8), Cell('S', 2)], "дорога / колонна →")],
                positions),
            new(2, "22:15", "НП-1 / СОСНА", "Дальность до двух целей",
                "От моего поста до первой цели 8,25 км, до второй 10,05 км. Обе восточнее поста. Запрашиваю сверку направлений.",
                "НП-1 · Проведите окружности от «Сосны». Одна большая клетка равна 1 км.",
                [new(ReportSketchKind.Ravine, [Cell('T', 7), Cell('S', 6.7), Cell('R', 6), Cell('Q', 5.8), Cell('P', 5)], "сухое русло")], []),
            new(3, "22:16", "НП-1 / СОСНА", "Азимуты от поста",
                "Первая цель — азимут 104°, вторая — 95,7°. Обе неподвижны. Отсчёт от севера по часовой стрелке.",
                "НП-1 · Нанесите цели по азимутам и дальностям из предыдущей радиограммы.",
                [], []),
            new(4, "22:17", "КОЛОННА / СТАРШИЙ", "Мост разрушен. Идём в обход",
                "Мост в S2 разрушен. Прямо не пройти. Уходим южнее через R0, затем на V2. Новую дорогу держать свободной. Повторяю: идём по обходу.",
                "№ 04 · Колонна: старый путь зачёркнут; нанесён обход через R0 к V2.",
                [new(ReportSketchKind.BrokenBridge, [Cell('S', 2)], "мост разрушен"),
                 new(ReportSketchKind.Detour, [Cell('Q', 2), Cell('Q', .5), Cell('R', 0), Cell('U', .3), Cell('V', 2)], "обход")], []),
            new(5, "22:19", "СВЯЗИСТ / ГНЕЗДО", "«Сосна» не отвечает",
                "Связь с постом потеряна. Последнее донесение получено в 22:16.",
                "Связь прервана. Сверьте отметки с фотоснимками.", [], []),
            new(6, "22:21", "ШТАБ", "Колонна вышла к V2",
                "Колонна вышла к V2 по обходной дороге. Передайте результаты стрельбы.",
                "Штаб · Участок у разрушенного моста свободен.", [], [])
        ], [firstContact, secondContact]);
    }
}
