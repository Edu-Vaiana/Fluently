#nullable enable

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TranslationManagement.Api;
using TranslationManagement.Api.Models;
using TranslationManagement.Business;

namespace TranslationManagement.DAL;

public sealed class JobStore(AppDbContext context) : IJobStore
{
    public async Task<JobsPage> GetJobsAsync(
        TranslationJobStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = context.TranslationJobs.AsNoTracking();
        if (status is not null)
        {
            var statusName = status.Value.ToString();
            query = query.Where(job => EF.Functions.Collate(job.Status, "NOCASE") == statusName);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        var items = offset >= totalCount
            ? []
            : await query.OrderBy(job => job.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .ToArrayAsync(cancellationToken);

        return new JobsPage(items, totalCount, page, pageSize);
    }

    public JobTranslatorAssignment? GetAssignment(int jobId) =>
        context.TranslationJobs
            .Where(job => job.Id == jobId)
            .Select(job => new JobTranslatorAssignment(job.AssignedTranslatorId))
            .SingleOrDefault();

    public TranslationJob? FindJob(int jobId) =>
        context.TranslationJobs.SingleOrDefault(job => job.Id == jobId);

    public TranslatorModel? FindTranslator(int translatorId) =>
        context.Translators.SingleOrDefault(translator => translator.Id == translatorId);

    public bool TranslatorExists(int translatorId) =>
        context.Translators.Any(translator => translator.Id == translatorId);

    public void Add(TranslationJob job) => context.TranslationJobs.Add(job);

    public int SaveChanges() => context.SaveChanges();

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
        context.SaveChangesAsync(cancellationToken);
}
