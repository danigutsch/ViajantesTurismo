using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Assertions on the PostgreSQL error a database constraint raised.</summary>
internal static class PostgresExceptionShouldExtensions
{
    /// <summary>Asserts that the error is the violation of the named check constraint.</summary>
    public static void ShouldBeCheckViolation(this PostgresException error, string constraintName)
    {
        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        error.ConstraintName.ShouldBe(constraintName);
    }

    /// <summary>Asserts that the error is the violation of the named unique constraint or index.</summary>
    public static void ShouldBeUniqueViolation(this PostgresException error, string constraintName)
    {
        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        error.ConstraintName.ShouldBe(constraintName);
    }
}
