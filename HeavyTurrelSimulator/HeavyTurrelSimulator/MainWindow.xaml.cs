using System.Globalization;
using System.Windows.Input;
using System.Windows;
using HeavyTurrelSimulator.Services;
using HeavyTurrelSimulator.ViewModels;

namespace HeavyTurrelSimulator;

public partial class MainWindow : Window
{
    private readonly GameSessionViewModel _session;

    private string _initialRange = "";

    private void BeginRangeEdit(object sender, KeyboardFocusChangedEventArgs e)
    {
        _initialRange = RangeInput.Text;
        RangeInput.Dispatcher.InvokeAsync(RangeInput.SelectAll);
    }

    private void CommitRangeEdit(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (RangeInput.Text != _initialRange && double.TryParse(RangeInput.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var distance) && double.IsFinite(distance))
            ((GameSessionViewModel)DataContext).CalculationDistanceKm = distance;
        RangeInput.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateTarget();
    }

    private void RangeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        if (e.Key == Key.Escape)
            _initialRange = RangeInput.Text;
        TacticalMap.Focus();
        e.Handled = true;
    }

    public MainWindow()
    {
        InitializeComponent();
        _session = new GameSessionViewModel(
            new BallisticsService(),
            new WpfSoundService(),
            new JsonGameSaveService());
        DataContext = _session;
        Closed += (_, _) => _session.StopSimulation();
    }
}
