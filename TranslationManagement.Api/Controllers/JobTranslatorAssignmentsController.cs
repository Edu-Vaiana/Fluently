using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TranslationManagement.Api.Models;
using TranslationManagement.Api.Services;

namespace TranslationManagement.Api.Controllers;

[ApiController]
[Route("api/jobs/{jobId:int}/translator-assignments")]
public class JobTranslatorAssignmentsController(JobTranslatorAssignmentService assignments) : ControllerBase
{
    [HttpGet]
    public ActionResult<JobTranslatorAssignmentResponse> GetAssignment(int jobId)
    {
        var assignment = assignments.GetAssignment(jobId);
        return assignment is null
            ? Problem(title: "Job not found", statusCode: StatusCodes.Status404NotFound)
            : Ok(new JobTranslatorAssignmentResponse(assignment.TranslatorId));
    }

    [HttpPut]
    public IActionResult Assign(int jobId, AssignTranslatorRequest request)
    {
        return ToResponse(jobId, assignments.Assign(jobId, request.TranslatorId.Value));
    }

    [HttpDelete]
    public IActionResult Clear(int jobId)
    {
        return ToResponse(jobId, assignments.Clear(jobId));
    }

    private IActionResult ToResponse(int jobId, JobTranslatorAssignmentUpdateResult result)
    {
        return result switch
        {
            JobTranslatorAssignmentUpdateResult.Success => NoContent(),
            JobTranslatorAssignmentUpdateResult.Created =>
                CreatedAtAction(nameof(GetAssignment), new { jobId }, null),
            JobTranslatorAssignmentUpdateResult.JobNotFound =>
                Problem(title: "Job not found", statusCode: StatusCodes.Status404NotFound),
            JobTranslatorAssignmentUpdateResult.JobNotNew =>
                Problem(title: "Job assignment can only be changed while the job is New", statusCode: StatusCodes.Status409Conflict),
            JobTranslatorAssignmentUpdateResult.TranslatorNotFound =>
                Problem(title: "Translator not found", statusCode: StatusCodes.Status404NotFound),
            _ => throw new InvalidOperationException($"Unexpected job assignment result: {result}")
        };
    }
}

public class AssignTranslatorRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int? TranslatorId { get; set; }
}
