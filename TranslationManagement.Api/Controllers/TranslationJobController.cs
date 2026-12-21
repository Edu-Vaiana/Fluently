using System;
using System.ComponentModel.DataAnnotations;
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
            job.Status = nameof(TranslationJobStatus.New);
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
        public IActionResult UpdateJobStatus([FromQuery] UpdateJobStatusRequest request)
        {
            var newStatus = request.NewStatus.Value;
            _logger.LogInformation("Job status update request received: " + newStatus + " for job " + request.JobId.ToString() + " by translator " + request.TranslatorId);
            var job = _context.TranslationJobs.SingleOrDefault(j => j.Id == request.JobId);
            if (job is null)
            {
                return Problem(title: "Job not found", statusCode: StatusCodes.Status404NotFound);
            }

            bool isInvalidStatusChange = (job.Status == nameof(TranslationJobStatus.New) && newStatus == TranslationJobStatus.Completed) ||
                                         job.Status == nameof(TranslationJobStatus.Completed) || newStatus == TranslationJobStatus.New;
            if (isInvalidStatusChange)
            {
                return Problem(title: "Invalid status change", statusCode: StatusCodes.Status409Conflict);
            }

            job.Status = newStatus.ToString();
            _context.SaveChanges();
            return NoContent();
        }
    }

    public class UpdateJobStatusRequest
    {
        public int JobId { get; set; }
        public int TranslatorId { get; set; }

        [Required]
        [EnumDataType(typeof(TranslationJobStatus))]
        public TranslationJobStatus? NewStatus { get; set; }
    }
}