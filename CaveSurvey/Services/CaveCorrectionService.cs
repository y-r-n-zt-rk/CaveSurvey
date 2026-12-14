using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class CaveCorrectionService
{
    public static List<SurveyShot> ApplyCorrections(
        List<SurveyShot> originalShots,
        CaveCorrections changes)
    {
        var corrections = changes.Corrections
            .ToDictionary(c => c.SurveyShotId);

        var effectiveShots = new List<SurveyShot>();

        foreach (var original in originalShots
                     .OrderBy(s => s.RowOrder))
        {
            var shot = CopyShot(original);

            if (!original.IsAnchorPoint &&
                corrections.TryGetValue(
                    original.Id,
                    out var correction))
            {
                if (original.IsWallShot)
                {
                    if (correction.IsDeleted)
                        continue;

                    shot.Distance =
                        correction.Distance ?? original.Distance;

                    shot.Compass =
                        correction.Compass ?? original.Compass;

                    shot.Inclination =
                        correction.Inclination ?? original.Inclination;
                }
                else
                {
                    shot.L = correction.L ?? original.L;
                    shot.R = correction.R ?? original.R;
                    shot.U = correction.U ?? original.U;
                    shot.D = correction.D ?? original.D;
                }
            }

            effectiveShots.Add(shot);
        }

        var stationsById = effectiveShots
            .Where(s => s.IsRegularStation)
            .ToDictionary(s => s.Id);

        var usedNames = effectiveShots
            .Select(s => s.To)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int temporaryId = -1;

        foreach (var added in changes.AddedWallShots)
        {
            if (!stationsById.TryGetValue(
                    added.ParentSurveyShotId,
                    out var parent))
            {
                throw new InvalidOperationException(
                    $"Parent station for {added.Name} was not found.");
            }

            if (!usedNames.Add(added.Name))
            {
                throw new InvalidOperationException(
                    $"Duplicate wall shot name: {added.Name}");
            }

            effectiveShots.Add(new SurveyShot
            {
                Id = temporaryId--,

                ProjectId = parent.ProjectId,

                From = parent.To,

                To = added.Name,

                Distance = added.Distance,

                Compass = added.Compass,

                Inclination = added.Inclination,

                Notes = added.Notes
            });
        }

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