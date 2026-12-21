using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace TranslationManagement.Api.IntegrationTests;

public class TranslatorContextLifetimeTests
{
    [Fact]
    public async Task GetTranslators_SeparateRequests_UseAndDisposeTheirRequestContexts()
    {
        // Arrange
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var probe = new ContextProbe();
        using var host = Program.CreateHostBuilder([])
            .ConfigureWebHost(builder => builder
                .UseTestServer()
                .ConfigureTestServices(services =>
                {
                    services.ConfigureDbContext<AppDbContext>(options => options.UseSqlite(connection));
                    services.AddScoped<AppDbContext>(provider =>
                    {
                        var context = new TrackingContext(
                            provider.GetRequiredService<DbContextOptions<AppDbContext>>(), probe);
                        probe.Created.Add(context);
                        return context;
                    });
                    services.AddSingleton<IStartupFilter>(probe);
                }))
            .Start();
        using var client = host.GetTestClient();
        using (var scope = host.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        }
        probe.Created.Clear();
        probe.Disposed.Clear();

        // Act
        using var first = await client.GetAsync("/api/TranslatorsManagement/GetTranslators");
        using var second = await client.GetAsync("/api/TranslatorsManagement/GetTranslators");

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, probe.Created.Count);
        Assert.NotSame(probe.Created[0], probe.Created[1]);
        Assert.Equal(2, probe.Disposed.Count);
        Assert.Contains(probe.Created[0], probe.Disposed);
        Assert.Contains(probe.Created[1], probe.Disposed);
    }

    private sealed class ContextProbe : IStartupFilter
    {
        public List<AppDbContext> Created { get; } = [];
        public List<AppDbContext> Disposed { get; } = [];

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (httpContext, nextMiddleware) =>
            {
                _ = httpContext.RequestServices.GetRequiredService<AppDbContext>();
                await nextMiddleware();
            });
            next(app);
        };
    }

    private sealed class TrackingContext(DbContextOptions<AppDbContext> options, ContextProbe probe)
        : AppDbContext(options)
    {
        public override void Dispose()
        {
            probe.Disposed.Add(this);
            base.Dispose();
        }

        public override async ValueTask DisposeAsync()
        {
            probe.Disposed.Add(this);
            await base.DisposeAsync();
        }
    }
}
