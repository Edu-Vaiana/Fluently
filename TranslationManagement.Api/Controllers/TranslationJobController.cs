using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using TranslationManagement.Api.Controlers;
using TranslationManagement.Api.Models;
using TranslationManagement.Api.Services;

namespace TranslationManagement.Api.Controllers
{
    [ApiController]
    [Route("api/jobs/[action]")]
    public class TranslationJobController : ControllerBase
    {
        private readonly TranslationJobService _jobService;
        private readonly ILogger<TranslatorManagementController> _logger;

        public TranslationJobController(
            TranslationJobService jobs,
            ILogger<TranslatorManagementController> logger)
        {
            _jobService = jobs;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<JobsPage>> GetJobs(
            [FromQuery] GetJobsRequest request,
            CancellationToken cancellationToken)
        {
            return await _jobService.GetJobsAsync(request.Status, request.Page, request.PageSize, cancellationToken);
        }

        [HttpPost]
        public async Task<bool> CreateJob(TranslationJob job, CancellationToken cancellationToken)
        {
            return await _jobService.CreateJobAsync(job, cancellationToken);
        }

        [HttpPost]
        public async Task<bool> CreateJobWithFile(
            IFormFile file,
            string customer,
            CancellationToken cancellationToken)
        {
            return await _jobService.CreateJobWithFileAsync(
                file.OpenReadStream(),
                file.FileName,
                customer,
                cancellationToken);
        }

        [HttpPut]
        public IActionResult UpdateJobStatus([FromQuery] UpdateJobStatusRequest request)
        {
            var newStatus = request.NewStatus.Value;
            _logger.LogInformation("Job status update request received: " + newStatus + " for job " + request.JobId.ToString() + " by translator " + request.TranslatorId);
            var result = _jobService.UpdateJobStatus(request.JobId, request.TranslatorId, newStatus);
            return result switch
            {
                JobStatusUpdateResult.Success => NoContent(),
                JobStatusUpdateResult.JobNotFound => Problem(title: "Job not found", statusCode: StatusCodes.Status404NotFound),
                JobStatusUpdateResult.InvalidStatusChange => Problem(title: "Invalid status change", statusCode: StatusCodes.Status409Conflict),
                JobStatusUpdateResult.TranslatorNotAssigned => Problem(title: "Job has no translator assigned", statusCode: StatusCodes.Status409Conflict),
                JobStatusUpdateResult.TranslatorNotFound => Problem(title: "Translator not found", statusCode: StatusCodes.Status404NotFound),
                JobStatusUpdateResult.TranslatorNotCertified => Problem(title: "Translator is not certified", statusCode: StatusCodes.Status409Conflict),
                _ => throw new InvalidOperationException($"Unexpected job status update result: {result}")
            };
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