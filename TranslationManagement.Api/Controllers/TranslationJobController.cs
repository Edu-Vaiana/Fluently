using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TranslationManagement.Api.Controlers;
using TranslationManagement.Api.Models;
using TranslationManagement.Api.Notifications;

namespace TranslationManagement.Api.Controllers
{
    [ApiController]
    [Route("api/jobs/[action]")]
    public class TranslationJobController : ControllerBase
    {
        public class TranslationJob
        {
            public int Id { get; set; }
            public string CustomerName { get; set; }
            public string Status { get; set; }
            public string OriginalContent { get; set; }
            public string TranslatedContent { get; set; }
            public double Price { get; set; }
        }

        private AppDbContext _context;
        private readonly ILogger<TranslatorManagementController> _logger;
        private readonly JobNotificationSender _notifications;

        public TranslationJobController(
            IServiceScopeFactory scopeFactory,
            ILogger<TranslatorManagementController> logger,
            JobNotificationSender notifications)
        {
            _context = scopeFactory.CreateScope().ServiceProvider.GetService<AppDbContext>();
            _logger = logger;
            _notifications = notifications;
        }

        [HttpGet]
        public TranslationJob[] GetJobs()
        {
            return _context.TranslationJobs.ToArray();
        }

        const double PricePerCharacter = 0.01;
        private void SetPrice(TranslationJob job)
        {
            job.Price = job.OriginalContent.Length * PricePerCharacter;
        }

        [HttpPost]
        public async Task<bool> CreateJob(TranslationJob job, CancellationToken cancellationToken)
        {
            job.Status = nameof(JobStatus.New);
            SetPrice(job);
            _context.TranslationJobs.Add(job);
            var success = await _context.SaveChangesAsync(cancellationToken) > 0;
            if (success)
            {
                await _notifications.SendAsync(job.Id, cancellationToken);
            }

            return success;
        }

        [HttpPost]
        public async Task<bool> CreateJobWithFile(
            IFormFile file,
            string customer,
            CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(file.OpenReadStream());
            string content;

            if (file.FileName.EndsWith(".txt"))
            {
                content = await reader.ReadToEndAsync(cancellationToken);
            }
            else if (file.FileName.EndsWith(".xml"))
            {
                var xdoc = XDocument.Parse(await reader.ReadToEndAsync(cancellationToken));
                content = xdoc.Root.Element("Content").Value;
                customer = xdoc.Root.Element("Customer").Value.Trim();
            }
            else
            {
                throw new NotSupportedException("unsupported file");
            }

            var newJob = new TranslationJob()
            {
                OriginalContent = content,
                TranslatedContent = "",
                CustomerName = customer,
            };

            SetPrice(newJob);

            return await CreateJob(newJob, cancellationToken);
        }

        [HttpPost]
        public string UpdateJobStatus(int jobId, int translatorId, string newStatus = "")
        {
            _logger.LogInformation("Job status update request received: " + newStatus + " for job " + jobId.ToString() + " by translator " + translatorId);
            if (ParseStatus(newStatus) is not JobStatus targetStatus)
            {
                return "invalid status";
            }

            var job = _context.TranslationJobs.Single(j => j.Id == jobId);
            var currentStatus = ParseStatus(job.Status);

            bool isInvalidStatusChange = (currentStatus == JobStatus.New && targetStatus == JobStatus.Completed) ||
                                         currentStatus == JobStatus.Completed || targetStatus == JobStatus.New;
            if (isInvalidStatusChange)
            {
                return "invalid status change";
            }

            job.Status = newStatus;
            _context.SaveChanges();
            return "updated";
        }

        private static JobStatus? ParseStatus(string value) =>
            Enum.TryParse<JobStatus>(value, out var status) && Enum.GetName(status) == value
                ? status
                : null;
    }
}