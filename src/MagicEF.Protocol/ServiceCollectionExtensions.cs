using Microsoft.Extensions.DependencyInjection;

namespace MagicEF.Protocol;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMagicEfRepository<TInterface, TImplementation>(
        this IServiceCollection services)
        where TInterface : class
        where TImplementation : class, TInterface
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<TInterface, TImplementation>();
        return services;
    }
}

