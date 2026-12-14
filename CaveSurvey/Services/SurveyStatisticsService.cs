using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class SurveyStatisticsService
{
    public static SurveyStatistics Calculate(
        List<SurveyShot> shots)
    {
        var statistics = new SurveyStatistics
        {
            HasSurveyData = shots.Count > 0
        };

        var stations = new HashSet<string>();

        var usedNames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var elevations = new Dictionary<string, double>();

        bool validGeometry = true;

        int entranceCount = 0;

        int completeLegCount = 0;

        foreach (var shot in shots)
        {
            // Validate endpoint names.

            if (string.IsNullOrWhiteSpace(shot.To) ||
                !usedNames.Add(shot.To))
            {
                validGeometry = false;
            }

            // A shot cannot be both an anchor and a wall shot.

            if (shot.IsAnchorPoint && shot.IsWallShot)
            {
                validGeometry = false;

                continue;
            }

            // Count regular survey stations.

            if (shot.IsRegularStation)
            {
                if (!string.IsNullOrWhiteSpace(shot.From))
                {
                    stations.Add(shot.From);
                }

                if (!string.IsNullOrWhiteSpace(shot.To))
                {
                    stations.Add(shot.To);
                }
            }

            // Entrance station.

            if (shot.IsEntrance)
            {
                entranceCount++;

                elevations.TryAdd(shot.To, 0);

                continue;
            }

            // Validate the measurements.

            if (!IsCompleteShot(shot))
            {
                validGeometry = false;

                continue;
            }

            // Anchors must not contain LRUD measurements.

            if (shot.IsAnchorPoint &&
                (shot.L.HasValue ||
                 shot.R.HasValue ||
                 shot.U.HasValue ||
                 shot.D.HasValue))
            {
                validGeometry = false;

                continue;
            }

            // Wall shots and anchors require a regular
            // parent station but do not affect length or depth.

            if (shot.IsWallShot || shot.IsAnchorPoint)
            {
                if (!elevations.ContainsKey(shot.From))
                {
                    validGeometry = false;
                }

                continue;
            }

            // Calculate survey length in metres.

            double distance = shot.Distance!.Value / 100.0;

            statistics.TotalLength += distance;

            completeLegCount++;

            // Calculate station elevation.

            if (!elevations.TryGetValue(
                    shot.From, out double fromElevation))
            {
                validGeometry = false;

                continue;
            }

            double inclination =
                shot.Inclination!.Value * Math.PI / 180.0;

            double elevation =
                fromElevation +
                distance * Math.Sin(inclination);

            if (!elevations.TryAdd(shot.To, elevation))
            {
                validGeometry = false;
            }
        }

        statistics.StationCount = stations.Count;

        statistics.CanGenerateGeometry =
            validGeometry &&
            entranceCount == 1 &&
            completeLegCount > 0;

        if (statistics.CanGenerateGeometry)
        {
            statistics.Depth =
                elevations.Values.Max() -
                elevations.Values.Min();
        }

        return statistics;
    }

    private static bool IsCompleteShot(SurveyShot shot)
    {
        return
            !string.IsNullOrWhiteSpace(shot.From) &&
            !string.IsNullOrWhiteSpace(shot.To) &&

            shot.Distance.HasValue &&
            double.IsFinite(shot.Distance.Value) &&
            shot.Distance.Value >= 0 &&

            shot.Compass.HasValue &&
            double.IsFinite(shot.Compass.Value) &&
            shot.Compass.Value >= 0 &&
            shot.Compass.Value <= 360 &&

            shot.Inclination.HasValue &&
            double.IsFinite(shot.Inclination.Value) &&
            shot.Inclination.Value >= -90 &&
            shot.Inclination.Value <= 90;
    }
}