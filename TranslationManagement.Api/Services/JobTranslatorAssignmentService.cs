#nullable enable

using System.Linq;
using TranslationManagement.Api.Models;

namespace TranslationManagement.Api.Services;

public sealed class JobTranslatorAssignmentService(AppDbContext context)
{
    public JobTranslatorAssignmentResponse? GetAssignment(int jobId)
    {
        return context.TranslationJobs
            .Where(job => job.Id == jobId)
            .Select(job => new JobTranslatorAssignmentResponse(job.AssignedTranslatorId))
            .SingleOrDefault();
    }

    public JobTranslatorAssignmentUpdateResult Assign(int jobId, int translatorId) =>
        UpdateAssignment(jobId, translatorId);

    public JobTranslatorAssignmentUpdateResult Clear(int jobId) =>
        UpdateAssignment(jobId, null);

    private JobTranslatorAssignmentUpdateResult UpdateAssignment(int jobId, int? translatorId)
    {
        var job = context.TranslationJobs.SingleOrDefault(candidate => candidate.Id == jobId);
        if (job is null)
        {
            return JobTranslatorAssignmentUpdateResult.JobNotFound;
        }

        if (job.Status != nameof(TranslationJobStatus.New))
        {
            return JobTranslatorAssignmentUpdateResult.JobNotNew;
        }

        if (translatorId.HasValue && !context.Translators.Any(translator => translator.Id == translatorId.Value))
        {
            return JobTranslatorAssignmentUpdateResult.TranslatorNotFound;
        }

        var created = job.AssignedTranslatorId is null && translatorId.HasValue;
        job.AssignedTranslatorId = translatorId;
        context.SaveChanges();
        return created ? JobTranslatorAssignmentUpdateResult.Created : JobTranslatorAssignmentUpdateResult.Success;
    }
}
