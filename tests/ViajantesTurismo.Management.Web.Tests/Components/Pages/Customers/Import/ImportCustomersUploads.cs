using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>Upload steps for import page component tests.</summary>
internal static class ImportCustomersUploads
{
    /// <summary>Uploads the text as a file with the given name through the file input of the page.</summary>
    public static void UploadText(this IRenderedComponent<ImportCustomers> cut, string text, string fileName)
    {
        var file = InputFileContent.CreateFromText(text, fileName);
        cut.FindComponent<InputFile>().UploadFiles(file);
    }
}
