using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;
using static TranslationManagement.Api.Controllers.TranslationJobController;

namespace TranslationManagement.Api.IntegrationTests;

public class TranslationJobControllerTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly IHost _host;
    private readonly HttpClient _client;

    public TranslationJobControllerTests()
    {
        _connection.Open();
        _host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>(
                    options => options.UseSqlite(_connection))))
            .Start();
        _client = _host.GetTestClient();
    }

    [Fact]
    public async Task UpdateJobStatus_NewJobProgressesToCompletion_PersistsBothChanges()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);

        // Act
        var started = await UpdateJobStatus(job.Id, "InProgress");
        var intermediateStatus = context.TranslationJobs.AsNoTracking().Single().Status;
        var completed = await UpdateJobStatus(job.Id, "Completed");

        // Assert
        Assert.Equal("updated", started);
        Assert.Equal("InProgress", intermediateStatus);
        Assert.Equal("updated", completed);
        Assert.Equal("Completed", context.TranslationJobs.AsNoTracking().Single().Status);
    }

    [Theory]
    [InlineData("Completed", "invalid status change")]
    [InlineData("Inprogress", "invalid status")]
    [InlineData("1", "invalid status")]
    [InlineData("New,InProgress", "invalid status")]
    public async Task UpdateJobStatus_InvalidTargetForNewJob_RejectsChangeAndPreservesJob(
        string newStatus,
        string expectedResponse)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);

        // Act
        var response = await UpdateJobStatus(job.Id, newStatus);

        // Assert
        Assert.Equal(expectedResponse, response);
        Assert.Equivalent(job, context.TranslationJobs.AsNoTracking().Single());
    }

    private static TranslationJob AddNewJob(AppDbContext context)
    {
        context.Database.EnsureCreated();
        var job = new TranslationJob
        {
            Status = "New",
            CustomerName = "Meta",
            OriginalContent = "Hello",
            TranslatedContent = "Hola",
            Price = 0.05
        };
        context.TranslationJobs.Add(job);
        context.SaveChanges();
        return job;
    }

    private async Task<string> UpdateJobStatus(int jobId, string newStatus)
    {
        using var response = await _client.PostAsync(
            $"/api/jobs/UpdateJobStatus?jobId={jobId}&translatorId=1&newStatus={newStatus}", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    public void Dispose()
    {
        _client.Dispose();
        _host.Dispose();
        _connection.Dispose();
    }
}
