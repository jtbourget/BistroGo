using BistroGo.Core.Enumerations;
using BistroGo.Core.Interfaces;
using BistroGo.Core.Models;
using BistroGo.Core.Scheduling;
using BistroGo.Data.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace BistroGo.Tests;

public class PickupSlotGeneratorTests
{
    private sealed class ZonedFixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;
        private readonly TimeZoneInfo _zone;

        public ZonedFixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo zone)
        {
            _utcNow = utcNow;
            _zone = zone;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
        public override TimeZoneInfo LocalTimeZone => _zone;
    }

    [Fact]
    public void RestaurantTimeProvider_ResolvesChicagoAndKeepsEveningSlotsBookable()
    {
        var chicago = RestaurantTimeProvider.ResolveTimeZone("America/Chicago");
        var provider = new RestaurantTimeProvider(chicago);

        // 23:52 UTC on Nov 28, 2026 is 17:52 CST on Nov 28, 2026.
        var clock = new ZonedFixedTimeProvider(
            new DateTimeOffset(2026, 11, 28, 23, 52, 0, TimeSpan.Zero),
            provider.LocalTimeZone);

        var eveningSlot = new PickupTimeSlot
        {
            SlotDate = new DateOnly(2026, 11, 28),
            StartTime = new TimeOnly(18, 30),
            EndTime = new TimeOnly(19, 0),
            MaxOrders = 10
        };

        Assert.True(PickupSlotRules.IsBookable(eveningSlot, clock.GetLocalNow().DateTime, TimeSpan.FromMinutes(15)));
    }

    [Fact]
    public void RestaurantTimeProvider_WhenZoneUnknown_FallsBackToSystemLocal()
    {
        Assert.Equal(TimeZoneInfo.Local, RestaurantTimeProvider.ResolveTimeZone(null));
        Assert.Equal(TimeZoneInfo.Local, RestaurantTimeProvider.ResolveTimeZone("Invalid/Zone_Id"));
    }

    [Fact]
    public async Task EnsureUpcomingSlotsAsync_StocksThreeDaysUsingRestaurantLocalDate()
    {
        var slotService = Substitute.For<IPickupSlotService>();
        slotService.CreateDayAsync(Arg.Any<BulkSlotRequest>())
            .Returns(new BulkSlotOutcome(BulkSlotResult.Created, Array.Empty<PickupTimeSlot>(), 0));

        var services = new ServiceCollection()
            .AddSingleton(slotService)
            .BuildServiceProvider();

        // 01:00 UTC on Nov 29 is still 19:00 CST on Nov 28 in America/Chicago.
        var chicago = RestaurantTimeProvider.ResolveTimeZone("America/Chicago");
        var clock = new ZonedFixedTimeProvider(
            new DateTimeOffset(2026, 11, 29, 1, 0, 0, TimeSpan.Zero),
            chicago);

        await PickupSlotGeneratorService.EnsureUpcomingSlotsAsync(services, clock);

        await slotService.Received(1).CreateDayAsync(Arg.Is<BulkSlotRequest>(r => r.Date == new DateOnly(2026, 11, 28)));
        await slotService.Received(1).CreateDayAsync(Arg.Is<BulkSlotRequest>(r => r.Date == new DateOnly(2026, 11, 29)));
        await slotService.Received(1).CreateDayAsync(Arg.Is<BulkSlotRequest>(r => r.Date == new DateOnly(2026, 11, 30)));
    }
}
