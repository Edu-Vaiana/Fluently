namespace TranslationManagement.Api.Services;

public enum JobStatusUpdateResult
{
    Success,
    JobNotFound,
    InvalidStatusChange,
    TranslatorNotAssigned,
    TranslatorNotFound,
    TranslatorNotCertified
}
