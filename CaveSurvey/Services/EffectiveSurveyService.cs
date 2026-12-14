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

    // Approved cave and SRT changes.

    public async Task<List<SurveyShot>> GetApprovedShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var caveCorrections =
            await _database.GetCaveCorrectionsAsync(
                projectId,
                false);

        var srtChanges =
            await _database.GetSrtChangesAsync(
                projectId,
                false);

        var caveShots =
            CaveCorrectionService.ApplyCorrections(
                originalShots,
                caveCorrections);

        return SrtCorrectionService.ApplyChanges(
            caveShots,
            srtChanges);
    }

    // Cave editor draft and approved SRT changes.

    public async Task<List<SurveyShot>> GetEditorShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var caveCorrections =
            await _database.GetEditorCorrectionsAsync(
                projectId);

        var srtChanges =
            await _database.GetSrtChangesAsync(
                projectId,
                false);

        var caveShots =
            CaveCorrectionService.ApplyCorrections(
                originalShots,
                caveCorrections);

        return SrtCorrectionService.ApplyChanges(
            caveShots,
            srtChanges);
    }

    // Approved cave corrections and SRT editor draft.

    public async Task<List<SurveyShot>> GetSrtEditorShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var caveCorrections =
            await _database.GetCaveCorrectionsAsync(
                projectId,
                false);

        var srtChanges =
            await _database.GetSrtEditorChangesAsync(
                projectId);

        var caveShots =
            CaveCorrectionService.ApplyCorrections(
                originalShots,
                caveCorrections);

        return SrtCorrectionService.ApplyChanges(
            caveShots,
            srtChanges);
    }

    // Approved cave corrections without SRT changes.
    // Used as the foundation for an active SRT session.

    public async Task<List<SurveyShot>> GetSrtBaseShotsAsync(
        int projectId)
    {
        var originalShots =
            await _database.GetSurveyShotsAsync(projectId);

        var caveCorrections =
            await _database.GetCaveCorrectionsAsync(
                projectId,
                false);

        return CaveCorrectionService.ApplyCorrections(
            originalShots,
            caveCorrections);
    }
}