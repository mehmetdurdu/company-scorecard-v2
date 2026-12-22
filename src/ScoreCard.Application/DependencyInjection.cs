using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ScoreCard.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<Abstractions.IOrganizationClock, Abstractions.OrganizationClock>();
        return services;
    }
}
