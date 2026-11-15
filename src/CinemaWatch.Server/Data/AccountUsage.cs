namespace CinemaWatch.Server.Data;

/// <summary>
/// What one account used in one hour (UTC, the start of the hour): counters only, no request details. Shown to the
/// owner in the operator's panel; kept <see cref="Polling.PollerOptions.HistoryDays"/> days and deleted with the
/// account (docs/SAAS.md §9, 15 Nov 2026).
/// </summary>
public sealed class AccountUsageRow
{
    public string UserId { get; set; } = "";

    /// <summary>The start of the hour, UTC.</summary>
    public DateTimeOffset Hour { get; set; }

    /// <summary>Wizard loadings started (one per Next or Load again that had to fetch something).</summary>
    public int WizardLoadings { get; set; }

    /// <summary>Requests the account's wizard loadings sent to Cinema City (answers from the cache are not counted).</summary>
    public int WizardRequests { get; set; }

    /// <summary>"Check now" requests accepted for the account's profiles.</summary>
    public int CheckNow { get; set; }

    /// <summary>Notification e-mails sent to the account.</summary>
    public int Notifications { get; set; }
}

/// <summary>A counter of <see cref="AccountUsageRow"/>.</summary>
public enum UsageKind
{
    WizardLoading,
    WizardRequests,
    CheckNow,
    Notification,
}
