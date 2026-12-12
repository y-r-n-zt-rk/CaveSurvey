namespace CaveSurvey.Models;

public class CaveEditRequest
{
    public string Action { get; set; } = "";

    public string StationName { get; set; } = "";

    public string Direction { get; set; } = "";

    public double Distance { get; set; }
}