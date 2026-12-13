using CinemaWatch.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace CinemaWatch.Server.Operations;

/// <summary>
/// Adds to an account's usage counters for the hour of <c>at</c>. One statement per call (an upsert), so two
/// processes or two loadings never lose a count. A failure is the caller's to log: usage counts must never stop a
/// check, a loading or an e-mail.
/// </summary>
public static class AccountUsage
{
    public static DateTimeOffset HourOf(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
    }

    public static Task AddAsync(AppDbContext db, string userId, DateTimeOffset at, UsageKind kind, int count = 1,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0)
            return Task.CompletedTask;
        var hour = HourOf(at);
        // The column comes from the enum, never from input; the values are parameters.
        return kind switch
        {
            UsageKind.WizardLoading => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO account_usage (user_id, hour, wizard_loadings, wizard_requests, check_now, notifications)
                VALUES ({userId}, {hour}, {count}, 0, 0, 0)
                ON CONFLICT (user_id, hour) DO UPDATE SET wizard_loadings = account_usage.wizard_loadings + {count}
                """, cancellationToken),
            UsageKind.WizardRequests => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO account_usage (user_id, hour, wizard_loadings, wizard_requests, check_now, notifications)
                VALUES ({userId}, {hour}, 0, {count}, 0, 0)
                ON CONFLICT (user_id, hour) DO UPDATE SET wizard_requests = account_usage.wizard_requests + {count}
                """, cancellationToken),
            UsageKind.CheckNow => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO account_usage (user_id, hour, wizard_loadings, wizard_requests, check_now, notifications)
                VALUES ({userId}, {hour}, 0, 0, {count}, 0)
                ON CONFLICT (user_id, hour) DO UPDATE SET check_now = account_usage.check_now + {count}
                """, cancellationToken),
            _ => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO account_usage (user_id, hour, wizard_loadings, wizard_requests, check_now, notifications)
                VALUES ({userId}, {hour}, 0, 0, 0, {count})
                ON CONFLICT (user_id, hour) DO UPDATE SET notifications = account_usage.notifications + {count}
                """, cancellationToken),
        };
    }
}
