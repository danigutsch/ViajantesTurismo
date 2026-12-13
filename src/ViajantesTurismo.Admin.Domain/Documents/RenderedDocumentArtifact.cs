namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The rendered bytes of a document revision, with the renderer that produced them.</summary>
public sealed class RenderedDocumentArtifact
{
    /// <summary>Creates a rendered artifact.</summary>
    /// <param name="content">The rendered bytes.</param>
    /// <param name="rendererVersion">The build identities of the renderer that produced the bytes.</param>
    public RenderedDocumentArtifact(byte[] content, string rendererVersion)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(rendererVersion);

        Content = content;
        RendererVersion = rendererVersion;
    }

    /// <summary>Gets the rendered bytes.</summary>
    internal byte[] Content
    {
        get;
    }

    /// <summary>Gets the build identities of the renderer that produced the bytes.</summary>
    internal string RendererVersion
    {
        get;
    }
}
