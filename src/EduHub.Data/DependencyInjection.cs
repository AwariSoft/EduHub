using Azure.Core;
using Azure.Storage.Blobs;
using EduHub.Data.Repositories;
using EduHub.Data.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddEduHubData(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not configured. Set it with dotnet user-secrets.");

        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<Seed.IdentitySeeder>();
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

        return services.AddEduHubMediaStorage(configuration);
    }

    private static IServiceCollection AddEduHubMediaStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MediaOptions>()
            .Configure(o => configuration.GetSection(MediaOptions.Section).Bind(o));

        // Development: ConnectionString (Azurite or a dev account key from user-secrets).
        // Production: AccountUri with a TokenCredential supplied by the host (managed identity). No keys in config.
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MediaOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                return new BlobServiceClient(options.ConnectionString);
            }

            if (!string.IsNullOrWhiteSpace(options.AccountUri))
            {
                return new BlobServiceClient(new Uri(options.AccountUri), sp.GetRequiredService<TokenCredential>());
            }

            throw new InvalidOperationException(
                "Media storage is not configured. Set Media:ConnectionString (development) or Media:AccountUri (production).");
        });
        services.AddSingleton<IMediaStorage, AzureBlobMediaStorage>();
        services.AddSingleton<IInstructorDocumentStorage, AzureInstructorDocumentStorage>();

        return services;
    }
}
