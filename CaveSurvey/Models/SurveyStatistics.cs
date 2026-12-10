namespace CaveSurvey.Models;

public class SurveyStatistics
{
    public int StationCount { get; set; }

    public double TotalLength { get; set; }

    public double? Depth { get; set; }

    public bool HasSurveyData { get; set; }

    public bool CanGenerateGeometry { get; set; }
}