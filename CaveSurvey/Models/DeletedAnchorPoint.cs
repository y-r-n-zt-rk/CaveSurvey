using SQLite;

namespace CaveSurvey.Models;

public class DeletedAnchorPoint
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ProjectId { get; set; }

    [Indexed]
    public int SurveyShotId { get; set; }

    public bool IsDraft { get; set; }
}