using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

/// <summary>Names what a test expects of a read staff directory.</summary>
internal static class StaffDirectoryAssertions
{
    /// <summary>Asserts that the directory counts the given active approvers and requires a second person only from two on.</summary>
    public static void ShouldHaveActiveApprovers(this GetStaffDirectoryDto directory, int count)
    {
        ArgumentNullException.ThrowIfNull(directory);

        directory.ActiveApproverCount.ShouldBe(count);
        directory.RequiresSecondPerson.ShouldBe(count >= 2);
    }
}
