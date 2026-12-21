namespace TranslationManagement.Api.Models;

public sealed record JobsPage(TranslationJob[] Items, int TotalCount, int Page, int PageSize);
