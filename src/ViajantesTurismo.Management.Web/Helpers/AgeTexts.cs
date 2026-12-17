using SharedKernel.Blazor;

namespace ViajantesTurismo.Management.Web.Helpers;

/// <summary>Says what an age shows when its timestamp is missing.</summary>
internal static class AgeTexts
{
    private static readonly ElapsedAgeTexts None = new() { Missing = "None" };
    private static readonly ElapsedAgeTexts Unavailable = new();

    /// <summary>Returns the texts of an age whose timestamp is missing because nothing is waiting, or because it could not be read.</summary>
    /// <param name="nothingWaiting">Whether nothing is waiting, so no timestamp exists.</param>
    public static ElapsedAgeTexts WhenMissing(bool nothingWaiting) => nothingWaiting ? None : Unavailable;
}
