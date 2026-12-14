namespace CaveSurvey.Models;

public class ObjExportOptions
{
    public bool IncludeWalls { get; set; } = true;

    public bool IncludeWireframe { get; set; }

    public bool IncludeStations { get; set; }

    public bool IncludeCenterline { get; set; }

    public bool IncludeWallShotVectors { get; set; }

    public bool IncludeWallShotEndpoints { get; set; }

    public bool IncludeLrudVectors { get; set; }

    public bool IncludeLrudEndpoints { get; set; }

    public bool HasSelection =>
        IncludeWalls ||
        IncludeWireframe ||
        IncludeStations ||
        IncludeCenterline ||
        IncludeWallShotVectors ||
        IncludeWallShotEndpoints ||
        IncludeLrudVectors ||
        IncludeLrudEndpoints;
}