using System.Globalization;
using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class SurveyInputService
{
    public static double? ParseNumber(
        string value,
        string column,
        string location,
        bool acceptDecimalComma = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string normalized = value.Trim();

        if (acceptDecimalComma)
            normalized = normalized.Replace(',', '.');

        bool parsed = double.TryParse(
            normalized,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double number);

        if (!parsed || !double.IsFinite(number))
        {
            throw new FormatException(
                $"{location}, column {column}: " +
                $"'{value}' is not a valid number.");
        }

        return number;
    }

    public static string FormatNumber(double? value)
    {
        return value?.ToString(
            CultureInfo.InvariantCulture) ?? "";
    }

    public static void ValidateShotType(
        SurveyShot shot,
        string location)
    {
        if (shot.IsAnchorPoint && shot.IsWallShot)
        {
            throw new FormatException(
                $"{location}: A shot cannot be both " +
                "an anchor point and a wall shot.");
        }

        if (shot.IsAnchorPoint &&
            (shot.L.HasValue ||
             shot.R.HasValue ||
             shot.U.HasValue ||
             shot.D.HasValue))
        {
            throw new FormatException(
                $"{location}: Anchor points must not " +
                "contain LRUD measurements.");
        }
    }
}