using System.ComponentModel.DataAnnotations;

namespace TranslationManagement.Api.Models;

public sealed class GetJobsRequest
{
    [EnumDataType(typeof(TranslationJobStatus))]
    public TranslationJobStatus? Status { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
}
