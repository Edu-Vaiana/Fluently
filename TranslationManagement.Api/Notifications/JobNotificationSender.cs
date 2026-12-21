using System;
using System.Threading;
using System.Threading.Tasks;
using External.ThirdParty.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;
using TranslationManagement.Business;

namespace TranslationManagement.Api.Notifications;

public sealed class JobNotificationSender(
    INotificationService service,
    [FromKeyedServices(nameof(JobNotificationSender))] ResiliencePipeline<bool> pipeline,
    ILogger<JobNotificationSender> logger) : IJobNotificationSender
{
    public async Task SendAsync(int jobId, CancellationToken cancellationToken)
    {
        var message = $"Job created: {jobId}";
        bool sent;
        try
        {
            sent = await pipeline.ExecuteAsync(
                _ => new ValueTask<bool>(service.SendNotification(message)), cancellationToken);
        }
        catch (ApplicationException exception)
        {
            logger.LogWarning(exception, "Failed to send notification for job {JobId}", jobId);
            return;
        }

        if (sent)
        {
            logger.LogInformation("New job notification sent for job {JobId}", jobId);
        }
        else
        {
            logger.LogWarning("Failed to send notification for job {JobId}", jobId);
        }
    }
}
