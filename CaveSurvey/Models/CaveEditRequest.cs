namespace CaveSurvey.Models;

public class CaveEditRequest
{
    public string Action { get; set; } = "";

    public string StationName { get; set; } = "";

    public string Direction { get; set; } = "";

    public string WallShotName { get; set; } = "";
    
    public string AnchorPointName { get; set; } = "";

    public double Distance { get; set; }

    public double Compass { get; set; }

    public double Inclination { get; set; }

    public string Notes { get; set; } = "";

    public double? ProjectionValue { get; set; }

    public string SvgContent { get; set; } = "";
}