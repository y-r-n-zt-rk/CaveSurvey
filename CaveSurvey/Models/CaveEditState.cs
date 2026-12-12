using SQLite;

namespace CaveSurvey.Models;

public class CaveEditState
{
    [PrimaryKey]
    public int ProjectId { get; set; }

    public bool HasDraft { get; set; }
}