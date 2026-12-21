#nullable enable

using TranslationManagement.Api.Models;

namespace TranslationManagement.Api.Services;

public static class JobStatusRules
{
    public static JobStatusUpdateResult ValidateTransition(
        string? currentStatus,
        TranslationJobStatus newStatus,
        bool hasAssignedTranslator)
    {
        var isInvalidStatusChange =
            (currentStatus == nameof(TranslationJobStatus.New) && newStatus == TranslationJobStatus.Completed) ||
            currentStatus == nameof(TranslationJobStatus.Completed) ||
            newStatus == TranslationJobStatus.New;
        if (isInvalidStatusChange)
        {
            return JobStatusUpdateResult.InvalidStatusChange;
        }

        if (RequiresTranslator(currentStatus, newStatus) && !hasAssignedTranslator)
        {
            return JobStatusUpdateResult.TranslatorNotAssigned;
        }

        return JobStatusUpdateResult.Success;
    }

    public static bool RequiresTranslator(string? currentStatus, TranslationJobStatus newStatus) =>
        currentStatus == nameof(TranslationJobStatus.New) && newStatus == TranslationJobStatus.InProgress;

    public static JobStatusUpdateResult ValidateTranslator(TranslatorModel? translator)
    {
        if (translator is null)
        {
            return JobStatusUpdateResult.TranslatorNotFound;
        }

        return translator.Status == nameof(TranslatorStatus.Certified)
            ? JobStatusUpdateResult.Success
            : JobStatusUpdateResult.TranslatorNotCertified;
    }
}
