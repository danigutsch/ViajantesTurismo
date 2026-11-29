namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>The Admin recovery action an audit record captures.</summary>
public enum BrandingRecoveryActionKind
{
    /// <summary>The Admin fenced the projection for recovery.</summary>
    Begin = 0,

    /// <summary>The Admin authorized the reseed event that ends recovery.</summary>
    AuthorizeReseed = 1
}
