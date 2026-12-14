using SQLite;

namespace CaveSurvey.Models;

public class CaveProjection
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ProjectId { get; set; }

    public string Name { get; set; } = "";

    public string SvgContent { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}