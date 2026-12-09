using ECommerce.Services;

namespace ECommerce.BackgroundServices;

public class ExpiredOrderCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredOrderCleanupService> _logger;

    public ExpiredOrderCleanupService(IServiceScopeFactory scopeFactory, ILogger<ExpiredOrderCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();
                var count = await orderService.CancelExpiredOnlineOrdersAsync(stoppingToken);
                if (count > 0)
                {
                    _logger.LogInformation("BR-02: Auto-cancelled {Count} expired unpaid online orders.", count);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ExpiredOrderCleanupService cycle failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
        }
    }
}
