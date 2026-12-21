using External.ThirdParty.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TranslationManagement.Api.Notifications;
using Xunit;

namespace TranslationManagement.Api.UnitTests;

public class JobNotificationSenderTests
{
    private readonly Mock<INotificationService> _service = new(MockBehavior.Strict);
    private readonly RecordingTimeProvider _clock = new();
    private readonly Mock<ILogger<JobNotificationSender>> _logger = new();

    [Fact]
    public async Task SendAsync_FirstAttemptSucceeds_StopsWithoutWaiting()
    {
        // Arrange
        _service.Setup(service => service.SendNotification("Job created: 42")).ReturnsAsync(true);
        using var host = CreateHost();
        var sender = host.Services.GetRequiredService<JobNotificationSender>();

        // Act
        await sender.SendAsync(42, CancellationToken.None);

        // Assert
        VerifyAttempts(1);
        Assert.Empty(_clock.Delays);
        VerifyOnlyLog(LogLevel.Information);
    }

    [Fact]
    public async Task SendAsync_MixedFailuresThenSuccess_UsesConfiguredExponentialDelays()
    {
        // Arrange
        _service.SetupSequence(service => service.SendNotification("Job created: 42"))
            .ReturnsAsync(false)
            .ThrowsAsync(new ApplicationException())
            .ReturnsAsync(true);
        using var host = CreateHost();
        var sender = host.Services.GetRequiredService<JobNotificationSender>();

        // Act
        await sender.SendAsync(42, CancellationToken.None);

        // Assert
        VerifyAttempts(3);
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000)], _clock.Delays);
        VerifyOnlyLog(LogLevel.Information);
    }

    [Fact]
    public async Task SendAsync_MixedFailures_SharesOneAttemptBudget()
    {
        // Arrange
        var error = new ApplicationException();
        _service.SetupSequence(service => service.SendNotification("Job created: 42"))
            .ReturnsAsync(false)
            .ThrowsAsync(error)
            .ReturnsAsync(true);
        using var host = CreateHost("2", "7");
        var sender = host.Services.GetRequiredService<JobNotificationSender>();

        // Act
        await sender.SendAsync(42, CancellationToken.None);

        // Assert
        VerifyAttempts(2);
        Assert.Equal(TimeSpan.FromMilliseconds(7), Assert.Single(_clock.Delays));
        VerifyOnlyLog(LogLevel.Warning, error);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public async Task SendAsync_AllAttemptsFail_LogsOnlyFailureWithJobId(
        int maxAttempts,
        bool throws)
    {
        // Arrange
        var error = throws ? new ApplicationException() : null;
        var send = _service.Setup(service => service.SendNotification("Job created: 42"));
        if (error != null)
        {
            send.ThrowsAsync(error);
        }
        else
        {
            send.ReturnsAsync(false);
        }

        using var host = CreateHost(maxAttempts.ToString(), "7");
        var sender = host.Services.GetRequiredService<JobNotificationSender>();

        // Act
        await sender.SendAsync(42, CancellationToken.None);

        // Assert
        VerifyAttempts(maxAttempts);
        Assert.Equal(new[] { 7, 14, 28 }.Take(maxAttempts - 1), _clock.Delays.Select(d => (int)d.TotalMilliseconds));
        VerifyOnlyLog(LogLevel.Warning, error);
    }

    [Fact]
    public async Task SendAsync_UnexpectedException_PropagatesWithoutRetry()
    {
        // Arrange
        var error = new InvalidOperationException();
        _service.Setup(service => service.SendNotification("Job created: 42")).ThrowsAsync(error);
        using var host = CreateHost();
        var sender = host.Services.GetRequiredService<JobNotificationSender>();

        // Act
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendAsync(42, CancellationToken.None));

        // Assert
        Assert.Same(error, thrown);
        VerifyAttempts(1);
        Assert.Empty(_clock.Delays);
        _logger.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("0", "500")]
    [InlineData("3", "-1")]
    [InlineData("3", "0")]
    [InlineData("3", "86400001")]
    [InlineData("40", "500")]
    public async Task StartAsync_InvalidNotificationSettings_RejectsConfiguration(
        string maxAttempts,
        string initialRetryDelayMs)
    {
        // Arrange
        using var host = CreateHost(maxAttempts, initialRetryDelayMs);

        // Act
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        // Assert
        Assert.Contains("NotificationSettings", error.Message);
    }

    private IHost CreateHost(string? maxAttempts = null, string? initialRetryDelayMs = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(null);
        builder.Configuration.AddJsonFile("appsettings.json");
        if (maxAttempts != null)
        {
            builder.Configuration["NotificationSettings:MaxAttempts"] = maxAttempts;
            builder.Configuration["NotificationSettings:InitialRetryDelayMs"] = initialRetryDelayMs;
        }

        builder.Services.AddJobNotifications();
        builder.Services.AddSingleton(_service.Object);
        builder.Services.AddSingleton<TimeProvider>(_clock);
        builder.Services.AddSingleton(_logger.Object);
        return builder.Build();
    }

    private void VerifyAttempts(int count)
    {
        _service.Verify(service => service.SendNotification("Job created: 42"), Times.Exactly(count));
        _service.VerifyNoOtherCalls();
    }

    private void VerifyOnlyLog(LogLevel level, Exception? error = null)
    {
        _logger.Verify(logger => logger.Log(
            level,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => HasExpectedJobId(state)),
            error,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        _logger.VerifyNoOtherCalls();
    }

    private static bool HasExpectedJobId(object? state) =>
        state is IEnumerable<KeyValuePair<string, object?>> fields &&
        fields.Any(field => field.Key == "JobId" && Equals(field.Value, 42));

    private sealed class RecordingTimeProvider : TimeProvider
    {
        public List<TimeSpan> Delays { get; } = [];

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            Delays.Add(dueTime);
            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
