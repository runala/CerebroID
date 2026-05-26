using Cerebroid.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Cerebroid.Api.Services;

public sealed class ScheduledMembershipWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ScheduleOptions _options;
    private readonly ILogger<ScheduledMembershipWorker> _logger;

    public ScheduledMembershipWorker(
        IServiceProvider services,
        IOptions<ScheduleOptions> options,
        ILogger<ScheduledMembershipWorker> logger)
    {
        _services = services;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Scheduled membership worker started (poll every {Seconds}s)",
            _options.PollIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _services.CreateScope();
                var singles = scope.ServiceProvider.GetRequiredService<ScheduledMembershipService>();
                await singles.ProcessDueAsync(stoppingToken);

                var batches = scope.ServiceProvider.GetRequiredService<ScheduledMembershipBatchService>();
                await batches.ProcessDueAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error processing scheduled memberships");
            }

            await Task.Delay(TimeSpan.FromSeconds(_options.PollIntervalSeconds), stoppingToken);
        }
    }
}
