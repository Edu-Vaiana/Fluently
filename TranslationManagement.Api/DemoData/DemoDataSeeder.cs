using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TranslationManagement.Api.Calculations;
using TranslationManagement.Api.Models;

namespace TranslationManagement.Api.DemoData;

public sealed class DemoDataSeeder(
    AppDbContext context,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<DemoDataSeeder> logger)
{
    public void Seed()
    {
        if (!configuration.GetValue<bool>("DemoData:Enabled"))
        {
            return;
        }

        if (!environment.IsDevelopment())
        {
            logger.LogWarning("Demo data can only be added in Development.");
            return;
        }

        using var transaction = context.Database.BeginTransaction();
        if (context.TranslationJobs.Any() || context.Translators.Any())
        {
            logger.LogInformation("Demo data was not added because the database already contains jobs or translators.");
            transaction.Commit();
            return;
        }

        context.Translators.AddRange(
            CreateTranslator("Dick Grayson", "30", TranslatorStatus.Applicant),
            CreateTranslator("Hal Jordan", "45", TranslatorStatus.Certified),
            CreateTranslator("Diana Prince", "70", TranslatorStatus.Certified),
            CreateTranslator("Barry Allen", "50", TranslatorStatus.Applicant),
            CreateTranslator("Arthur Curry", "60", TranslatorStatus.Certified));

        context.TranslationJobs.AddRange(
            CreateJob("Example Books", "A new story begins.", "", TranslationJobStatus.New),
            CreateJob("Sample Studio", "Welcome to our project.", "", TranslationJobStatus.InProgress),
            CreateJob("Demo Travel", "Enjoy your visit.", "Disfruta tu visita.", TranslationJobStatus.Completed),
            CreateJob("Apple LQA", "Symfonie migration", "Years of work and retries", TranslationJobStatus.New));

        context.SaveChanges();
        transaction.Commit();
        logger.LogInformation("Demo jobs and translators were added.");
    }

    private static TranslatorModel CreateTranslator(string name, string hourlyRate, TranslatorStatus status) =>
        new()
        {
            Name = name,
            HourlyRate = hourlyRate,
            Status = status.ToString(),
            CreditCardNumber = ""
        };

    private static TranslationJob CreateJob(
        string customer,
        string originalContent,
        string translatedContent,
        TranslationJobStatus status) =>
        new()
        {
            CustomerName = customer,
            OriginalContent = originalContent,
            TranslatedContent = translatedContent,
            Status = status.ToString(),
            Price = PriceCalculations.Calculate(originalContent)
        };
}
