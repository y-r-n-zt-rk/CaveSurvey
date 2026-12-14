using SQLite;

namespace CaveSurvey.Models;

public class SrtEditState
{
    [PrimaryKey]
    public int ProjectId { get; set; }

    public bool HasDraft { get; set; }
}