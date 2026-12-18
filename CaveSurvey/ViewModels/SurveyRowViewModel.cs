using CommunityToolkit.Mvvm.ComponentModel;
using CaveSurvey.Models;
using CaveSurvey.Services;
using static CaveSurvey.Services.SurveyInputService;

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
        
        ValidateShotType(shot, $"Row {RowNumber}");
        
        ValidateMeasurements(shot, $"Row {RowNumber}");

        return shot;
    }

    private double? ParseNumber(
        string value,
        string column)
    {
        return SurveyInputService.ParseNumber(
            value,
            column,
            $"Row {RowNumber}",
            acceptDecimalComma: true);
    }
}
