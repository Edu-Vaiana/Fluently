using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TranslationManagement.Api.Calculations;
using TranslationManagement.Api.Controlers;
using TranslationManagement.Api.JobFiles;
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
        private readonly JobFileImporter _fileImporter;

        public TranslationJobController(
            IServiceScopeFactory scopeFactory,
            ILogger<TranslatorManagementController> logger,
            JobNotificationSender notifications,
            JobFileImporter fileImporter)
        {
            _context = scopeFactory.CreateScope().ServiceProvider.GetService<AppDbContext>();
            _logger = logger;
            _notifications = notifications;
            _fileImporter = fileImporter;
        }

        [HttpGet]
        public TranslationJob[] GetJobs()
        {
            return _context.TranslationJobs.ToArray();
        }

        [HttpPost]
        public async Task<bool> CreateJob(TranslationJob job, CancellationToken cancellationToken)
        {
            job.Status = nameof(TranslationJobStatus.New);
            job.Price = PriceCalculations.Calculate(job.OriginalContent);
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
            using var stream = file.OpenReadStream();
            var jobFile = await _fileImporter.ReadAsync(stream, file.FileName, customer, cancellationToken);

            var newJob = new TranslationJob()
            {
                OriginalContent = jobFile.Content,
                TranslatedContent = "",
                CustomerName = jobFile.Customer,
            };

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