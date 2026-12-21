using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TranslationManagement.Api.JobFiles.Models;

namespace TranslationManagement.Api.JobFiles;

public interface IJobFileReader
{
    bool CanRead(string fileName);

    Task<JobFile> ReadAsync(Stream stream, string customer, CancellationToken cancellationToken);
}
