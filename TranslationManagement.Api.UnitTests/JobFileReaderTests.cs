using System.Text;
using System.Xml;
using Moq;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.JobFiles.Models;
using Xunit;

namespace TranslationManagement.Api.UnitTests;

public class JobFileReaderTests
{
    [Fact]
    public async Task ReadAsync_TxtFile_ReturnsContentAndProvidedCustomer()
    {
        // Arrange
        var reader = new TxtJobFileReader();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Hello"));

        // Act
        var file = await reader.ReadAsync(stream, " Customer ", CancellationToken.None);

        // Assert
        Assert.Equal("Hello", file.Content);
        Assert.Equal(" Customer ", file.Customer);
    }

    [Fact]
    public async Task ReadAsync_XmlFile_ReturnsContentAndTrimmedCustomerFromFile()
    {
        // Arrange
        var reader = new XmlJobFileReader();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            "<Job><Content>Hello</Content><Customer> Customer </Customer></Job>"));

        // Act
        var file = await reader.ReadAsync(stream, "ignored", CancellationToken.None);

        // Assert
        Assert.Equal("Hello", file.Content);
        Assert.Equal("Customer", file.Customer);
    }

    [Fact]
    public async Task ReadAsync_MultipleMatchingReaders_RejectsAmbiguousFormat()
    {
        // Arrange
        var importer = new JobFileImporter([new TxtJobFileReader(), new TxtJobFileReader()]);
        using var stream = new MemoryStream();

        // Act
        var exception = await Record.ExceptionAsync(
            () => importer.ReadAsync(stream, "job.txt", "Customer", CancellationToken.None));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Theory]
    [InlineData("job.pdf")]
    [InlineData("job.TXT")]
    public async Task ReadAsync_UnsupportedFileName_ThrowsNotSupportedException(string fileName)
    {
        // Arrange
        var importer = new JobFileImporter([new TxtJobFileReader(), new XmlJobFileReader()]);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Hello"));

        // Act & Assert
        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => importer.ReadAsync(stream, fileName, "Customer", CancellationToken.None));
    }

    [Fact]
    public async Task ReadAsync_InvalidXml_ThrowsXmlException()
    {
        // Arrange
        var reader = new XmlJobFileReader();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<Job>"));

        // Act
        var exception = await Record.ExceptionAsync(
            () => reader.ReadAsync(stream, "Customer", CancellationToken.None));

        // Assert
        Assert.IsType<XmlException>(exception);
    }
}
