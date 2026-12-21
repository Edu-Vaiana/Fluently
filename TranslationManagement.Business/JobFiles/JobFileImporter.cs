using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TranslationManagement.Api.JobFiles.Models;

namespace TranslationManagement.Api.JobFiles;

public sealed class JobFileImporter(IEnumerable<IJobFileReader> readers)
{
    public async Task<JobFile> ReadAsync(
        Stream stream,
        string fileName,
        string customer,
        CancellationToken cancellationToken)
    {
        var reader = readers.SingleOrDefault(candidate => candidate.CanRead(fileName))
            ?? throw new NotSupportedException("unsupported file");

        return await reader.ReadAsync(stream, customer, cancellationToken);
    }
}
