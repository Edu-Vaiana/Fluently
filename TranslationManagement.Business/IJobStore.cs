#nullable enable

using System.Threading;
using System.Threading.Tasks;
using TranslationManagement.Api.Models;

namespace TranslationManagement.Business;

public interface IJobStore
{
    Task<JobsPage> GetJobsAsync(TranslationJobStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    JobTranslatorAssignment? GetAssignment(int jobId);
    TranslationJob? FindJob(int jobId);
    TranslatorModel? FindTranslator(int translatorId);
    bool TranslatorExists(int translatorId);
    void Add(TranslationJob job);
    int SaveChanges();
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
