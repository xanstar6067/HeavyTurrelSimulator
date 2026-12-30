using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using HeavyTurrelSimulator.Infrastructure;
using HeavyTurrelSimulator.Models;

namespace HeavyTurrelSimulator.ViewModels;

/// <summary>Presentation of scripted radio reports; it does not advance combat simulation.</summary>
public sealed class BattleBriefingViewModel : ObservableObject
{
    private readonly IReadOnlyList<BattleReport> _catalog;
    private BattleReport? _selectedReport;

    public BattleBriefingViewModel(MapSettings settings)
    {
        _catalog = CreateReports(settings);
        ReceiveNextReportCommand = new RelayCommand(_ => ReceiveNextReport(), _ => Reports.Count < _catalog.Count);
    }

    public event EventHandler? PresentationChanged;
    public event Action<BattleReport>? ReportReceived;

    public ObservableCollection<BattleReport> Reports { get; } = [];
    public ICommand ReceiveNextReportCommand { get; }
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
        _ => "СВЯЗЬ / РЕЗЕРВНЫЙ ПОСТ"
    };
    public string SelectedMapSummary => SelectedReport?.MapSummary
        ?? "На столе только разметка. Сведения появятся из донесений.";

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

    public bool IsStale(MapMarker marker) => Reports.Count >= 5 && (GetMarkerSource(marker.Id) switch
    {
        1 => marker.Type == MarkerType.Observer,
        3 => !IsRefreshedContact(marker),
        _ => false
    });

    public string GetObservationTime(MapMarker marker) =>
        IsRefreshedContact(marker) ? "22:21" : "22:16";

    public int GetMarkerDisplaySource(MapMarker marker) => IsRefreshedContact(marker)
        ? 6 : IsStale(marker) ? 5 : GetMarkerSource(marker.Id);

    private bool IsRefreshedContact(MapMarker marker) =>
        Reports.Count >= 6 && marker.Id == _catalog[2].Markers[0].Id;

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

    private static IReadOnlyList<BattleReport> CreateReports(MapSettings settings)
    {
        // Use the existing A–Y / 0–10 coordinates, including its bottom-up row numbering.
        Point Cell(char column, double row) => new(
            (column - 'A' + .5) * settings.MajorCellWorldSize,
            (settings.Rows - row - .5) * settings.MajorCellWorldSize);
        var ownGun = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350001"), MarkerType.OwnGun, 0, Cell('E', 2));
        var observer = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350002"), MarkerType.Observer, 1, Cell('H', 7));
        var firstContact = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350003"), MarkerType.Enemy, 1, Cell('P', 5));
        var secondContact = new ReportMarker(Guid.Parse("9d72b048-6660-40be-95c9-7877a3350004"), MarkerType.Enemy, 2, Cell('R', 6));

        return
        [
            new(1, "22:14", "ШТАБ", "Прикрыть колонну",
                "Занять позицию E2. Прикрыть отход колонны по дороге H2 — S2, через N2. Огонь по дороге запрещён. Наблюдательный пост «Сосна» — H7.",
                "№ 01 · Штаб: позиция E2, пост H7 и известный участок дороги H2 — S2.",
                [new(ReportSketchKind.Road, [Cell('H', 2), Cell('K', 2.2), Cell('N', 1.8), Cell('S', 2)], "дорога / колонна →")],
                [ownGun, observer]),
            new(2, "22:15", "СОСНА / НАБЛЮДАТЕЛЬ", "Движение в сухом русле",
                "В R6 сухое русло. Из него выходят мелкие, идут на юго-запад. Численность не вижу. Положение приблизительное — закрывает склон.",
                "№ 02 · «Сосна»: набросок русла и приблизительный район контакта R6.",
                [new(ReportSketchKind.Ravine, [Cell('T', 7), Cell('S', 6.7), Cell('R', 6), Cell('Q', 5.8), Cell('P', 5)], "сухое русло"),
                 new(ReportSketchKind.ApproximateContact, [Cell('R', 6)], "?")], []),
            new(3, "22:16", "СОСНА / НАБЛЮДАТЕЛЬ", "Две группы под светом",
                "После освещения различаю две группы. Первая уже в P5, вторая у изгиба в R6. Севернее гряда — Q8. За ней свечение в V8, предположительно разлом.",
                "№ 03 · «Сосна»: подтверждены две цели. Гряда Q8; разлом V8 пока предположительный.",
                [new(ReportSketchKind.Ridge, [Cell('N', 8), Cell('O', 8.5), Cell('P', 8), Cell('Q', 8.4), Cell('S', 8)], "гряда"),
                 new(ReportSketchKind.SuspectedRift, [Cell('V', 8)], "разлом?")], [firstContact, secondContact]),
            new(4, "22:17", "КОЛОННА / СТАРШИЙ", "Мост разрушен. Идём в обход",
                "Мост в S2 разрушен. Прямо не пройти. Уходим южнее через R0, затем на V2. Новую дорогу держать свободной. Повторяю: идём по обходу.",
                "№ 04 · Колонна: старый путь зачёркнут; нанесён обход через R0 к V2.",
                [new(ReportSketchKind.BrokenBridge, [Cell('S', 2)], "мост разрушен"),
                 new(ReportSketchKind.Detour, [Cell('Q', 2), Cell('Q', .5), Cell('R', 0), Cell('U', .3), Cell('V', 2)], "обход")], []),
            new(5, "22:19", "СВЯЗИСТ / БОРТ 07", "«Сосна» не отвечает",
                "Связь с «Сосной» потеряна. Последнее наблюдение обеих групп — 22:16. Их текущее положение неизвестно. Старые координаты остаются в журнале.",
                "№ 05 · Связь потеряна: пунктирные цели обозначают последнее известное положение, не новое наблюдение.", [], []),
            new(6, "22:21", "РЕЗЕРВНЫЙ ПОСТ", "Обновление с резервного поста",
                "Вижу район P5. Вторую группу у русла не наблюдаю. Колонна достигла V2. Русло и гряда хорошо различимы, поправки местности верные.",
                "№ 06 · Резервный пост: район P5 снова наблюдается, вторая отметка остаётся устаревшей. Колонна в V2.",
                [new(ReportSketchKind.Convoy, [Cell('V', 2)], "колонна / 22:21")], [])
        ];
    }
}
