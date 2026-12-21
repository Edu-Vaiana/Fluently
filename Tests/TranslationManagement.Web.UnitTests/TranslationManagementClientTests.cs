using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace TranslationManagement.Web.UnitTests;

public class TranslationManagementClientTests
{
    [Fact]
    public async Task GetJobsAsync_FilterAndPageRequested_SendsQueryAndDeserializesPage()
    {
        // Arrange
        using var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"items":[{"id":7,"customerName":"Customer A","status":"New","originalContent":"Hello","translatedContent":"","price":1.5},{"id":8,"customerName":"Customer B","status":"Completed","originalContent":"World","translatedContent":"Mundo","price":2}],"totalCount":12,"page":2,"pageSize":10}""");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var result = await client.GetJobsAsync("New", 2, 10, CancellationToken.None);

        // Assert
        Assert.Equal("/api/jobs/GetJobs", handler.Path);
        Assert.Equal("?page=2&pageSize=10&status=New", handler.Query);
        Assert.Equal(12, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Collection(result.Items,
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
        using var handler = new StubHandler(HttpStatusCode.OK, """{"items":[],"totalCount":0,"page":1,"pageSize":10}""");
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var result = await client.GetJobsAsync(null, 1, 10, CancellationToken.None);

        // Assert
        Assert.Equal("?page=1&pageSize=10", handler.Query);
        Assert.Empty(result.Items);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("invalid json")]
    public async Task GetJobsAsync_ApiReturnsInvalidPage_ThrowsJsonException(string response)
    {
        // Arrange
        using var handler = new StubHandler(HttpStatusCode.OK, response);
        using var httpClient = CreateHttpClient(handler);
        var client = new TranslationManagementClient(httpClient);

        // Act
        var exception = await Record.ExceptionAsync(() => client.GetJobsAsync(null, 1, 10, CancellationToken.None));

        // Assert
        Assert.IsType<JsonException>(exception);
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
        public string? Query { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath;
            Query = request.RequestUri?.Query;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json")
            });
        }
    }
}
