using GimboWall.Common.Models;

namespace GimboWall.UI;

/// <summary>What the connections view needs from the main window.</summary>
public partial class MainWindow
{
    /// <summary>The current rule of a program, or null when there is none.</summary>
    public AppRule? RuleFor(string appPath) => _svc.Store.TryGet(appPath, out var rule) ? rule : null;

    /// <summary>The short "Copied: …" note the rule list shows.</summary>
    public void ShowCopied(string text) => ShowCopyFeedback(text);

    /// <summary>Connections tab filtered to an address.</summary>
    public void ShowConnectionsTo(string address)
    {
        ShowMainWindow();
        SelectTab(MainTab.ConnectionsLog);
        ConnectionsLogTabContent.ShowFor(null, address);
    }

    /// <summary>Connections tab filtered to a time window (start inclusive, end exclusive) and optionally a verdict.</summary>
    public void ShowConnectionsBetween(DateTime from, DateTime to, Verdict? verdict)
    {
        ShowMainWindow();
        SelectTab(MainTab.ConnectionsLog);
        ConnectionsLogTabContent.ShowRange(from, to, verdict);
    }
}
