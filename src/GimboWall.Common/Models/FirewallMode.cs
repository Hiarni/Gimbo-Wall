namespace GimboWall.Common.Models;

public enum FirewallMode
{
    Disabled = 0,
    BlockAll = 1,
    Ask = 2,
    Killswitch = 3
}

public enum Verdict
{
    Allow = 0,
    Block = 1,
    Ask = 2
}

public enum Direction
{
    Inbound = 0,
    Outbound = 1,
    Both = 2
}

public enum PopupDecision
{
    None = 0,
    AllowAlways,
    AllowOnce,
    BlockAlways,
    Dismiss
}

/// <summary>What decided a connection in the log. Written by name, so the order may change.</summary>
public enum LogDecision
{
    Unknown = 0,
    Rule,
    Prompt,
    Timeout,
    Mode,
    Killswitch,
    Temporary
}
