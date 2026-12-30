using System.Windows;

namespace HeavyTurrelSimulator.Models;

public sealed record BattleReport(
    int Number,
    string Time,
    string Sender,
    string Title,
    string Text,
    string MapSummary,
    IReadOnlyList<ReportSketch> Sketches,
    IReadOnlyList<ReportMarker> Markers)
{
    public string Reference => $"ДОНЕСЕНИЕ № {Number:00} / {Time}";
}

public enum ReportSketchKind
{
    Road,
    Ravine,
    Ridge,
    ApproximateContact,
    SuspectedRift,
    Detour,
    BrokenBridge,
    Convoy
}

public sealed record ReportSketch(ReportSketchKind Kind, IReadOnlyList<Point> Points, string Caption);

public sealed record ReportMarker(Guid Id, MarkerType Type, int Number, Point Position);
