namespace CaveSurvey.Models;

public class Station
{
    public string Name { get; set; } = "";

    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }

    public double L { get; set; }
    public double R { get; set; }
    public double U { get; set; }
    public double D { get; set; }

    public bool IsWallShot { get; set; }

    public string Notes { get; set; } = "";
}