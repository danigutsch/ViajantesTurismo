using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Security;

/// <summary>
/// Creates the Management security context for Entity Framework tooling.
/// </summary>
public sealed class ManagementSecurityDbContextFactory : IDesignTimeDbContextFactory<ManagementSecurityDbContext>
{
    /// <inheritdoc />
    public ManagementSecurityDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ManagementSecurityDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable($"ConnectionStrings__{ResourceNames.SecurityDatabase}"))
            .Options;
        return new ManagementSecurityDbContext(options);
    }
}
