using GimboWall.Common.Models;
using GimboWall.UI.Views;

namespace GimboWall.UI;

/// <summary>What the connections view needs from the main window.</summary>
public partial class MainWindow
{
    public AppRule? RuleFor(string appPath) => _svc.Store.TryGet(appPath, out var rule) ? rule : null;

    /// <summary>Connections tab narrowed to the scope, optionally to a period and a verdict.</summary>
    public void ShowConnections(LogScope scope, StatPeriod period = StatPeriod.AllTime, Verdict? verdict = null)
    {
        ShowMainWindow();
        SelectTab(MainTab.ConnectionsLog);
        ConnectionsLogTabContent.ShowFor(scope, period, verdict);
    }

    /// <summary>Connections tab filtered to a time window (start inclusive, end exclusive) and optionally a verdict and a program.</summary>
    public void ShowConnectionsBetween(DateTime from, DateTime to, Verdict? verdict, string? appPath = null)
    {
        ShowMainWindow();
        SelectTab(MainTab.ConnectionsLog);
        ConnectionsLogTabContent.ShowRange(from, to, verdict, appPath);
    }
}
