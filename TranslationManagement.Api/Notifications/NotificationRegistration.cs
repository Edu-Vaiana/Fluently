using System;
using External.ThirdParty.Services;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Retry;
using TranslationManagement.Business;

namespace TranslationManagement.Api.Notifications;

public static class NotificationRegistration
{
    extension(IServiceCollection services)
    {
        public void AddJobNotifications()
        {
            services.AddOptions<NotificationSettings>()
                .BindConfiguration(nameof(NotificationSettings))
                .Validate(settings => settings.MaxAttempts > 0,
                    "NotificationSettings:MaxAttempts must include at least the initial attempt.")
                .Validate(settings => settings.InitialRetryDelayMs > 0 &&
                                      settings.InitialRetryDelayMs <= TimeSpan.FromDays(1).TotalMilliseconds,
                    "NotificationSettings:InitialRetryDelayMs must be positive and at most one day.")
                .Validate(settings => settings.MaxAttempts <= 1 ||
                                      Math.ScaleB(settings.InitialRetryDelayMs, settings.MaxAttempts - 2) <= uint.MaxValue - 1,
                    "NotificationSettings: the final retry delay exceeds the .NET timer limit.")
                .ValidateOnStart();

            services.AddTransient<INotificationService, UnreliableNotificationService>();
            services.AddTransient<JobNotificationSender>();
            services.AddTransient<IJobNotificationSender>(provider => provider.GetRequiredService<JobNotificationSender>());
            services.AddResiliencePipeline<string, bool>(nameof(JobNotificationSender), (builder, context) =>
            {
                var settings = context.GetOptions<NotificationSettings>();
                if (settings.MaxAttempts == 1)
                {
                    return;
                }

                builder.TimeProvider = context.ServiceProvider.GetService<TimeProvider>();
                builder.AddRetry(new RetryStrategyOptions<bool>
                {
                    MaxRetryAttempts = settings.MaxAttempts - 1,
                    Delay = TimeSpan.FromMilliseconds(settings.InitialRetryDelayMs),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = false,
                    ShouldHandle = new PredicateBuilder<bool>()
                        .HandleResult(false)
                        .Handle<ApplicationException>()
                });
            });
        }
    }
}

internal sealed class NotificationSettings
{
    public int MaxAttempts { get; set; }
    public int InitialRetryDelayMs { get; set; }
}
