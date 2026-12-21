using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TranslationManagement.Api.Calculations;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.Models;
using TranslationManagement.Business;

namespace TranslationManagement.Api.Services;

public sealed class TranslationJobService(
    IJobStore jobs,
    IJobNotificationSender notifications,
    JobFileImporter fileImporter)
{
    public Task<JobsPage> GetJobsAsync(
        TranslationJobStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        jobs.GetJobsAsync(status, page, pageSize, cancellationToken);

    public async Task<bool> CreateJobAsync(TranslationJob job, CancellationToken cancellationToken)
    {
        job.Status = nameof(TranslationJobStatus.New);
        job.Price = PriceCalculations.Calculate(job.OriginalContent);
        jobs.Add(job);
        var success = await jobs.SaveChangesAsync(cancellationToken) > 0;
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
        var job = jobs.FindJob(jobId);
        if (job is null)
        {
            return JobStatusUpdateResult.JobNotFound;
        }

        var result = JobStatusRules.ValidateTransition(job.Status, newStatus, job.AssignedTranslatorId.HasValue);
        if (result != JobStatusUpdateResult.Success)
        {
            return result;
        }

        if (JobStatusRules.RequiresTranslator(job.Status, newStatus))
        {
            var translator = jobs.FindTranslator(translatorId);
            result = JobStatusRules.ValidateTranslator(translator);
            if (result != JobStatusUpdateResult.Success)
            {
                return result;
            }
        }

        job.Status = newStatus.ToString();
        jobs.SaveChanges();
        return JobStatusUpdateResult.Success;
    }
}
