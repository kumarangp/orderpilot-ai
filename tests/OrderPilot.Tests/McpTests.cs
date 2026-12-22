using System.Net;
using Microsoft.Extensions.Caching.Memory;
using OrderPilot.Api.Mcp;
using OrderPilot.Core.Models;

namespace OrderPilot.Tests;

// Day 7: who may call the MCP endpoint, and the preview -> create handshake.
public class McpAccessTests
{
    [Fact]
    public void NoKey_OnlyThisComputerMayCall()
    {
        Assert.True(McpAccess.IsAllowed(null, null, IPAddress.Loopback));
        Assert.True(McpAccess.IsAllowed("", null, IPAddress.IPv6Loopback));
        Assert.False(McpAccess.IsAllowed(null, null, IPAddress.Parse("192.168.1.20")));
        Assert.False(McpAccess.IsAllowed(null, null, null));
    }

    [Fact]
    public void WithKey_TheRightBearerKeyIsNeeded_FromAnywhere()
    {
        const string key = "s3cret-key";
        Assert.True(McpAccess.IsAllowed(key, "Bearer s3cret-key", IPAddress.Parse("172.18.0.1")));
        Assert.True(McpAccess.IsAllowed(key, "bearer s3cret-key", IPAddress.Parse("172.18.0.1")));
        Assert.False(McpAccess.IsAllowed(key, "Bearer wrong", IPAddress.Loopback));
        Assert.False(McpAccess.IsAllowed(key, null, IPAddress.Loopback));      // the key applies to localhost too
        Assert.False(McpAccess.IsAllowed(key, "s3cret-key", IPAddress.Loopback)); // missing "Bearer "
    }
}

public class McpOrderPreviewsTests
{
    private static McpOrderPreviews NewStore() => new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void Preview_IsFoundByItsToken_WhichIsAlsoTheIdempotencyKey()
    {
        var store = NewStore();
        var token = store.Save(1, "TT-4471", new DateOnly(2026, 12, 28), [new OrderLineRequest(3, 20)]);

        var request = store.Find(token);

        Assert.NotNull(request);
        Assert.Equal(token, request.IdempotencyKey);     // create_order twice = same order, no duplicate
        Assert.Equal("AI", request.Source);
        Assert.Equal(20, request.Lines[0].Quantity);
        Assert.Same(request, store.Find(token));          // still there for a retry
    }

    [Fact]
    public void UnknownToken_FindsNothing() => Assert.Null(NewStore().Find(Guid.NewGuid()));

    [Fact]
    public void Change_IsRememberedUntilApplied_ThenARetryCanSeeItWasApplied()
    {
        var store = NewStore();
        var token = store.SaveChange(73652, new UpdateOrderRequest("AAAAAAAAB9E=", null, new DateOnly(2027, 1, 1), [new OrderLineRequest(225, 2)]));

        var pending = store.FindChange(token)!;
        pending.Applied = new UpdatedOrder(73652, 2080m, "AAAAAAAAB+I=");

        Assert.Equal(73652, store.FindChange(token)!.Applied!.OrderId);
        Assert.Null(store.FindChange(Guid.NewGuid()));
    }
}
