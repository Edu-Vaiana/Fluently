namespace TranslationManagement.Api.Calculations;

public static class PriceCalculations
{
    private const double PricePerCharacter = 0.01;

    public static double Calculate(string originalContent) =>
        originalContent.Length * PricePerCharacter;
}
