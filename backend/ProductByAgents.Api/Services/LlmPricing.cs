using System.Globalization;

namespace ProductByAgents.Api.Services;

public static class LlmPricing
{
    public const decimal InputUsdPerMillionTokens = 0.25m;

    public const decimal OutputUsdPerMillionTokens = 1.25m;

    public static decimal Calculate(int inputTokens, int outputTokens)
    {
        var input = Math.Max(inputTokens, 0);
        var output = Math.Max(outputTokens, 0);
        var cost = (input * InputUsdPerMillionTokens + output * OutputUsdPerMillionTokens) / 1_000_000m;
        return decimal.Round(cost, 8, MidpointRounding.AwayFromZero);
    }

    public static string FormatUsd(decimal cost)
    {
        var rounded = decimal.Round(cost, 4, MidpointRounding.AwayFromZero);
        return "$" + rounded.ToString("0.00##", CultureInfo.InvariantCulture);
    }
}
