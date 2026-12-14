using SQLite;

namespace CaveSurvey.Models;

public class AddedAnchorPoint
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ProjectId { get; set; }

    [Indexed]
    public int ParentSurveyShotId { get; set; }

    public string AnchorPointKey { get; set; } =
        Guid.NewGuid().ToString("N");

    public bool IsDraft { get; set; }

    public string Name { get; set; } = "";

    public double Distance { get; set; }

    public double Compass { get; set; }

    public double Inclination { get; set; }

    public string Notes { get; set; } = "";
}