using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace TranslationManagement.Web.UnitTests;

public class TranslationManagementClientTests
{
    [Fact]
    public async Task GetJobsAsync_ApiReturnsJobs_DeserializesAllJobs()
    {
        // Arrange
        using var handler = new StubHandler(
            HttpStatusCode.OK,
            """[{"id":7,"customerName":"Customer A","status":"New","originalContent":"Hello","translatedContent":"","price":1.5},{"id":8,"customerName":"Customer B","status":"Completed","originalContent":"World","translatedContent":"Mundo","price":2}]""");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var jobs = await client.GetJobsAsync(CancellationToken.None);

        // Assert
        Assert.Equal("/api/jobs/GetJobs", handler.Path);
        Assert.Collection(jobs,
            job => Assert.Equal("Customer A", job.CustomerName),
            job => Assert.Equal("Mundo", job.TranslatedContent));
    }

    [Fact]
    public async Task GetTranslatorsAsync_ApiReturnsTranslators_DeserializesAllTranslators()
    {
        // Arrange
        using var handler = new StubHandler(
            HttpStatusCode.OK,
            """[{"id":3,"name":"Ana","hourlyRate":"25","status":"Certified"},{"id":4,"name":"Sam","hourlyRate":"30","status":"Applicant"}]""");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var translators = await client.GetTranslatorsAsync(CancellationToken.None);

        // Assert
        Assert.Equal("/api/TranslatorsManagement/GetTranslators", handler.Path);
        Assert.Collection(translators,
            translator => Assert.Equal("Ana", translator.Name),
            translator => Assert.Equal("30", translator.HourlyRate));
    }

    [Fact]
    public async Task GetJobsAsync_ApiReturnsEmptyList_ReturnsEmptyList()
    {
        // Arrange
        using var handler = new StubHandler(HttpStatusCode.OK, "[]");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var jobs = await client.GetJobsAsync(CancellationToken.None);

        // Assert
        Assert.Empty(jobs);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("invalid json")]
    public async Task GetTranslatorsAsync_ApiReturnsInvalidList_ThrowsJsonException(string response)
    {
        // Arrange
        using var handler = new StubHandler(HttpStatusCode.OK, response);
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var exception = await Record.ExceptionAsync(() => client.GetTranslatorsAsync(CancellationToken.None));

        // Assert
        Assert.IsType<JsonException>(exception);
    }

    [Fact]
    public async Task GetTranslatorsAsync_ApiReturnsError_ThrowsHttpRequestException()
    {
        // Arrange
        using var handler = new StubHandler(HttpStatusCode.InternalServerError, "{}");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var exception = await Record.ExceptionAsync(() => client.GetTranslatorsAsync(CancellationToken.None));

        // Assert
        Assert.IsType<HttpRequestException>(exception);
    }

    private static HttpClient CreateHttpClient(StubHandler handler) =>
        new(handler) { BaseAddress = new Uri("http://localhost/") };

    private sealed class StubHandler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public string? Path { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json")
            });
        }
    }
}
