namespace CaveSurvey.Models;

public class CaveMesh
{
    public List<double> Vertices { get; set; } = new();

    public List<int> Indices { get; set; } = new();
}