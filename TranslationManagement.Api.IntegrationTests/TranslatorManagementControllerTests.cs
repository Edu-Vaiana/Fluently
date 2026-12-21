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
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("updated", await response.Content.ReadAsStringAsync());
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
        Assert.Equal(5, result.EnumerateObject().Count());
        var saved = Assert.Single(context.Translators.AsNoTracking());
        Assert.Equal(saved.Id, result.GetProperty("id").GetInt32());
        Assert.Equal("Ana", result.GetProperty("name").GetString());
        Assert.Equal("20", result.GetProperty("hourlyRate").GetString());
        Assert.Equal("Applicant", result.GetProperty("status").GetString());
        Assert.Equal("1234", result.GetProperty("creditCardNumber").GetString());
    }
}
