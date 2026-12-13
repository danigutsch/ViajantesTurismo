namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>Ways a stored payment instruction snapshot can disagree with the sources it was approved from.</summary>
public enum InstructionSnapshotTamper
{
    /// <summary>The protected payload holds no state.</summary>
    MissingState,

    /// <summary>The state declares a schema version this release does not read.</summary>
    UnsupportedSchemaVersion,

    /// <summary>The state names another document.</summary>
    OtherDocument,

    /// <summary>The state names another revision than its row.</summary>
    OtherRevision,

    /// <summary>The state has no frozen terms.</summary>
    MissingTerms,

    /// <summary>The state has no recipient.</summary>
    MissingRecipient,

    /// <summary>The frozen terms name another booking than the row.</summary>
    TermsForOtherBooking,

    /// <summary>The frozen terms name another account than the row.</summary>
    TermsForOtherAccount,

    /// <summary>The frozen terms name another account revision than the row.</summary>
    TermsForOtherAccountRevision,

    /// <summary>The row and its state agree on a revision the document does not have.</summary>
    RowAtOtherRevision,

    /// <summary>The state names a blank creator.</summary>
    BlankCreator,

    /// <summary>The state names a creator longer than a subject identifier.</summary>
    OverlongCreator,

    /// <summary>The state was created at another instant than its frozen terms.</summary>
    CreatedAtDiffersFromTerms,

    /// <summary>The state and its terms were created at another instant than the document.</summary>
    CreatedAtDiffersFromDocument,

    /// <summary>The frozen terms no longer pass domain validation.</summary>
    InvalidTerms,

    /// <summary>The recipient no longer passes domain validation.</summary>
    InvalidRecipient,

    /// <summary>The recipient settles in another currency than the frozen terms.</summary>
    RecipientInOtherCurrency,
}
