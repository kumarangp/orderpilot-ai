using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderPilot.Api.Services;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Time;

namespace OrderPilot.Tests;

// The repository is mocked with Moq, so these tests need no database and run in milliseconds.
// They check the SERVICE's own job: validation, date handling and caching.
public class OrderQueryServiceTests
{
    private static readonly DateOnly Today = new(2016, 5, 31);
    private readonly Mock<IOrderRepository> _repo = new();
    private readonly OrderQueryService _service;

    public OrderQueryServiceTests()
    {
        _repo.Setup(r => r.GetBusinessTodayAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Today);
        _service = new OrderQueryService(
            _repo.Object,
            new PeriodParser(),
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<OrderQueryService>.Instance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    [InlineData(-5)]
    public async Task TopCustomers_TopOutOfRange_ThrowsAndNeverHitsDatabase(int top)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _service.GetTopCustomersAsync("last-quarter", top, CancellationToken.None));

        _repo.Verify(r => r.GetTopCustomersAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TopCustomers_PassesParsedDateRangeToRepository()
    {
        _repo.Setup(r => r.GetTopCustomersAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), 5, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<CustomerSales> { new(1, "Tailspin Toys (Head Office)", 412_880m, 118) });

        var result = await _service.GetTopCustomersAsync("2016-Q1", 5, CancellationToken.None);

        _repo.Verify(r => r.GetTopCustomersAsync(new DateOnly(2016, 1, 1), new DateOnly(2016, 3, 31), 5, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("2016-Q1", result.Period.Label);
        Assert.Single(result.Data);
    }

    [Fact]
    public async Task SearchCustomers_SameTermTwice_HitsDatabaseOnce()
    {
        _repo.Setup(r => r.SearchCustomersAsync("tailspin", 20, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<CustomerLookup> { new(1012, "Tailspin Toys (Jessie, ND)", "(701) 555-0100", "Jessie", 8000m) });

        await _service.SearchCustomersAsync("tailspin", CancellationToken.None);
        await _service.SearchCustomersAsync("  tailspin ", CancellationToken.None);   // trimmed -> same cache key

        _repo.Verify(r => r.SearchCustomersAsync("tailspin", 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    public async Task SearchCustomers_TooShort_Throws(string name)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SearchCustomersAsync(name, CancellationToken.None));
    }

    [Fact]
    public async Task SalesSummary_NoPeriod_DefaultsToYearToDate()
    {
        _repo.Setup(r => r.GetSalesSummaryAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(new List<SalesSummaryRow>());

        var result = await _service.GetSalesSummaryAsync(null, CancellationToken.None);

        _repo.Verify(r => r.GetSalesSummaryAsync(new DateOnly(2016, 1, 1), Today, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Empty(result.Data);
    }
}
