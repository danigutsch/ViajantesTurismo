namespace ViajantesTurismo.MigrationService;

/// <summary>
/// Reports that a database is not at the state the governed executor is expected to have prepared for this release.
/// </summary>
internal sealed class GovernedSchemaStateException : Exception
{
    private const string DefaultMessage =
        "A database is not at the schema state this release expects. Run the governed migration executor before starting it.";

    /// <summary>Creates the exception with its fixed message.</summary>
    public GovernedSchemaStateException()
        : base(DefaultMessage)
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public GovernedSchemaStateException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and its cause.</summary>
    public GovernedSchemaStateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
