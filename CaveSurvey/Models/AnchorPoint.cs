namespace CaveSurvey.Models;

public class AnchorPoint
{
    public string Name { get; set; } = "";

    public string StationName { get; set; } = "";

    public double X { get; set; }

    public double Y { get; set; }

    public double Z { get; set; }

    public double Distance { get; set; }

    public double Compass { get; set; }

    public double Inclination { get; set; }

    public string Notes { get; set; } = "";
}