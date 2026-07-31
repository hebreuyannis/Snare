using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Snare.Proxy;

public sealed class ProxyBackgroundService(
    IOptions<ProxyOptions> options,
    ILogger<ProxyBackgroundService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Proxy engine is ready, listening on :{Port}.", options.Value.Port);
        return Task.CompletedTask;
    }
}