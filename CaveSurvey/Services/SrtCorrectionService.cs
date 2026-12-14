using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class SrtCorrectionService
{
    public static List<SurveyShot> ApplyChanges(
        List<SurveyShot> shots,
        SrtChanges changes)
    {
        var deletedIds = changes.DeletedAnchorPoints
            .Select(a => a.SurveyShotId)
            .ToHashSet();

        var effectiveShots = new List<SurveyShot>();

        // Preserve existing survey data,
        // excluding deleted imported anchors.

        foreach (var shot in shots.OrderBy(s => s.RowOrder))
        {
            if (shot.IsAnchorPoint &&
                deletedIds.Contains(shot.Id))
            {
                continue;
            }

            effectiveShots.Add(CopyShot(shot));
        }

        // Find valid parent stations.

        var stationsById = effectiveShots
            .Where(s => s.IsRegularStation)
            .ToDictionary(s => s.Id);

        // Reserve all existing endpoint names.

        var usedNames = shots
            .Select(s => s.To)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Avoid conflicting with temporary IDs
        // assigned to added wall shots.

        int temporaryId = Math.Min(
            0,
            shots.Select(s => s.Id)
                .DefaultIfEmpty(0)
                .Min()) - 1;

        // Add editor-created anchors.

        foreach (var anchor in changes.AddedAnchorPoints)
        {
            if (!stationsById.TryGetValue(
                    anchor.ParentSurveyShotId,
                    out var parent))
            {
                throw new InvalidOperationException(
                    $"Parent station for {anchor.Name} " +
                    "was not found.");
            }

            if (!usedNames.Add(anchor.Name))
            {
                throw new InvalidOperationException(
                    $"Duplicate anchor name: {anchor.Name}");
            }

            effectiveShots.Add(new SurveyShot
            {
                Id = temporaryId--,

                ProjectId = parent.ProjectId,

                From = parent.To,

                To = anchor.Name,

                Distance = anchor.Distance,

                Compass = anchor.Compass,

                Inclination = anchor.Inclination,

                Notes = anchor.Notes
            });
        }

        // Restore sequential row order.

        for (int i = 0; i < effectiveShots.Count; i++)
        {
            effectiveShots[i].RowOrder = i;
        }

        return effectiveShots;
    }

    private static SurveyShot CopyShot(
        SurveyShot source)
    {
        return new SurveyShot
        {
            Id = source.Id,

            ProjectId = source.ProjectId,

            RowOrder = source.RowOrder,

            From = source.From,

            To = source.To,

            Distance = source.Distance,

            Compass = source.Compass,

            Inclination = source.Inclination,

            L = source.L,

            R = source.R,

            U = source.U,

            D = source.D,

            Notes = source.Notes
        };
    }
}