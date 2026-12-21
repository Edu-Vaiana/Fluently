using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TranslationManagement.Api.Calculations;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.Models;
using TranslationManagement.Api.Notifications;

namespace TranslationManagement.Api.Services;

public sealed class TranslationJobService(
    AppDbContext context,
    JobNotificationSender notifications,
    JobFileImporter fileImporter)
{
    public async Task<JobsPage> GetJobsAsync(GetJobsRequest request, CancellationToken cancellationToken)
    {
        var query = context.TranslationJobs.AsNoTracking();
        if (request.Status is not null)
        {
            var status = request.Status.Value.ToString();
            query = query.Where(job => EF.Functions.Collate(job.Status, "NOCASE") == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = ((long)request.Page - 1) * request.PageSize;
        var items = offset >= totalCount
            ? []
            : await query.OrderBy(job => job.Id)
                .Skip((int)offset)
                .Take(request.PageSize)
                .ToArrayAsync(cancellationToken);

        return new JobsPage(items, totalCount, request.Page, request.PageSize);
    }

    public async Task<bool> CreateJobAsync(TranslationJob job, CancellationToken cancellationToken)
    {
        job.Status = nameof(TranslationJobStatus.New);
        job.Price = PriceCalculations.Calculate(job.OriginalContent);
        context.TranslationJobs.Add(job);
        var success = await context.SaveChangesAsync(cancellationToken) > 0;
        if (success)
        {
            await notifications.SendAsync(job.Id, cancellationToken);
        }

        return success;
    }

    public async Task<bool> CreateJobWithFileAsync(
        Stream file,
        string fileName,
        string customer,
        CancellationToken cancellationToken)
    {
        using var stream = file;
        var jobFile = await fileImporter.ReadAsync(stream, fileName, customer, cancellationToken);

        var newJob = new TranslationJob
        {
            OriginalContent = jobFile.Content,
            TranslatedContent = "",
            CustomerName = jobFile.Customer,
        };

        return await CreateJobAsync(newJob, cancellationToken);
    }

    public JobStatusUpdateResult UpdateJobStatus(int jobId, int translatorId, TranslationJobStatus newStatus)
    {
        var job = context.TranslationJobs.SingleOrDefault(j => j.Id == jobId);
        if (job is null)
        {
            return JobStatusUpdateResult.JobNotFound;
        }

        bool isInvalidStatusChange = (job.Status == nameof(TranslationJobStatus.New) && newStatus == TranslationJobStatus.Completed) ||
                                     job.Status == nameof(TranslationJobStatus.Completed) || newStatus == TranslationJobStatus.New;
        if (isInvalidStatusChange)
        {
            return JobStatusUpdateResult.InvalidStatusChange;
        }

        if (job.Status == nameof(TranslationJobStatus.New) && newStatus == TranslationJobStatus.InProgress)
        {
            if (job.AssignedTranslatorId is null)
            {
                return JobStatusUpdateResult.TranslatorNotAssigned;
            }

            var translator = context.Translators.SingleOrDefault(t => t.Id == translatorId);
            if (translator is null)
            {
                return JobStatusUpdateResult.TranslatorNotFound;
            }

            if (translator.Status != nameof(TranslatorStatus.Certified))
            {
                return JobStatusUpdateResult.TranslatorNotCertified;
            }
        }

        job.Status = newStatus.ToString();
        context.SaveChanges();
        return JobStatusUpdateResult.Success;
    }
}
