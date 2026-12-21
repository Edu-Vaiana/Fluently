using System.Net;
using System.Net.Http.Json;
using External.ThirdParty.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.JobFiles.Models;
using TranslationManagement.Api.Models;
using Xunit;

namespace TranslationManagement.Api.IntegrationTests;

public class TranslationJobControllerTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly SaveCounter _saves = new();
    private readonly Mock<INotificationService> _notifications = new(MockBehavior.Strict);
    private readonly IHost _host;
    private readonly HttpClient _client;

    public TranslationJobControllerTests()
    {
        var clock = new Mock<TimeProvider> { CallBase = true };
        clock.Setup(provider => provider.CreateTimer(
                It.IsAny<TimerCallback>(), It.IsAny<object?>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .Returns((TimerCallback callback, object? state, TimeSpan _, TimeSpan period) =>
                TimeProvider.System.CreateTimer(callback, state, TimeSpan.Zero, period));

        _connection.Open();
        _host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services =>
                {
                    services.AddSingleton(clock.Object);
                    services.AddSingleton(_notifications.Object);
                    services.ConfigureDbContext<AppDbContext>(
                        options => options.UseSqlite(_connection).AddInterceptors(_saves));
                }))
            .Start();
        _client = _host.GetTestClient();
    }

    [Fact]
    public void AppDbContext_ExistingMigration_MatchesCurrentModel()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Act
        var hasPendingModelChanges = context.Database.HasPendingModelChanges();

        // Assert
        Assert.False(hasPendingModelChanges);
    }

    [Fact]
    public void AppDbContext_ExistingDatabase_UpgradesAndPreservesData()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var context = new AppDbContext(options);
        var migrator = context.GetService<IMigrator>();
        migrator.Migrate("20210203102420_InitialCreate");
        context.Database.ExecuteSqlRaw(
            "INSERT INTO TranslationJobs (Id, CustomerName, Status, OriginalContent, TranslatedContent, Price) " +
            "VALUES (1, 'Existing customer', 'New', 'Hello', '', 0.05)");

        // Act
        context.Database.Migrate();

        // Assert
        var job = context.TranslationJobs.Single();
        Assert.Equal("Existing customer", job.CustomerName);
        Assert.Equal("New", job.Status);
        Assert.Null(job.AssignedTranslatorId);
        Assert.Empty(context.Database.GetPendingMigrations());
    }

    [Fact]
    public async Task GetJobs_ExistingJob_ReturnsSavedJob()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);

        // Act
        using var response = await _client.GetAsync("/api/jobs/GetJobs");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JobsPage>();
        Assert.NotNull(result);
        Assert.Equivalent(job, Assert.Single(result.Items));
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.Page);
        Assert.Equal(10, result.PageSize);
    }

    [Fact]
    public async Task GetJobs_FilteredSecondPage_ReturnsOrderedMatchesAndFilteredTotal()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        context.TranslationJobs.AddRange(
            new TranslationJob { Id = 40, Status = "New", CustomerName = "D", OriginalContent = "", TranslatedContent = "" },
            new TranslationJob { Id = 10, Status = "new", CustomerName = "A", OriginalContent = "", TranslatedContent = "" },
            new TranslationJob { Id = 20, Status = "Completed", CustomerName = "B", OriginalContent = "", TranslatedContent = "" },
            new TranslationJob { Id = 30, Status = "New", CustomerName = "C", OriginalContent = "", TranslatedContent = "" });
        context.SaveChanges();

        // Act
        using var response = await _client.GetAsync("/api/jobs/GetJobs?status=new&page=2&pageSize=1");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JobsPage>();
        Assert.NotNull(result);
        Assert.Equal(30, Assert.Single(result.Items).Id);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.Page);
        Assert.Equal(1, result.PageSize);
    }

    [Theory]
    [InlineData("?status=Completed&page=1&pageSize=2", 0)]
    [InlineData("?page=2147483647&pageSize=100", 1)]
    public async Task GetJobs_NoItemsOnRequestedPage_ReturnsEmptyPageAndTotal(string query, int totalCount)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        AddNewJob(context);

        // Act
        using var response = await _client.GetAsync($"/api/jobs/GetJobs{query}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JobsPage>();
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(totalCount, result.TotalCount);
    }

    [Theory]
    [InlineData("status=unknown")]
    [InlineData("status=99")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=not-a-number")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task GetJobs_InvalidQuery_ReturnsValidationProblem(string query)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();

        // Act
        using var response = await _client.GetAsync($"/api/jobs/GetJobs?{query}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.Errors);
    }

    [Fact]
    public async Task CreateJob_NotificationsReturnFalse_SavesOnceAndReturnsTrue()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.Migrate();
        _notifications.Setup(service => service.SendNotification(It.IsAny<string>())).ReturnsAsync(false);
        var job = new TranslationJob { CustomerName = "Meta", OriginalContent = "Hello" };

        // Act
        using var response = await _client.PostAsJsonAsync("/api/jobs/CreateJob", job);

        // Assert
        await AssertCreatedOnce(response, context);
    }

    [Theory]
    [InlineData("job.txt", "Hello")]
    [InlineData("job.xml", "<Job><Content>Hello</Content><Customer>Meta</Customer></Job>")]
    public async Task CreateJobWithFile_NotificationsThrow_SavesOnceAndReturnsTrue(
        string fileName,
        string content)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        _notifications.Setup(service => service.SendNotification(It.IsAny<string>()))
            .ThrowsAsync(new ApplicationException());
        using var form = new MultipartFormDataContent { { new StringContent(content), "file", fileName } };

        // Act
        using var response = await _client.PostAsync("/api/jobs/CreateJobWithFile?customer=Meta", form);

        // Assert
        await AssertCreatedOnce(response, context);
    }

    [Fact]
    public async Task CreateJobWithFile_RegisteredCustomReader_UsesItsContentAndCustomer()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        _notifications.Setup(service => service.SendNotification(It.IsAny<string>())).ReturnsAsync(true);
        var reader = new Mock<IJobFileReader>(MockBehavior.Strict);
        reader.Setup(candidate => candidate.CanRead("job.custom")).Returns(true);
        reader.Setup(candidate => candidate.ReadAsync(
                It.IsAny<Stream>(), "Client", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new JobFile("Imported", "Reader"));

        using var host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services =>
                {
                    services.AddSingleton(_notifications.Object);
                    services.AddSingleton(reader.Object);
                    services.ConfigureDbContext<AppDbContext>(options => options.UseSqlite(_connection));
                }))
            .Start();
        using var client = host.GetTestClient();
        using var form = new MultipartFormDataContent { { new StringContent("ignored"), "file", "job.custom" } };

        // Act
        using var response = await client.PostAsync("/api/jobs/CreateJobWithFile?customer=Client", form);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await response.Content.ReadFromJsonAsync<bool>());
        var saved = context.TranslationJobs.AsNoTracking().Single();
        Assert.Equal("Imported", saved.OriginalContent);
        Assert.Equal("Reader", saved.CustomerName);
        Assert.Equal(0.08, saved.Price);
    }

    [Fact]
    public async Task CreateJob_SameTextFromJsonTxtAndXml_PersistsSamePrice()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        _notifications.Setup(service => service.SendNotification(It.IsAny<string>())).ReturnsAsync(true);
        var job = new TranslationJob { CustomerName = "JSON", OriginalContent = "Hello", Price = 99 };
        using var txt = new MultipartFormDataContent { { new StringContent("Hello"), "file", "job.txt" } };
        using var xml = new MultipartFormDataContent
        {
            { new StringContent("<Job><Content>Hello</Content><Customer>XML</Customer></Job>"), "file", "job.xml" }
        };

        // Act
        using var jsonResponse = await _client.PostAsJsonAsync("/api/jobs/CreateJob", job);
        using var txtResponse = await _client.PostAsync("/api/jobs/CreateJobWithFile?customer=TXT", txt);
        using var xmlResponse = await _client.PostAsync("/api/jobs/CreateJobWithFile?customer=ignored", xml);

        // Assert
        Assert.Equal(HttpStatusCode.OK, jsonResponse.StatusCode);
        Assert.True(await jsonResponse.Content.ReadFromJsonAsync<bool>());
        Assert.Equal(HttpStatusCode.OK, txtResponse.StatusCode);
        Assert.True(await txtResponse.Content.ReadFromJsonAsync<bool>());
        Assert.Equal(HttpStatusCode.OK, xmlResponse.StatusCode);
        Assert.True(await xmlResponse.Content.ReadFromJsonAsync<bool>());
        var savedJobs = context.TranslationJobs.AsNoTracking().ToArray();
        Assert.Equal(["JSON", "TXT", "XML"], savedJobs.Select(saved => saved.CustomerName).Order());
        Assert.All(savedJobs, saved =>
        {
            Assert.Equal("Hello", saved.OriginalContent);
            Assert.Equal(0.05, saved.Price);
        });
    }

    private async Task AssertCreatedOnce(HttpResponseMessage response, AppDbContext context)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await response.Content.ReadFromJsonAsync<bool>());
        Assert.Equal(1, _saves.Count);
        var saved = context.TranslationJobs.AsNoTracking().Single();
        Assert.Equal("Hello", saved.OriginalContent);
        Assert.Equal("Meta", saved.CustomerName);
        Assert.Equal(0.05, saved.Price);
        Assert.Equal("New", saved.Status);
        _notifications.Verify(service => service.SendNotification($"Job created: {saved.Id}"), Times.Exactly(3));
        _notifications.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateJobStatus_NewJobProgressesToCompletion_PersistsBothChanges()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        AssignTranslator(context, job, AddTranslator(context, "Certified"));

        // Act
        using var started = await UpdateJobStatus(job.Id, "InProgress");
        var intermediateStatus = context.TranslationJobs.AsNoTracking().Single().Status;
        using var completed = await UpdateJobStatus(job.Id, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);
        Assert.Empty(await started.Content.ReadAsStringAsync());
        Assert.Equal("InProgress", intermediateStatus);
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);
        Assert.Empty(await completed.Content.ReadAsStringAsync());
        Assert.Equal("Completed", context.TranslationJobs.AsNoTracking().Single().Status);
    }

    [Theory]
    [InlineData("Applicant")]
    [InlineData("Deleted")]
    [InlineData("Unknown")]
    public async Task UpdateJobStatus_UncertifiedTranslatorStartsJob_ReturnsConflictAndPreservesJob(string status)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        AssignTranslator(context, job, AddTranslator(context, status));

        // Act
        using var response = await UpdateJobStatus(job.Id, "InProgress");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Translator is not certified", problem.Title);
        Assert.Equal((int)HttpStatusCode.Conflict, problem.Status);
        Assert.Equivalent(job, context.TranslationJobs.AsNoTracking().Single());
    }

    [Fact]
    public async Task UpdateJobStatus_UnknownTranslatorStartsJob_ReturnsNotFoundAndPreservesJob()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        AssignTranslator(context, job, AddTranslator(context, "Certified"));

        // Act
        using var response = await UpdateJobStatus(job.Id, "InProgress", translatorId: 2);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Translator not found", problem.Title);
        Assert.Equal((int)HttpStatusCode.NotFound, problem.Status);
        Assert.Equivalent(job, context.TranslationJobs.AsNoTracking().Single());
    }

    [Theory]
    [InlineData("Applicant")]
    [InlineData("Deleted")]
    public async Task UpdateJobStatus_TranslatorLosesCertificationAfterStart_CompletesJob(string status)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        var translator = AddTranslator(context, "Certified");
        AssignTranslator(context, job, translator);
        using var started = await UpdateJobStatus(job.Id, "InProgress");
        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);
        translator.Status = status;
        context.SaveChanges();

        // Act
        using var completed = await UpdateJobStatus(job.Id, "Completed");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);
        Assert.Equal("Completed", context.TranslationJobs.AsNoTracking().Single().Status);
    }

    [Theory]
    [InlineData("New", "Completed")]
    [InlineData("New", "0")]
    [InlineData("Completed", "InProgress")]
    public async Task UpdateJobStatus_ForbiddenTransition_ReturnsConflictProblemAndPreservesJob(
        string currentStatus,
        string newStatus)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        job.Status = currentStatus;
        context.SaveChanges();

        // Act
        using var response = await UpdateJobStatus(job.Id, newStatus);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)HttpStatusCode.Conflict, problem.Status);
        Assert.Equivalent(job, context.TranslationJobs.AsNoTracking().Single());
    }

    [Theory]
    [InlineData("InProgress")]
    [InlineData("inprogress")]
    [InlineData("1")]
    [InlineData("New,InProgress")]
    public async Task UpdateJobStatus_ValidBoundStatus_PersistsCanonicalName(string newStatus)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        AssignTranslator(context, job, AddTranslator(context, "Certified"));

        // Act
        using var response = await UpdateJobStatus(job.Id, newStatus);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        Assert.Equal("InProgress", context.TranslationJobs.AsNoTracking().Single().Status);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("99")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UpdateJobStatus_InvalidOrMissingStatus_ReturnsBadRequestAndPreservesJob(string? newStatus)
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);
        var statusQuery = newStatus is null ? "" : $"&newStatus={Uri.EscapeDataString(newStatus)}";

        // Act
        using var response = await _client.PutAsync(
            $"/api/jobs/UpdateJobStatus?jobId={job.Id}&translatorId=1{statusQuery}", null);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("newStatus", problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.Equivalent(job, context.TranslationJobs.AsNoTracking().Single());
    }

    [Fact]
    public async Task UpdateJobStatus_UnknownJob_ReturnsNotFoundProblemAndPreservesExistingJob()
    {
        // Arrange
        using var scope = _host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = AddNewJob(context);

        // Act
        using var response = await _client.PutAsync(
            $"/api/jobs/UpdateJobStatus?jobId={job.Id + 1}&translatorId=1&newStatus=InProgress", null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)HttpStatusCode.NotFound, problem.Status);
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

    private static TranslatorModel AddTranslator(AppDbContext context, string status)
    {
        var translator = new TranslatorModel { Name = "Ana", Status = status };
        context.Translators.Add(translator);
        context.SaveChanges();
        return translator;
    }

    private static void AssignTranslator(AppDbContext context, TranslationJob job, TranslatorModel translator)
    {
        job.AssignedTranslatorId = translator.Id;
        context.SaveChanges();
    }

    private Task<HttpResponseMessage> UpdateJobStatus(int jobId, string newStatus, int translatorId = 1) =>
        _client.PutAsync(
            $"/api/jobs/UpdateJobStatus?jobId={jobId}&translatorId={translatorId}&newStatus={newStatus}", null);

    public void Dispose()
    {
        _client.Dispose();
        _host.Dispose();
        _connection.Dispose();
    }

    private sealed class SaveCounter : SaveChangesInterceptor
    {
        public int Count { get; private set; }

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            Count++;
            return result;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }
    }
}
