namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Assertions on the message and cause an exception carries.</summary>
internal static class ExceptionAssertions
{
    /// <summary>Asserts that the exception has the given message and no cause.</summary>
    /// <param name="exception">The exception.</param>
    /// <param name="message">The expected message.</param>
    public static void ShouldCarryOnly(this Exception exception, string message)
    {
        exception.Message.ShouldBe(message);
        exception.InnerException.ShouldBeNull();
    }

    /// <summary>Asserts that the exception has the given message and wraps exactly the given cause.</summary>
    /// <param name="exception">The exception.</param>
    /// <param name="message">The expected message.</param>
    /// <param name="cause">The exception it must wrap.</param>
    public static void ShouldCarry(this Exception exception, string message, Exception cause)
    {
        exception.Message.ShouldBe(message);
        exception.InnerException.ShouldBeSameAs(cause);
    }
}
