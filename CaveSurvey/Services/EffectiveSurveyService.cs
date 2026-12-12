using CaveSurvey.Data;
using CaveSurvey.Models;

namespace CaveSurvey.Services;

public class EffectiveSurveyService
{
    private readonly CaveSurveyDatabase _database;

    public EffectiveSurveyService(
        CaveSurveyDatabase database)
    {
        _database = database;
    }

    public async Task<List<SurveyShot>> GetApprovedShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var corrections =
            await _database.GetCaveCorrectionsAsync(
                projectId,
                false);

        return CaveCorrectionService.ApplyCorrections(
            originalShots,
            corrections);
    }

    public async Task<List<SurveyShot>> GetEditorShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var corrections =
            await _database.GetEditorCorrectionsAsync(
                projectId);

        return CaveCorrectionService.ApplyCorrections(
            originalShots,
            corrections);
    }
}