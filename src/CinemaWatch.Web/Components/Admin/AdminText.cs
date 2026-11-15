using System.Globalization;
using CinemaWatch.Core;
using CinemaWatch.Server;
using CinemaWatch.Server.Data;
using CinemaWatch.Server.Operations;
using CinemaWatch.Server.Polling;
using static CinemaWatch.Core.Localizer;

namespace CinemaWatch.Web.Components.Admin;

/// <summary>Texts and small formats shared by the tabs of the operator's panel.</summary>
internal static class AdminText
{
    /// <summary>"14:32:05" today, "pon 2.11, 14:32" another day (Polish time); <paramref name="polishNow"/> decides "today".</summary>
    public static string When(DateTimeOffset utc, DateTime polishNow)
    {
        var local = PolishTime.FromUtc(utc.UtcDateTime);
        return local.Date == polishNow.Date ? local.ToString("HH:mm:ss", Culture) : local.ToString(T("ddd d.MM, HH:mm", "ddd d MMM, HH:mm"), Culture);
    }

    public static string LevelClass(HealthLevel level) => level switch
    {
        HealthLevel.Ok => "active",
        HealthLevel.Warning => "warn",
        HealthLevel.Problem => "problem",
        _ => "off",
    };

    public static string LevelText(HealthLevel level) => level switch
    {
        HealthLevel.Ok => T("działa", "working"),
        HealthLevel.Warning => T("uwaga", "attention"),
        HealthLevel.Problem => T("problem", "problem"),
        _ => T("wyłączone lub nieużywane", "off or unused"),
    };

    public static string KindText(ServiceEventKind kind) => kind switch
    {
        ServiceEventKind.PollerStarted => T("start pollera", "poller started"),
        ServiceEventKind.Blocked => T("blokada", "block"),
        ServiceEventKind.Resumed => T("koniec blokady", "block over"),
        ServiceEventKind.BudgetExhausted => T("budżet wyczerpany", "budget used up"),
        ServiceEventKind.MailFailed => T("błąd e-maila", "e-mail failed"),
        ServiceEventKind.CycleFailed => T("błąd cyklu", "cycle failed"),
        ServiceEventKind.SettingsChanged => T("zmiana ustawień", "settings changed"),
        ServiceEventKind.PausedByOperator => T("wstrzymanie", "paused"),
        ServiceEventKind.ResumedByOperator => T("wznowienie", "resumed"),
        ServiceEventKind.HeartbeatFailed => T("błąd heartbeatu", "heartbeat failed"),
        ServiceEventKind.AccountDeleted => T("usunięcie konta", "account deleted"),
        ServiceEventKind.AccountMailLimited => T("limit e-maili z hasłem", "password e-mail limit"),
        ServiceEventKind.WizardBudgetExhausted => T("budżet kreatora wyczerpany", "wizard budget used up"),
        _ => kind.ToString(),
    };

    public static string? KindClass(ServiceEventKind kind) => kind is ServiceEventKind.Blocked or ServiceEventKind.MailFailed
        or ServiceEventKind.CycleFailed or ServiceEventKind.HeartbeatFailed ? "problem" : null;

    public static bool IsSuccess(CheckLogEntry entry) =>
        entry.Status is >= 200 and < 300 && !RequestGuard.IsBlock(entry.Status.Value, entry.CfMitigated, entry.ContentType);

    /// <summary>"HTTP 200 (presentation)", "HTTP 403, cf-mitigated: challenge (seats-status)", "timeout (presentation)"</summary>
    public static string Outcome(CheckLogEntry entry) =>
        (entry.Status is { } status ? $"HTTP {status}" : entry.Error ?? T("bez odpowiedzi", "no answer"))
        + (string.IsNullOrEmpty(entry.CfMitigated) ? "" : $", cf-mitigated: {entry.CfMitigated}")
        + (entry.Status is >= 200 and < 300 && entry.ContentType == "text/html" ? ", text/html" : "")
        + $" ({entry.Endpoint})";

    public static string Bytes(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{(bytes / 1024d / 1024d).ToString("0.#", Culture)} MB",
        >= 1024 => $"{(bytes / 1024d).ToString("0", Culture)} kB",
        _ => $"{bytes} B",
    };

    /// <summary>A share in percent for a CSS width (0-100, invariant culture): used against limits and budgets.</summary>
    public static string Share(double used, double limit) =>
        (limit <= 0 ? 0 : Math.Clamp(used * 100.0 / limit, 0, 100)).ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>A meter's colour: green below 75%, amber up to 100%, red at or over the limit.</summary>
    public static string ShareClass(double used, double limit) =>
        limit <= 0 ? "" : used >= limit ? "full" : used >= limit * 0.75 ? "high" : "";
}
