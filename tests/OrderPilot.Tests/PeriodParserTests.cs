using OrderPilot.Core.Time;

namespace OrderPilot.Tests;

// Pure logic, no database: the fastest and most valuable kind of unit test.
public class PeriodParserTests
{
    private static readonly DateOnly Today = new(2016, 5, 31);   // latest order date in WideWorldImporters
    private readonly PeriodParser _parser = new();

    [Theory]
    [InlineData("last-quarter",  "2016-01-01", "2016-03-31")]
    [InlineData("this-quarter",  "2016-04-01", "2016-05-31")]   // capped at today
    [InlineData("last-month",    "2016-04-01", "2016-04-30")]
    [InlineData("this-month",    "2016-05-01", "2016-05-31")]
    [InlineData("last-30-days",  "2016-05-02", "2016-05-31")]
    [InlineData("ytd",           "2016-01-01", "2016-05-31")]
    [InlineData("last-year",     "2015-01-01", "2015-12-31")]
    [InlineData("2015",          "2015-01-01", "2015-12-31")]
    [InlineData("2015-Q4",       "2015-10-01", "2015-12-31")]
    [InlineData("2016-02",       "2016-02-01", "2016-02-29")]   // leap year
    [InlineData("  LAST-Quarter ", "2016-01-01", "2016-03-31")] // trimmed, case-insensitive
    public void Parse_ReturnsExpectedRange(string period, string from, string to)
    {
        var range = _parser.Parse(period, Today);

        Assert.Equal(DateOnly.Parse(from), range.From);
        Assert.Equal(DateOnly.Parse(to), range.To);
    }

    [Fact]
    public void Parse_Null_DefaultsToLastQuarter()
    {
        var range = _parser.Parse(null, Today);
        Assert.Equal(new DateOnly(2016, 1, 1), range.From);
    }

    [Theory]
    [InlineData("next-week")]
    [InlineData("2016-13")]
    [InlineData("2016-Q5")]
    [InlineData("last-0-days")]
    [InlineData("'; DROP TABLE Sales.Orders; --")]
    public void Parse_InvalidInput_Throws(string period)
    {
        Assert.ThrowsAny<ArgumentException>(() => _parser.Parse(period, Today));
    }
}
