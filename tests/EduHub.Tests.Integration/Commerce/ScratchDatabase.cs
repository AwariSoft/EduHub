using EduHub.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// A throwaway LocalDB database for payment-schema tests. It is always a fresh GUID-named database,
/// so EduHub_Dev is never referenced, and it is dropped on Dispose.
/// </summary>
public sealed class ScratchDatabase : IDisposable
{
    public string ConnectionString { get; } =
        $"Server=(localdb)\\MSSQLLocalDB;Database=EduHub_Scratch_{Guid.NewGuid():N};Trusted_Connection=True;" +
        "TrustServerCertificate=True;MultipleActiveResultSets=True";

    public ApplicationDbContext CreateContext(Action<DbContextOptionsBuilder<ApplicationDbContext>>? configure = null)
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString);
        configure?.Invoke(builder);
        return new ApplicationDbContext(builder.Options);
    }

    /// <summary>Applies migrations up to <paramref name="targetMigration"/>, or to the latest when null.</summary>
    public void MigrateTo(string? targetMigration = null)
    {
        using var db = CreateContext();
        db.GetService<IMigrator>().Migrate(targetMigration);
    }

    public void Dispose()
    {
        using var db = CreateContext();
        db.Database.EnsureDeleted();
    }
}
