using Moq;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.Models;
using TranslationManagement.Api.Services;
using TranslationManagement.Business;
using Xunit;

namespace TranslationManagement.Api.UnitTests;

public class TranslationJobServiceTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task CreateJobAsync_SaveResult_NotifiesOnlyWhenSaved(int saved, bool expected)
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var jobs = new Mock<IJobStore>(MockBehavior.Strict);
        var notifications = new Mock<IJobNotificationSender>(MockBehavior.Strict);
        var job = new TranslationJob { OriginalContent = "Hello" };
        jobs.Setup(store => store.Add(job));
        jobs.Setup(store => store.SaveChangesAsync(cancellation.Token)).ReturnsAsync(saved);
        if (expected)
        {
            notifications.Setup(sender => sender.SendAsync(job.Id, cancellation.Token)).Returns(Task.CompletedTask);
        }

        var service = new TranslationJobService(jobs.Object, notifications.Object, new JobFileImporter([]));

        // Act
        var result = await service.CreateJobAsync(job, cancellation.Token);

        // Assert
        Assert.Equal(expected, result);
        Assert.Equal(nameof(TranslationJobStatus.New), job.Status);
        Assert.Equal(0.05, job.Price);
        jobs.VerifyAll();
        notifications.VerifyAll();
        notifications.Verify(sender => sender.SendAsync(job.Id, cancellation.Token), expected ? Times.Once() : Times.Never());
    }

    [Fact]
    public void UpdateJobStatus_InvalidTransition_DoesNotSave()
    {
        // Arrange
        var jobs = new Mock<IJobStore>(MockBehavior.Strict);
        var job = new TranslationJob { Id = 1, Status = nameof(TranslationJobStatus.New) };
        jobs.Setup(store => store.FindJob(job.Id)).Returns(job);
        var service = new TranslationJobService(jobs.Object, Mock.Of<IJobNotificationSender>(), new JobFileImporter([]));

        // Act
        var result = service.UpdateJobStatus(job.Id, 1, TranslationJobStatus.Completed);

        // Assert
        Assert.Equal(JobStatusUpdateResult.InvalidStatusChange, result);
        Assert.Equal(nameof(TranslationJobStatus.New), job.Status);
        jobs.Verify(store => store.SaveChanges(), Times.Never);
    }
}
