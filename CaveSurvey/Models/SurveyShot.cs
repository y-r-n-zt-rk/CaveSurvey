using SQLite;

namespace CaveSurvey.Models;

public class SurveyShot
{
    // Internal database fields

    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ProjectId { get; set; }

    public int RowOrder { get; set; }

    // Survey measurements

    public string From { get; set; } = "";

    public string To { get; set; } = "";

    public double? Distance { get; set; }

    public double? Compass { get; set; }

    public double? Inclination { get; set; }

    public double? L { get; set; }

    public double? R { get; set; }

    public double? U { get; set; }

    public double? D { get; set; }

    public string Notes { get; set; } = "";
    
    public SurveyShot Copy()
    {
        return (SurveyShot)MemberwiseClone();
    }

    // Calculated properties

    [Ignore]
    public bool IsWallShot =>
        To.Contains("ws", StringComparison.OrdinalIgnoreCase);

    [Ignore]
    public bool IsAnchorPoint =>
        To.Contains("ap", StringComparison.OrdinalIgnoreCase);

    [Ignore]
    public bool IsRegularStation =>
        !IsWallShot && !IsAnchorPoint;

    [Ignore]
    public bool IsEntrance =>
        IsRegularStation &&
        string.IsNullOrWhiteSpace(From) &&
        !string.IsNullOrWhiteSpace(To);

    [Ignore]
    public bool IsSurveyLeg =>
        IsRegularStation && !IsEntrance;
}