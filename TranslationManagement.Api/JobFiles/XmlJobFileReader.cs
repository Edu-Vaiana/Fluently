using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using TranslationManagement.Api.JobFiles.Models;

namespace TranslationManagement.Api.JobFiles;

public sealed class XmlJobFileReader : IJobFileReader
{
    public bool CanRead(string fileName) => fileName.EndsWith(".xml");

    public async Task<JobFile> ReadAsync(Stream stream, string customer, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        var document = XDocument.Parse(await reader.ReadToEndAsync(cancellationToken));
        var content = document.Root.Element("Content").Value;
        var fileCustomer = document.Root.Element("Customer").Value.Trim();
        return new JobFile(content, fileCustomer);
    }
}
