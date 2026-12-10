namespace CaveSurvey.Models;

public class LrudVector
{
    public string StationName { get; set; } = "";

    public string Direction { get; set; } = "";

    public double Length { get; set; }

    public double Compass { get; set; }

    public double Inclination { get; set; }

    public double StartX { get; set; }
    public double StartY { get; set; }
    public double StartZ { get; set; }

    public double EndX { get; set; }
    public double EndY { get; set; }
    public double EndZ { get; set; }
}