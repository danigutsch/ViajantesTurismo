namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>Named starting states for the holds a <see cref="FakeDocumentsApiClient"/> holds.</summary>
internal static class FakeDocumentsApiHoldStates
{
    /// <summary>Adds a restraining hold that one active member can release at once and returns it.</summary>
    public static GetDocumentHoldDto AddRestrainingHold(this FakeDocumentsApiClient documents)
    {
        var hold = DocumentHoldTestData.Create();
        documents.Holds.Add(hold);
        return hold;
    }

    /// <summary>Adds a restraining hold whose release stays pending until a different active member approves it, and returns it.</summary>
    public static GetDocumentHoldDto AddHoldWhoseReleaseNeedsApproval(this FakeDocumentsApiClient documents)
    {
        var hold = documents.AddRestrainingHold();
        documents.ReleaseRequiresApproval = true;
        return hold;
    }
}
