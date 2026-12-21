using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TranslationManagement.Api.Models;
using Xunit;

namespace TranslationManagement.Api.IntegrationTests;

public class TranslatorManagementControllerTests
{
    [Theory]
    [InlineData("Applicant", "Applicant")]
    [InlineData("0", "Applicant")]
    [InlineData("Certified", "Certified")]
    [InlineData("Deleted", "Deleted")]
    [InlineData("certified", "Certified")]
    [InlineData("1", "Certified")]
    [InlineData(" Certified ", "Certified")]
    [InlineData("Applicant,Certified", "Certified")]
    [InlineData("Certified,Deleted", null)]
    [InlineData("99", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task UpdateTranslatorStatus_BoundStatus_ValidatesAndPersistsCanonicalName(
        string? status,
        string? expectedStatus)
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>(
                    options => options.UseSqlite(connection))))
            .Start();
        using var client = host.GetTestClient();
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        var translator = new TranslatorModel { Name = "Ana", Status = "Applicant" };
        context.Translators.Add(translator);
        context.SaveChanges();

        // Act
        var statusQuery = status is null ? "" : $"&newStatus={Uri.EscapeDataString(status)}";
        using var response = await client.PostAsync(
            $"/api/TranslatorsManagement/UpdateTranslatorStatus?Translator={translator.Id}{statusQuery}",
            null);

        // Assert
        if (expectedStatus is not null)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsStringAsync());
            Assert.Equal(expectedStatus, context.Translators.AsNoTracking().Single().Status);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.NotNull(problem);
            Assert.Contains("newStatus", problem.Errors.Keys, StringComparer.OrdinalIgnoreCase);
            Assert.Equal("Applicant", context.Translators.AsNoTracking().Single().Status);
        }
    }

    [Fact]
    public async Task UpdateTranslatorStatus_UnknownTranslator_ReturnsNotFoundProblemAndPreservesExistingTranslator()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = StartHost(connection);
        using var client = host.GetTestClient();
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        var translator = new TranslatorModel { Name = "Ana", Status = "Applicant" };
        context.Translators.Add(translator);
        context.SaveChanges();

        // Act
        using var response = await client.PostAsync(
            $"/api/TranslatorsManagement/UpdateTranslatorStatus?Translator={translator.Id + 1}&newStatus=Certified",
            null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)HttpStatusCode.NotFound, problem.Status);
        Assert.Equivalent(translator, context.Translators.AsNoTracking().Single());
    }

    [Fact]
    public async Task AddTranslator_ExistingMigration_PreservesHttpContractAndPersistsTranslator()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>(
                    options => options.UseSqlite(connection))))
            .Start();
        using var client = host.GetTestClient();
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.Migrate();
        var translator = new { Name = "Ana", HourlyRate = "20", Status = "Applicant", CreditCardNumber = "1234" };

        // Act
        using var created = await client.PostAsJsonAsync("/api/TranslatorsManagement/AddTranslator", translator);
        using var listed = await client.GetAsync("/api/TranslatorsManagement/GetTranslatorsByName?name=Ana");

        // Assert
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.True(await created.Content.ReadFromJsonAsync<bool>());
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var response = await listed.Content.ReadFromJsonAsync<JsonElement[]>();
        var result = Assert.Single(response!);
        Assert.Equal(4, result.EnumerateObject().Count());
        var saved = Assert.Single(context.Translators.AsNoTracking());
        Assert.Equal(saved.Id, result.GetProperty("id").GetInt32());
        Assert.Equal("Ana", result.GetProperty("name").GetString());
        Assert.Equal("20", result.GetProperty("hourlyRate").GetString());
        Assert.Equal("Applicant", result.GetProperty("status").GetString());
        Assert.False(result.TryGetProperty("creditCardNumber", out _));
        Assert.Equal("1234", saved.CreditCardNumber);
    }

    [Fact]
    public async Task GetTranslators_StoredTranslators_ReturnsFieldsWithoutCreditCardNumber()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = StartHost(connection);
        using var client = host.GetTestClient();
        var translators = AddTranslators(host);

        // Act
        using var response = await client.GetAsync("/api/TranslatorsManagement/GetTranslators");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("creditCardNumber", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("4111", body);
        var items = JsonSerializer.Deserialize<JsonElement[]>(body)!;
        Assert.Equal(translators.Length, items.Length);
        for (var i = 0; i < items.Length; i++)
        {
            AssertTranslator(translators[i], items[i]);
        }
    }

    [Fact]
    public async Task GetTranslatorsByName_MatchingName_ReturnsOnlyMatchWithoutCreditCardNumber()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = StartHost(connection);
        using var client = host.GetTestClient();
        var translators = AddTranslators(host);

        // Act
        using var response = await client.GetAsync("/api/TranslatorsManagement/GetTranslatorsByName?name=Luis");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("creditCardNumber", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("4111", body);
        var item = Assert.Single(JsonSerializer.Deserialize<JsonElement[]>(body)!);
        AssertTranslator(translators[1], item);
    }

    [Fact]
    public async Task GetTranslatorsByName_UnknownName_ReturnsEmptyArray()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var host = StartHost(connection);
        using var client = host.GetTestClient();
        AddTranslators(host);

        // Act
        using var response = await client.GetAsync("/api/TranslatorsManagement/GetTranslatorsByName?name=Nobody");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<JsonElement[]>())!);
    }

    private static IHost StartHost(SqliteConnection connection) =>
        Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>(
                    options => options.UseSqlite(connection))))
            .Start();

    private static TranslatorModel[] AddTranslators(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();
        var translators = new[]
        {
            new TranslatorModel { Name = "Ana", HourlyRate = "25.5", Status = "Certified", CreditCardNumber = "4111111111111111" },
            new TranslatorModel { Name = "Luis", HourlyRate = "30", Status = "Applicant", CreditCardNumber = "4111111111112222" }
        };
        context.Translators.AddRange(translators);
        context.SaveChanges();
        return translators;
    }

    private static void AssertTranslator(TranslatorModel expected, JsonElement actual)
    {
        Assert.Equal(["hourlyRate", "id", "name", "status"], actual.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(expected.Id, actual.GetProperty("id").GetInt32());
        Assert.Equal(expected.Name, actual.GetProperty("name").GetString());
        Assert.Equal(expected.HourlyRate, actual.GetProperty("hourlyRate").GetString());
        Assert.Equal(expected.Status, actual.GetProperty("status").GetString());
    }
}
