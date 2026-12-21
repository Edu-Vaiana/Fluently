using TranslationManagement.Api.Models;
using TranslationManagement.Api.Services;
using Xunit;

namespace TranslationManagement.Api.UnitTests;

public class JobStatusRulesTests
{
    [Theory]
    [InlineData("New", TranslationJobStatus.Completed, false, JobStatusUpdateResult.InvalidStatusChange)]
    [InlineData("Completed", TranslationJobStatus.InProgress, true, JobStatusUpdateResult.InvalidStatusChange)]
    [InlineData("InProgress", TranslationJobStatus.New, true, JobStatusUpdateResult.InvalidStatusChange)]
    [InlineData("New", TranslationJobStatus.InProgress, false, JobStatusUpdateResult.TranslatorNotAssigned)]
    [InlineData("New", TranslationJobStatus.InProgress, true, JobStatusUpdateResult.Success)]
    [InlineData("InProgress", TranslationJobStatus.Completed, false, JobStatusUpdateResult.Success)]
    [InlineData("InProgress", TranslationJobStatus.InProgress, false, JobStatusUpdateResult.Success)]
    public void ValidateTransition_JobStateAndRequestedStatus_ReturnsExpectedResult(
        string currentStatus,
        TranslationJobStatus newStatus,
        bool hasAssignedTranslator,
        JobStatusUpdateResult expected)
    {
        // Arrange

        // Act
        var result = JobStatusRules.ValidateTransition(currentStatus, newStatus, hasAssignedTranslator);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("New", TranslationJobStatus.InProgress, true)]
    [InlineData("InProgress", TranslationJobStatus.Completed, false)]
    [InlineData("Completed", TranslationJobStatus.InProgress, false)]
    public void RequiresTranslator_JobStateAndRequestedStatus_ReturnsExpectedResult(
        string currentStatus,
        TranslationJobStatus newStatus,
        bool expected)
    {
        // Arrange

        // Act
        var result = JobStatusRules.RequiresTranslator(currentStatus, newStatus);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("Certified", JobStatusUpdateResult.Success)]
    [InlineData("Applicant", JobStatusUpdateResult.TranslatorNotCertified)]
    [InlineData("Deleted", JobStatusUpdateResult.TranslatorNotCertified)]
    [InlineData(null, JobStatusUpdateResult.TranslatorNotCertified)]
    public void ValidateTranslator_ExistingTranslator_ReturnsExpectedResult(
        string? status,
        JobStatusUpdateResult expected)
    {
        // Arrange
        var translator = new TranslatorModel { Status = status };

        // Act
        var result = JobStatusRules.ValidateTranslator(translator);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ValidateTranslator_MissingTranslator_ReturnsNotFound()
    {
        // Arrange

        // Act
        var result = JobStatusRules.ValidateTranslator(null);

        // Assert
        Assert.Equal(JobStatusUpdateResult.TranslatorNotFound, result);
    }
}
