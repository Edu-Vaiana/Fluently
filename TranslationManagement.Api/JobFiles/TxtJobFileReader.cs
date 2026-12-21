using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TranslationManagement.Api.JobFiles.Models;

namespace TranslationManagement.Api.JobFiles;

public sealed class TxtJobFileReader : IJobFileReader
{
    public bool CanRead(string fileName) => fileName.EndsWith(".txt");

    public async Task<JobFile> ReadAsync(Stream stream, string customer, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        var content = await reader.ReadToEndAsync(cancellationToken);
        return new JobFile(content, customer);
    }
}
