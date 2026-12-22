namespace ViajantesTurismo.Management.Web.Tests.Components.Shared;

/// <summary>Assertions on what an option picker did with a choice it did not offer.</summary>
internal static class OptionPickerShouldExtensions
{
    /// <summary>Asserts that a forged choice reported no change and left no validation message.</summary>
    /// <param name="editContext">The edit context the picker is part of.</param>
    /// <param name="changes">The number of value changes the picker reported.</param>
    public static void ShouldHaveIgnoredTheForgedChoice(this EditContext editContext, int changes)
    {
        changes.ShouldBe(0);
        editContext.GetValidationMessages().ShouldBeEmpty();
    }
}
