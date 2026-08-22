using System.Windows;
using HeavyTurrelSimulator.Services;
using HeavyTurrelSimulator.ViewModels;

namespace HeavyTurrelSimulator;

public partial class MainWindow : Window
{
    private readonly GameSessionViewModel _session;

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
