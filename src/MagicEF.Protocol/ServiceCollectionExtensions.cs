using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MagicEF.Protocol;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMagicEfDataSession<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<IDataSession<TContext>, EfDataSession<TContext>>();
        return services;
    }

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
