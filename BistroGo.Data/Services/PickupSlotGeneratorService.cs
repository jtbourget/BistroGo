using BistroGo.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BistroGo.Data.Services;

/// <summary>
/// Keeps today and the next two days stocked with default pickup slots (11:00-20:00,
/// every 30 minutes, 10 orders each) on startup and on a periodic schedule so a
/// continuously running deployment stays populated across midnight.
/// </summary>
public sealed class PickupSlotGeneratorService : BackgroundService
{
    public const int DaysToStock = 3;
    public static readonly TimeOnly DefaultOpens = new(11, 0);
    public static readonly TimeOnly DefaultCloses = new(20, 0);
    public const int DefaultSlotMinutes = 30;
    public const int DefaultMaxOrders = 10;

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _time;
    private readonly ILogger<PickupSlotGeneratorService> _logger;

    public PickupSlotGeneratorService(
        IServiceScopeFactory scopeFactory,
        TimeProvider time,
        ILogger<PickupSlotGeneratorService> logger)
    {
        _scopeFactory = scopeFactory;
        _time = time;
        _logger = logger;
    }

    /// <summary>
    /// Ensures slots exist for today and the next <see cref="DaysToStock"/> - 1 days
    /// according to the configured restaurant <see cref="TimeProvider"/>.
    /// </summary>
    public static async Task EnsureUpcomingSlotsAsync(IServiceProvider services, TimeProvider time)
    {
        var slotService = services.GetRequiredService<IPickupSlotService>();
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);

        for (var i = 0; i < DaysToStock; i++)
        {
            await slotService.CreateDayAsync(new BulkSlotRequest(
                today.AddDays(i), DefaultOpens, DefaultCloses, DefaultSlotMinutes, DefaultMaxOrders));
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(RefreshInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await EnsureUpcomingSlotsAsync(scope.ServiceProvider, _time);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate upcoming pickup time slots.");
            }
        }
    }
}
