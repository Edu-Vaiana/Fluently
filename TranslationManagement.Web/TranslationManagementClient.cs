using System.Net.Http.Json;
using System.Text.Json;

namespace TranslationManagement.Web;

public sealed class TranslationManagementClient(HttpClient client)
{
    public async Task<TranslationJob[]> GetJobsAsync(CancellationToken cancellationToken) =>
        await client.GetFromJsonAsync<TranslationJob[]>("api/jobs/GetJobs", cancellationToken)
        ?? throw new JsonException("The API returned no jobs list.");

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

public sealed record Translator(int Id, string Name, string HourlyRate, string Status);
