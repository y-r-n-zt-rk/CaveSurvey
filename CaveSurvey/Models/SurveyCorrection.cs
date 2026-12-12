using SQLite;

namespace CaveSurvey.Models;

public class SurveyCorrection
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ProjectId { get; set; }

    [Indexed]
    public int SurveyShotId { get; set; }

    public bool IsDraft { get; set; }

    // LRUD corrections

    public double? L { get; set; }

    public double? R { get; set; }

    public double? U { get; set; }

    public double? D { get; set; }

    // Wall shot corrections

    public double? Distance { get; set; }

    public double? Compass { get; set; }

    public double? Inclination { get; set; }

    public bool IsDeleted { get; set; }
}