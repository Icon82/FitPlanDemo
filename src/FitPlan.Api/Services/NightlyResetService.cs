using FitPlan.Api.Domain;
using FitPlan.Api.Data;

namespace FitPlan.Api.Services;

public class DemoOptions
{
    public const string Section = "Demo";
    /// <summary>Se true, ogni notte il database viene riportato ai dati di esempio.</summary>
    public bool NightlyReset { get; set; } = true;
    /// <summary>Ora locale (Europe/Rome) del reset.</summary>
    public int ResetHour { get; set; } = 3;
}

/// <summary>Riporta la demo ai dati iniziali ogni notte, così chiunque la prova trova uno stato pulito.</summary>
public class NightlyResetService(IServiceScopeFactory scopes, Microsoft.Extensions.Options.IOptions<DemoOptions> options,
    TimeProvider clock, ILogger<NightlyResetService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.NightlyReset) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = DelayUntilNext(clock.GetUtcNow(), options.Value.ResetHour);
            log.LogInformation("Prossimo reset dei dati demo tra {Delay}", delay);
            try { await Task.Delay(delay, clock, stoppingToken); }
            catch (OperationCanceledException) { return; }

            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DemoSeeder>().ResetAsync();
            }
            catch (Exception ex) { log.LogError(ex, "Reset notturno fallito"); }
        }
    }

    public static TimeSpan DelayUntilNext(DateTimeOffset utcNow, int hour)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, DemoClock.Rome);
        var next = new DateTime(local.Year, local.Month, local.Day, hour, 0, 0, DateTimeKind.Unspecified);
        if (next <= local.DateTime) next = next.AddDays(1);
        var nextOffset = DemoClock.Rome.GetUtcOffset(next);
        return new DateTimeOffset(next, nextOffset) - utcNow;
    }
}
