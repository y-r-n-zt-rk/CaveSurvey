
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CaveSurvey.Models;

namespace CaveSurvey.ViewModels;

public partial class SurveyRowViewModel : ObservableObject
{
    public int Id { get; set; }

    [ObservableProperty]
    private int rowNumber;

    [ObservableProperty]
    private string from = "";

    [ObservableProperty]
    private string to = "";

    [ObservableProperty]
    private string distance = "";

    [ObservableProperty]
    private string compass = "";

    [ObservableProperty]
    private string inclination = "";

    [ObservableProperty]
    private string l = "";

    [ObservableProperty]
    private string r = "";

    [ObservableProperty]
    private string u = "";

    [ObservableProperty]
    private string d = "";

    [ObservableProperty]
    private string notes = "";

    public static SurveyRowViewModel ConvertShot(
        SurveyShot shot)
    {
        return new SurveyRowViewModel
        {
            Id = shot.Id,

            RowNumber = shot.RowOrder + 1,

            From = shot.From,

            To = shot.To,

            Distance = FormatNumber(shot.Distance),

            Compass = FormatNumber(shot.Compass),

            Inclination = FormatNumber(shot.Inclination),

            L = FormatNumber(shot.L),

            R = FormatNumber(shot.R),

            U = FormatNumber(shot.U),

            D = FormatNumber(shot.D),

            Notes = shot.Notes
        };
    }

    public SurveyShot MakeShot(
        int projectId,
        int rowOrder)
    {
        var shot = new SurveyShot
        {
            Id = Id,

            ProjectId = projectId,

            RowOrder = rowOrder,

            From = From.Trim(),

            To = To.Trim(),

            Distance = ParseNumber(Distance, "Distance"),

            Compass = ParseNumber(Compass, "Compass"),

            Inclination = ParseNumber(
                Inclination, "Inclination"),

            L = ParseNumber(L, "L"),

            R = ParseNumber(R, "R"),

            U = ParseNumber(U, "U"),

            D = ParseNumber(D, "D"),

            Notes = Notes
        };
        
        if (shot.IsAnchorPoint && shot.IsWallShot)
        {
            throw new FormatException(
                $"Row {RowNumber}: A shot cannot be both " +
                "an anchor point and a wall shot.");
        }

        if (shot.IsAnchorPoint &&
            (shot.L.HasValue ||
             shot.R.HasValue ||
             shot.U.HasValue ||
             shot.D.HasValue))
        {
            throw new FormatException(
                $"Row {RowNumber}: Anchor points must not " +
                "contain LRUD measurements.");
        }

        return shot;
    }

    private static string FormatNumber(double? value)
    {
        return value?.ToString(
            CultureInfo.InvariantCulture) ?? "";
    }

    private double? ParseNumber(
        string value,
        string column)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // Accept both decimal points and decimal commas.

        string normalized = value.Trim().Replace(',', '.');

        bool parsed = double.TryParse(
            normalized,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double number);

        if (!parsed || !double.IsFinite(number))
        {
            throw new FormatException(
                $"Row {RowNumber}, column {column}: " +
                $"'{value}' is not a valid number.");
        }

        return number;
    }
}
