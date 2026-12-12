namespace CaveSurvey.Models;

public class CaveCorrections
{
    public List<SurveyCorrection> Corrections { get; set; }
        = new();

    public List<AddedWallShot> AddedWallShots { get; set; }
        = new();
}