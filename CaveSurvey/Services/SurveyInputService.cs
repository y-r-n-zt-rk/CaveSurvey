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
    
    public static string? GetMeasurementError(SurveyShot shot)
    {
        var distances = new (string Name, double? Value)[]
        {
            ("Distance", shot.Distance),
            ("L", shot.L),
            ("R", shot.R),
            ("U", shot.U),
            ("D", shot.D)
        };

        foreach (var (name, value) in distances)
        {
            if (value.HasValue &&
                (!double.IsFinite(value.Value) || value.Value < 0))
            {
                return $"{name} must be a non-negative number.";
            }
        }

        if (shot.Compass.HasValue &&
            (!double.IsFinite(shot.Compass.Value) ||
             shot.Compass.Value < 0 ||
             shot.Compass.Value > 360))
        {
            return "Compass must be between 0 and 360 degrees.";
        }

        if (shot.Inclination.HasValue &&
            (!double.IsFinite(shot.Inclination.Value) ||
             shot.Inclination.Value < -90 ||
             shot.Inclination.Value > 90))
        {
            return "Inclination must be between -90 and 90 degrees.";
        }

        return null;
    }

    public static void ValidateMeasurements(
        SurveyShot shot,
        string location)
    {
        string? error = GetMeasurementError(shot);

        if (error != null)
        {
            throw new FormatException($"{location}: {error}");
        }
    }
}