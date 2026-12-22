namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Assertions on the data row that the import committed.</summary>
internal static class CommittedRowShouldExtensions
{
    /// <summary>Asserts the row has the first name of the incoming file and the last name of the existing customer.</summary>
    public static void ShouldKeepIncomingFirstNameAndExistingLastName(this IReadOnlyDictionary<string, string> committedValues)
    {
        committedValues["FirstName"].ShouldBe("IncomingFirst");
        committedValues["LastName"].ShouldBe("ExistingLast");
    }
}
