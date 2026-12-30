using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HeavyTurrelSimulator.Models;
using HeavyTurrelSimulator.Services;
using HeavyTurrelSimulator.ViewModels;

namespace HeavyTurrelSimulator.Controls;

public partial class Teleprinter : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(34) };
    private BattleBriefingViewModel? _briefing;
    private TextBlock? _printing;
    private string _message = "";
    private int _position;
    private readonly Border _leader = new();
    public bool IsPrinting => _timer.IsEnabled;
    public int PrintedCharacters => _position;

    public Teleprinter()
    {
        InitializeComponent();
        _timer.Tick += PrintCharacter;
        Loaded += (_, _) => Attach(DataContext as BattleBriefingViewModel);
        Unloaded += (_, _) => Attach(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attach(e.NewValue as BattleBriefingViewModel); };
    }

    private void Attach(BattleBriefingViewModel? briefing)
    {
        if (_briefing != null)
        {
            _briefing.ReportReceived -= StartPrinting;
            _briefing.PropertyChanged -= SelectionChanged;
            _briefing.Reports.CollectionChanged -= ReportsChanged;
        }
        ResetTape();
        _briefing = briefing;
        if (briefing == null) return;
        briefing.ReportReceived += StartPrinting;
        briefing.PropertyChanged += SelectionChanged;
        briefing.Reports.CollectionChanged += ReportsChanged;
        foreach (var report in briefing.Reports) Append(report);
        UpdateControls();
        ShowSelection();
    }

    private void ResetTape()
    {
        _timer.Stop();
        _printing = null;
        _position = 0;
        Tape.Children.Clear();
        Tape.Children.Add(_leader);
        Canvas.SetLeft(Carriage, 16);
    }

    // Restoring a journal adds entries without firing ReportReceived.
    private void ReportsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset) ResetTape();
        if (e.NewItems != null)
            foreach (BattleReport report in e.NewItems) Append(report);
    }

    private static string Format(BattleReport report)
    {
        var lines = new List<string> { $"№ {report.Number:00}   {report.Time}   + + +", report.Sender.ToUpperInvariant(), "" };
        foreach (var paragraph in new[] { report.Title, report.Text })
        {
            string line = "";
            foreach (var word in paragraph.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length + word.Length + 1 > 27 && line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                }
                line = line.Length == 0 ? word : line + " " + word;
            }
            lines.Add(line);
            lines.Add("");
        }
        lines.RemoveAt(lines.Count - 1);
        return string.Join("\n", lines);
    }

    private void Append(BattleReport report)
    {
        var text = new TextBlock
        {
            Text = Format(report), FontSize = 13, LineHeight = 17, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.NoWrap, Foreground = new SolidColorBrush(Color.FromRgb(45, 40, 35))
        };
        var entry = new Border
        {
            Child = text, Tag = report, Cursor = Cursors.Hand, Background = Brushes.Transparent,
            BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(7, 9, 0, 0),
            ToolTip = report.Title
        };
        entry.MouseLeftButtonDown += (_, _) =>
        {
            Finish();
            _briefing!.SelectedReport = report;
        };
        Tape.Children.Add(entry);
    }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BattleBriefingViewModel.SelectedReport))
        {
            Finish();
            ShowSelection();
        }
        if (e.PropertyName == nameof(BattleBriefingViewModel.ReportCounter)) ShowSelection();
    }

    private void ShowSelection()
    {
        foreach (Border entry in Tape.Children)
        {
            if (entry == _leader) continue;
            bool selected = Equals(entry.Tag, _briefing?.SelectedReport);
            entry.BorderBrush = selected ? Brushes.Sienna : Brushes.Transparent;
            if (selected) entry.BringIntoView();
        }
        UpdateControls();
    }

    private void StartPrinting(BattleReport report)
    {
        _printing = (TextBlock)((Border)Tape.Children[^1]).Child;
        _message = Format(report);
        _position = 0;
        _printing.Text = "";
        _timer.Start();
        UpdateControls();
        PrintCharacter(null, EventArgs.Empty);
    }

    private void PrintCharacter(object? sender, EventArgs e)
    {
        if (_printing == null) return;
        if (_position == _message.Length)
        {
            _briefing?.Sound.Play(SoundCue.CarriageReturn);
            Finish();
            return;
        }

        char glyph = _message[_position++];
        bool returning = glyph == '\n' && _position > 1 && _message[_position - 2] != '\n';
        if (returning) _briefing?.Sound.Play(SoundCue.CarriageReturn);
        else if (!char.IsWhiteSpace(glyph)) _briefing?.Sound.Play(SoundCue.TeleprinterStrike);

        _printing.Text = _message[.._position];
        int column = _position - _message.LastIndexOf('\n', _position - 1) - 1;
        Canvas.SetLeft(Carriage, 18 + column * 7.15);
        _timer.Interval = TimeSpan.FromMilliseconds(returning ? 220 : column == 0 ? 115 : 34);
        if (column <= 1) Feed.ScrollToEnd();
    }

    private void Finish()
    {
        if (_printing == null) return;
        _timer.Stop();
        _printing.Text = _message;
        _position = _message.Length;
        _printing = null;
        Canvas.SetLeft(Carriage, 16);
        Feed.ScrollToEnd();
        UpdateControls();
    }

    private void UpdateControls()
    {
        if (_briefing == null) return;
        int n = _briefing.SelectedReport?.Number ?? 0;
        bool more = _briefing.ReceiveNextReportCommand.CanExecute(null);
        Previous.IsEnabled = n > 1;
        Next.IsEnabled = n > 0 && n < _briefing.Reports.Count;
        Receive.IsEnabled = IsPrinting || more;
        Receive.Content = IsPrinting ? "ДОПЕЧАТАТЬ" : more ? "ПРИЁМ" : "КОНЕЦ СВЯЗИ";
        Signal.Value = IsPrinting ? 1 : more ? 2 : 0;
        LineState.Text = IsPrinting ? "ИДЁТ ПЕЧАТЬ" : n == 0 ? "НА ЛИНИИ  ·  ЖДЁМ ПРИКАЗ" : $"ЛЕНТА   /   ДОНЕСЕНИЕ № {n:00}";
        SizeLeader();
    }

    private void SizeLeader()
    {
        _leader.Height = Math.Max(0, Feed.ActualHeight - 37);
        _leader.Child ??= new TextBlock
        {
            Text = "—  НАЧАЛО ЛЕНТЫ  —\n\nЛИНИЯ 07  /  ГНЕЗДО\nСВЯЗЬ СО ШТАБОМ\nУСТАНОВЛЕНА.",
            Margin = new Thickness(12, 0, 0, 24), VerticalAlignment = VerticalAlignment.Bottom,
            FontSize = 13, LineHeight = 18, Foreground = Brushes.DarkSlateGray
        };
    }

    private void FeedResized(object sender, SizeChangedEventArgs e)
    {
        SizeLeader();
        if (IsPrinting) Feed.ScrollToEnd();
        else ShowSelection();
    }

    private void ScrollTape(object sender, MouseWheelEventArgs e)
    {
        Finish();
        Feed.ScrollToVerticalOffset(Feed.VerticalOffset - Math.Sign(e.Delta) * 51);
        e.Handled = true;
    }

    private void ReceiveClick(object sender, RoutedEventArgs e)
    {
        if (IsPrinting) Finish();
        else _briefing?.ReceiveNextReportCommand.Execute(null);
    }

    private void PreviousClick(object sender, RoutedEventArgs e) => Move(-1);
    private void NextClick(object sender, RoutedEventArgs e) => Move(1);

    private void Move(int delta)
    {
        if (_briefing?.SelectedReport is not { } selected) return;
        _briefing.SelectedReport = _briefing.Reports[selected.Number - 1 + delta];
    }
}
