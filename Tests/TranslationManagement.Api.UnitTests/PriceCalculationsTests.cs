using TranslationManagement.Api.Calculations;
using Xunit;

namespace TranslationManagement.Api.UnitTests;

public class PriceCalculationsTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("A", 0.01)]
    [InlineData("Hello", 0.05)]
    [InlineData("A B", 0.03)]
    [InlineData("\uD83D\uDE00", 0.02)]
    public void Calculate_TextContent_ReturnsPriceBasedOnLength(string text, double expectedPrice)
    {
        // Arrange

        // Act
        var price = PriceCalculations.Calculate(text);

        // Assert
        Assert.Equal(expectedPrice, price, 10);
    }
}
