using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RaizesDoNordeste.Infrastructure.Security;

namespace RaizesDoNordeste.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=raizes_design;Username=design;Password=design", npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AppDbContext(options, new AesGcmPersonalDataProtector(Convert.ToBase64String(new byte[32])));
    }
}
