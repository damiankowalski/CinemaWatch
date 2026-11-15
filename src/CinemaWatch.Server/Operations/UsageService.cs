using CinemaWatch.Core;
using CinemaWatch.Server.Data;
using CinemaWatch.Server.Polling;
using Microsoft.EntityFrameworkCore;

namespace CinemaWatch.Server.Operations;

/// <summary>Sums of an account's usage counters over a period.</summary>
public sealed record UsageTotals(int WizardLoadings, int WizardRequests, int CheckNow, int Notifications)
{
    public static readonly UsageTotals None = new(0, 0, 0, 0);

    public bool IsEmpty => WizardLoadings == 0 && WizardRequests == 0 && CheckNow == 0 && Notifications == 0;

    public static UsageTotals Sum(IEnumerable<AccountUsageRow> rows)
    {
        int loadings = 0, requests = 0, checks = 0, notifications = 0;
        foreach (var row in rows)
        {
            loadings += row.WizardLoadings;
            requests += row.WizardRequests;
            checks += row.CheckNow;
            notifications += row.Notifications;
        }
        return new UsageTotals(loadings, requests, checks, notifications);
    }
}

/// <summary>
/// One account against its limits and its usage: profiles (all, enabled and not ended, the limit), the unique
/// screenings its active profiles watch (and how many of them other accounts watch too, so they cost nothing extra),
/// the wizard's hourly limit as it stands now (in memory), and the counters over 24 hours, 7 and 30 days.
/// </summary>
public sealed record AccountUsageLine(
    string UserId, string Email, bool Pending, DateTimeOffset CreatedAt,
    int Profiles, int ActiveProfiles, int ProfileLimit, int Screenings, int SharedScreenings,
    int WizardAvailable, int WizardCapacity,
    UsageTotals Day, UsageTotals Week, UsageTotals Month)
{
    /// <summary>The wizard's requests outside the cache that count against the account's limit now.</summary>
    public int WizardUsed => WizardCapacity - WizardAvailable;
}

public sealed record UsageOverview(DateTimeOffset Now, IReadOnlyList<AccountUsageLine> Accounts, UsageTotals Day, UsageTotals Week, UsageTotals Month);

/// <summary>A period (an hour or a Polish calendar day, its start in UTC) and its counters.</summary>
public sealed record UsagePeriod(DateTimeOffset Start, UsageTotals Totals);

public sealed record ProfileUsage(Guid Id, string Name, bool Enabled, bool Ended, int Screenings, DateTimeOffset? LastManualCheckAt, int Notifications30Days);

public sealed record AccountUsageDetail(
    DateTimeOffset Now, AccountUsageLine Line, IReadOnlyList<UsagePeriod> Hours, IReadOnlyList<UsagePeriod> Days,
    IReadOnlyList<ProfileUsage> Profiles, IReadOnlyList<NotificationRecord> Notifications);

/// <summary>
/// The "Usage and limits" tab of the operator's panel: how every account uses its limits, from account_usage, the
/// profiles and the wizard's in-memory limit. Makes no Cinema City requests.
/// </summary>
public sealed class UsageService(AppDbContext db, PollerSettings settings, AccountBudgets accountBudgets, TimeProvider time)
{
    public const int HoursShown = 24;
    public const int DaysShown = 30;
    public const int NotificationsShown = 10;

    public async Task<UsageOverview> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(cancellationToken);
        var profiles = await db.Profiles.AsNoTracking().Select(p => new ProfileRow(p.Id, p.UserId, p.Name, p.Enabled, p.EndsAt, p.Document, p.LastManualCheckAt))
            .ToListAsync(cancellationToken);
        var monthStart = now - TimeSpan.FromDays(DaysShown);
        var usage = await db.AccountUsage.AsNoTracking().Where(u => u.Hour >= AccountUsage.HourOf(monthStart)).ToListAsync(cancellationToken);
        var watchers = Watchers(profiles, now);

        var lines = users.Select(user => Line(user, profiles, usage, watchers, now)).ToList();
        return new UsageOverview(now, lines,
            UsageTotals.Sum(usage.Where(u => u.Hour >= DayStart(now))),
            UsageTotals.Sum(usage.Where(u => u.Hour >= WeekStart(now))),
            UsageTotals.Sum(usage));
    }

    /// <summary>One account hour by hour (24 hours) and day by day (30 Polish days), its profiles and latest e-mails; null for an unknown id.</summary>
    public async Task<AccountUsageDetail?> GetAccountAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return null;
        var profiles = await db.Profiles.AsNoTracking().Select(p => new ProfileRow(p.Id, p.UserId, p.Name, p.Enabled, p.EndsAt, p.Document, p.LastManualCheckAt))
            .ToListAsync(cancellationToken);
        var monthStart = now - TimeSpan.FromDays(DaysShown);
        var usage = await db.AccountUsage.AsNoTracking()
            .Where(u => u.UserId == userId && u.Hour >= AccountUsage.HourOf(monthStart)).ToListAsync(cancellationToken);
        var line = Line(user, profiles, usage, Watchers(profiles, now), now);

        var thisHour = AccountUsage.HourOf(now);
        var hours = Enumerable.Range(0, HoursShown).Select(i => thisHour - TimeSpan.FromHours(HoursShown - 1 - i))
            .Select(start => new UsagePeriod(start, UsageTotals.Sum(usage.Where(u => u.Hour == start)))).ToList();

        var today = PolishTime.FromUtc(now.UtcDateTime).Date;
        var days = Enumerable.Range(0, DaysShown).Select(i => today.AddDays(i - (DaysShown - 1)))
            .Select(day => new UsagePeriod(new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day, DateTimeKind.Unspecified), PolishTime.Zone), TimeSpan.Zero),
                UsageTotals.Sum(usage.Where(u => PolishTime.FromUtc(u.Hour.UtcDateTime).Date == day)))).ToList();

        var own = profiles.Where(p => p.UserId == userId).OrderBy(p => p.Name).ToList();
        var ownIds = own.Select(p => p.Id).ToList();
        var notifications = await db.Notifications.AsNoTracking().Where(n => ownIds.Contains(n.ProfileId) && n.CreatedAt >= monthStart)
            .OrderByDescending(n => n.CreatedAt).ToListAsync(cancellationToken);
        var profileUsage = own.Select(p => new ProfileUsage(p.Id, p.Name, p.Enabled, p.EndsAt <= now, ScreeningIds(p).Count, p.LastManualCheckAt,
            notifications.Count(n => n.ProfileId == p.Id && n.Delivered))).ToList();

        return new AccountUsageDetail(now, line, hours, days, profileUsage, notifications.Take(NotificationsShown).ToList());
    }

    private AccountUsageLine Line(AppUser user, IReadOnlyList<ProfileRow> profiles, IReadOnlyList<AccountUsageRow> usage,
        IReadOnlyDictionary<string, HashSet<string>> watchers, DateTimeOffset now)
    {
        var own = profiles.Where(p => p.UserId == user.Id).ToList();
        var active = own.Where(p => IsActive(p, now)).ToList();
        var screenings = active.SelectMany(ScreeningIds).Distinct(StringComparer.Ordinal).ToList();
        var shared = screenings.Count(id => watchers.TryGetValue(id, out var accounts) && accounts.Count > 1);
        var mine = usage.Where(u => u.UserId == user.Id).ToList();
        var capacity = settings.Poller.Wizard.AccountRequestsPerHour;
        var available = accountBudgets.Peek(user.Id) is { } bucket ? Math.Min(bucket.Available, capacity) : capacity;
        return new AccountUsageLine(user.Id, user.Email ?? "", user.IsPending, user.CreatedAt,
            own.Count, active.Count, user.MaxProfiles ?? settings.Limits.MaxProfiles, screenings.Count, shared,
            available, capacity,
            UsageTotals.Sum(mine.Where(u => u.Hour >= DayStart(now))),
            UsageTotals.Sum(mine.Where(u => u.Hour >= WeekStart(now))),
            UsageTotals.Sum(mine));
    }

    /// <summary>Screening id → the accounts whose enabled, unfinished profiles watch it.</summary>
    private static Dictionary<string, HashSet<string>> Watchers(IReadOnlyList<ProfileRow> profiles, DateTimeOffset now)
    {
        var watchers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var profile in profiles.Where(p => IsActive(p, now)))
        {
            foreach (var id in ScreeningIds(profile))
            {
                if (!watchers.TryGetValue(id, out var accounts))
                    watchers[id] = accounts = new HashSet<string>(StringComparer.Ordinal);
                accounts.Add(profile.UserId);
            }
        }
        return watchers;
    }

    private static bool IsActive(ProfileRow profile, DateTimeOffset now) => profile.Enabled && profile.EndsAt > now;

    private static IReadOnlyList<string> ScreeningIds(ProfileRow profile)
    {
        try
        {
            return ProfileStore.Parse(profile.Document).Screenings.Select(s => s.Id).ToList();
        }
        catch (Exception)
        {
            return []; // stored documents passed the import's checks; a broken one counts as watching nothing here
        }
    }

    // Hour rows whose start lies in the last 24 hours / 7 days (the current hour included).
    private static DateTimeOffset DayStart(DateTimeOffset now) => AccountUsage.HourOf(now) - TimeSpan.FromHours(23);

    private static DateTimeOffset WeekStart(DateTimeOffset now) => AccountUsage.HourOf(now) - TimeSpan.FromHours(7 * 24 - 1);

    private sealed record ProfileRow(Guid Id, string UserId, string Name, bool Enabled, DateTimeOffset EndsAt, string Document, DateTimeOffset? LastManualCheckAt);
}
