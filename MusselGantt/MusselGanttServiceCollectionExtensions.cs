namespace MusselGantt;

using Microsoft.Extensions.DependencyInjection;

public static class MusselGanttServiceCollectionExtensions
{
    public static IServiceCollection AddMusselGantt(this IServiceCollection services, Action<MusselGanttOptions>? configure = null)
    {
        var options = new MusselGanttOptions();
        configure?.Invoke(options);
        return services.AddSingleton(options);
    }
}
