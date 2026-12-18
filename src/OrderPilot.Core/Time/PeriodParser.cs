using System.Globalization;
using System.Text.RegularExpressions;
using OrderPilot.Core.Models;

namespace OrderPilot.Core.Time;

public interface IPeriodParser
{
    /// <summary>Turns "last-quarter", "2016-Q1", "2016-03", "last-30-days" ... into a date range.</summary>
    DateRange Parse(string? period, DateOnly today);
}

// Registered as TRANSIENT: tiny, stateless, cheap to create, so a new instance each time is fine.
// It has no dependencies, which also makes it trivial to unit-test (see PeriodParserTests).
public sealed partial class PeriodParser : IPeriodParser
{
    public DateRange Parse(string? period, DateOnly today)
    {
        var p = (period ?? "last-quarter").Trim().ToLowerInvariant();

        switch (p)
        {
            case "this-month":
                return Month(today.Year, today.Month, "this month", today);
            case "last-month":
                var lm = today.AddMonths(-1);
                return Month(lm.Year, lm.Month, "last month");
            case "this-quarter":
                return Quarter(today.Year, QuarterOf(today), "this quarter", today);
            case "last-quarter":
                var lq = today.AddMonths(-3);
                return Quarter(lq.Year, QuarterOf(lq), "last quarter");
            case "ytd":
            case "this-year":
                return new DateRange(new DateOnly(today.Year, 1, 1), today, $"{today.Year} year to date");
            case "last-year":
                return Year(today.Year - 1);
        }

        var m = LastNDays().Match(p);
        if (m.Success)
        {
            var days = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            if (days is < 1 or > 1095) throw new ArgumentOutOfRangeException(nameof(period), "Days must be between 1 and 1095.");
            return new DateRange(today.AddDays(-(days - 1)), today, $"last {days} days");
        }

        m = YearQuarter().Match(p);
        if (m.Success) return Quarter(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), $"{m.Groups[1].Value}-Q{m.Groups[2].Value}");

        m = YearMonth().Match(p);
        if (m.Success)
        {
            var month = int.Parse(m.Groups[2].Value);
            if (month is < 1 or > 12) throw new ArgumentException($"Invalid month in '{period}'.", nameof(period));
            return Month(int.Parse(m.Groups[1].Value), month, p);
        }

        m = YearOnly().Match(p);
        if (m.Success) return Year(int.Parse(m.Groups[1].Value));

        throw new ArgumentException(
            $"Unknown period '{period}'. Use e.g. last-quarter, this-month, last-30-days, ytd, 2016, 2016-Q1, 2016-03.",
            nameof(period));
    }

    private static int QuarterOf(DateOnly d) => (d.Month - 1) / 3 + 1;

    private static DateRange Month(int year, int month, string label, DateOnly? cap = null)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        return new DateRange(from, Min(to, cap), label);
    }

    private static DateRange Quarter(int year, int quarter, string label, DateOnly? cap = null)
    {
        var from = new DateOnly(year, (quarter - 1) * 3 + 1, 1);
        var to = from.AddMonths(3).AddDays(-1);
        return new DateRange(from, Min(to, cap), label);
    }

    private static DateRange Year(int year) => new(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), year.ToString(CultureInfo.InvariantCulture));

    private static DateOnly Min(DateOnly a, DateOnly? b) => b is { } c && c < a ? c : a;

    // Source-generated regexes: compiled at build time, faster and allocation-free.
    [GeneratedRegex(@"^last-(\d{1,4})-days$")] private static partial Regex LastNDays();
    [GeneratedRegex(@"^(\d{4})-q([1-4])$")] private static partial Regex YearQuarter();
    [GeneratedRegex(@"^(\d{4})-(\d{2})$")] private static partial Regex YearMonth();
    [GeneratedRegex(@"^(\d{4})$")] private static partial Regex YearOnly();
}
