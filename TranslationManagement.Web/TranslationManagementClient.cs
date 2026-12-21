using System.Net.Http.Json;
using System.Text.Json;

namespace TranslationManagement.Web;

public sealed class TranslationManagementClient(HttpClient client)
{
    public async Task<JobsPage> GetJobsAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var path = FormattableString.Invariant($"api/jobs/GetJobs?page={page}&pageSize={pageSize}");
        if (!string.IsNullOrEmpty(status))
        {
            path += $"&status={Uri.EscapeDataString(status)}";
        }

        var result = await client.GetFromJsonAsync<JobsPage>(path, cancellationToken);
        if (result?.Items is null)
        {
            throw new JsonException("The API returned no jobs page.");
        }

        return result;
    }

    public async Task<Translator[]> GetTranslatorsAsync(CancellationToken cancellationToken) =>
        await client.GetFromJsonAsync<Translator[]>(
            "api/TranslatorsManagement/GetTranslators",
            cancellationToken)
        ?? throw new JsonException("The API returned no translators list.");
}

public sealed record TranslationJob(
    int Id,
    string CustomerName,
    string Status,
    string OriginalContent,
    string TranslatedContent,
    double Price);

public sealed record JobsPage(TranslationJob[] Items, int TotalCount, int Page, int PageSize);

public sealed record Translator(int Id, string Name, string HourlyRate, string Status);
