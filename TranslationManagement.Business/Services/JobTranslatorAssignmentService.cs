#nullable enable

using TranslationManagement.Api.Models;
using TranslationManagement.Business;

namespace TranslationManagement.Api.Services;

public sealed class JobTranslatorAssignmentService(IJobStore jobs)
{
    public JobTranslatorAssignment? GetAssignment(int jobId) => jobs.GetAssignment(jobId);

    public JobTranslatorAssignmentUpdateResult Assign(int jobId, int translatorId) =>
        UpdateAssignment(jobId, translatorId);

    public JobTranslatorAssignmentUpdateResult Clear(int jobId) =>
        UpdateAssignment(jobId, null);

    private JobTranslatorAssignmentUpdateResult UpdateAssignment(int jobId, int? translatorId)
    {
        var job = jobs.FindJob(jobId);
        if (job is null)
        {
            return JobTranslatorAssignmentUpdateResult.JobNotFound;
        }

        if (job.Status != nameof(TranslationJobStatus.New))
        {
            return JobTranslatorAssignmentUpdateResult.JobNotNew;
        }

        if (translatorId.HasValue && !jobs.TranslatorExists(translatorId.Value))
        {
            return JobTranslatorAssignmentUpdateResult.TranslatorNotFound;
        }

        var created = job.AssignedTranslatorId is null && translatorId.HasValue;
        job.AssignedTranslatorId = translatorId;
        jobs.SaveChanges();
        return created ? JobTranslatorAssignmentUpdateResult.Created : JobTranslatorAssignmentUpdateResult.Success;
    }
}
