using Dapper;
using Starward.Core;
using Starward.Linux.Data;

namespace Starward.Linux.PlayTime;

/// <summary>One recorded play session.</summary>
public sealed record PlaySession(GameBiz Biz, int Pid, DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
}

/// <summary>Play time rolled up per game.</summary>
public sealed record PlayTimeTotal(GameBiz Biz, TimeSpan Total, int Sessions, DateTimeOffset? LastPlayed);

/// <summary>
/// Records play sessions into the upstream <c>PlayTimeStats</c> table and answers time queries.
/// </summary>
/// <remarks>
/// <para>
/// The Windows build watches cursor movement and window focus to decide whether the player is
/// actually there; on Linux the session is the game process lifetime, which is the same contract
/// the run-time layer already uses (a session starts when the game process appears and ends when the
/// last process of the prefix disappears).
/// </para>
/// <para>
/// Sessions are written once at close, not sampled per second: a crash therefore loses at most the
/// current session, and the table stays small. <c>PlayTimeStats</c> is the source of truth; a
/// <c>PlayTimeItem</c> row is added per transition so the raw log exists in the same shape as upstream.
/// </para>
/// </remarks>
public sealed class PlayTimeService
{
    /// <summary>Type 0 is an ordinary session; upstream uses other values for scripted ones.</summary>
    private const int SessionType = 0;

    /// <summary>PlayTimeState.Started in the Windows build.</summary>
    private const int StateStarted = 1;

    /// <summary>PlayTimeState.Stopped in the Windows build.</summary>
    private const int StateStopped = 4;

    /// <summary>Sessions shorter than this are noise from probes and launchers, not play time.</summary>
    public TimeSpan MinimumSession { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Hour of day (0-23) at which a play day begins; 4 means a session at 03:30 belongs to the
    /// previous day, which is how miHoYo resets its own counters. A session crossing the boundary is
    /// split between the two days rather than credited to the day it began.
    /// </summary>
    public int DayStartHour { get; init; }

    /// <summary>Record a finished session. Returns null when it was too short to count.</summary>
    public PlaySession? Record(GameBiz biz, int pid, DateTimeOffset start, DateTimeOffset end, string? message = null)
    {
        var session = new PlaySession(biz, pid, start, end);
        if (session.Duration < MinimumSession)
        {
            return null;
        }

        long startUnix = start.ToUnixTimeSeconds();
        long endUnix = end.ToUnixTimeSeconds();
        using var con = StarwardDatabase.CreateConnection();
        using var transaction = con.BeginTransaction();

        con.Execute("""
            INSERT OR REPLACE INTO PlayTimeStats (GameBiz, Pid, StartTime, EndTime, Interruption, Type)
            VALUES (@GameBiz, @Pid, @StartTime, @EndTime, 0, @Type);
            """, new
        {
            GameBiz = biz.Value,
            Pid = pid,
            StartTime = startUnix,
            EndTime = endUnix,
            Type = SessionType,
        }, transaction);

        foreach (var (state, stamp) in new[] { (StateStarted, startUnix), (StateStopped, endUnix) })
        {
            con.Execute("""
                INSERT OR REPLACE INTO PlayTimeItem (TimeStamp, GameBiz, Pid, State, CursorPos, Message)
                VALUES (@TimeStamp, @GameBiz, @Pid, @State, 0, @Message);
                """, new
            {
                TimeStamp = stamp,
                GameBiz = biz.Value,
                Pid = pid,
                State = state,
                Message = message,
            }, transaction);
        }

        transaction.Commit();
        Logger.Info($"play time {biz.Value} pid={pid} {session.Duration.TotalMinutes:F1} min");
        return session;
    }

    /// <summary>Total time and session count per game, longest first.</summary>
    public IReadOnlyList<PlayTimeTotal> Totals()
    {
        using var con = StarwardDatabase.CreateConnection();
        var rows = con.Query<TotalRow>("""
            SELECT GameBiz, SUM(EndTime - StartTime) AS Seconds, COUNT(*) AS Sessions, MAX(EndTime) AS LastPlayed
            FROM PlayTimeStats GROUP BY GameBiz ORDER BY Seconds DESC;
            """).AsList();

        return rows.Select(row => new PlayTimeTotal(
            new GameBiz(row.GameBiz),
            TimeSpan.FromSeconds(row.Seconds),
            row.Sessions,
            row.LastPlayed is null ? null : DateTimeOffset.FromUnixTimeSeconds(row.LastPlayed!.Value))).ToList();
    }

    /// <summary>Sessions of one game, newest first.</summary>
    public IReadOnlyList<PlaySession> Sessions(GameBiz biz, int limit = 50)
    {
        using var con = StarwardDatabase.CreateConnection();
        var rows = con.Query<SessionRow>("""
            SELECT Pid, StartTime, EndTime FROM PlayTimeStats
            WHERE GameBiz = @biz ORDER BY StartTime DESC LIMIT @limit;
            """, new { biz = biz.Value, limit }).AsList();

        return rows.Select(row => new PlaySession(
            biz, row.Pid,
            DateTimeOffset.FromUnixTimeSeconds(row.StartTime),
            DateTimeOffset.FromUnixTimeSeconds(row.EndTime))).ToList();
    }

    /// <summary>Seconds per play day (local time) for the last <paramref name="days"/> days.</summary>
    public IReadOnlyList<(DateOnly Day, TimeSpan Total)> DailyTotals(GameBiz biz, int days = 30, DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;
        var sessions = Sessions(biz, limit: 10_000);
        var byDay = new Dictionary<DateOnly, TimeSpan>();
        // Taking the date after subtracting the start hour is what moves a 03:30 session onto the
        // previous day; adding it would do the opposite.
        int shift = DayStartHour is >= 0 and <= 23 ? -DayStartHour : 0;

        foreach (var session in sessions)
        {
            // Shifting both ends then walking day by day is how upstream credits a session that
            // crosses the boundary: each slice goes to the day it belongs to.
            var start = session.Start.LocalDateTime.AddHours(shift);
            var end = session.End.LocalDateTime.AddHours(shift);
            for (var cursor = start; cursor < end;)
            {
                var boundary = cursor.Date.AddDays(1);
                var sliceEnd = end < boundary ? end : boundary;
                var day = DateOnly.FromDateTime(cursor);
                byDay[day] = byDay.GetValueOrDefault(day) + (sliceEnd - cursor);
                cursor = sliceEnd;
            }
        }

        var result = new List<(DateOnly, TimeSpan)>();
        var today = DateOnly.FromDateTime(current.LocalDateTime.AddHours(shift));
        for (int i = days - 1; i >= 0; i--)
        {
            var day = today.AddDays(-i);
            result.Add((day, byDay.GetValueOrDefault(day, TimeSpan.Zero)));
        }

        return result;
    }

    private sealed class TotalRow
    {
        public string GameBiz { get; set; } = "";
        public long Seconds { get; set; }
        public int Sessions { get; set; }
        public long? LastPlayed { get; set; }
    }

    private sealed class SessionRow
    {
        public int Pid { get; set; }
        public long StartTime { get; set; }
        public long EndTime { get; set; }
    }
}
