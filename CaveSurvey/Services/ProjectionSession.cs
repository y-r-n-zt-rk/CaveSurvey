using CaveSurvey.Models;

namespace CaveSurvey.Services;

public class ProjectionSession
{
    private readonly List<SurveyShot> _approvedShots;

    private readonly Dictionary<string, double> _compassOverrides
        = new();

    public bool CompassFlattened { get; private set; }

    public bool InclinationFlattened { get; private set; }

    public ProjectionSession(List<SurveyShot> approvedShots)
    {
        _approvedShots = approvedShots
            .Select(CopyShot)
            .ToList();
    }

    private IEnumerable<SurveyShot> SurveyLegs =>
        _approvedShots.Where(s =>
            !s.IsEntrance && !s.IsWallShot);

    // Global compass override.

    public void SetAllCompass(double? compass)
    {
        ValidateCompass(compass);

        _compassOverrides.Clear();

        CompassFlattened = compass.HasValue;

        if (!compass.HasValue)
            return;

        foreach (var shot in SurveyLegs)
        {
            _compassOverrides[shot.To] = compass.Value;
        }
    }

    // Global inclination override.

    public void SetAllInclination(bool flatten)
    {
        InclinationFlattened = flatten;
    }

    // Individual compass override.

    public void SetStationCompass(
        string stationName,
        double? compass)
    {
        ValidateCompass(compass);

        FindIncomingLeg(stationName);

        if (compass.HasValue)
        {
            _compassOverrides[stationName] =
                compass.Value;
        }
        else
        {
            _compassOverrides.Remove(stationName);
        }

        UpdateFlattenedState();
    }

    // Flip one leg or an entire downstream branch.

    public void FlipCompass(
        string stationName,
        bool includeDownstream)
    {
        if (!CompassFlattened)
        {
            throw new InvalidOperationException(
                "Flatten all compass values before flipping legs.");
        }

        FindIncomingLeg(stationName);

        var pending = new Queue<string>();

        var visited = new HashSet<string>();

        pending.Enqueue(stationName);

        while (pending.Count > 0)
        {
            string name = pending.Dequeue();

            if (!visited.Add(name))
                continue;

            double currentCompass =
                _compassOverrides[name];

            _compassOverrides[name] =
                currentCompass == 0 ? 180 : 0;

            if (!includeDownstream)
                continue;

            foreach (var shot in SurveyLegs.Where(
                         s => s.From == name))
            {
                pending.Enqueue(shot.To);
            }
        }
    }

    // Generate temporary survey data.

    public List<SurveyShot> GetProjectedShots()
    {
        var result = new List<SurveyShot>();

        foreach (var original in _approvedShots)
        {
            var shot = CopyShot(original);

            if (!shot.IsEntrance && !shot.IsWallShot)
            {
                if (_compassOverrides.TryGetValue(
                        shot.To,
                        out double compass))
                {
                    shot.Compass = compass;
                }

                if (InclinationFlattened)
                {
                    shot.Inclination = 0;
                }
            }

            result.Add(shot);
        }

        return result;
    }

    public double? GetOriginalCompass(string stationName)
    {
        return SurveyLegs
            .FirstOrDefault(s => s.To == stationName)
            ?.Compass;
    }

    public double? GetCompassOverride(string stationName)
    {
        return _compassOverrides.TryGetValue(
            stationName,
            out double compass)
                ? compass
                : null;
    }

    private SurveyShot FindIncomingLeg(string stationName)
    {
        return SurveyLegs.FirstOrDefault(
                   s => s.To == stationName)
               ?? throw new InvalidOperationException(
                   "The station has no incoming survey leg.");
    }

    private void UpdateFlattenedState()
    {
        CompassFlattened = SurveyLegs.All(
            s => _compassOverrides.ContainsKey(s.To));
    }

    private static void ValidateCompass(double? compass)
    {
        if (compass.HasValue &&
            compass.Value != 0 &&
            compass.Value != 180)
        {
            throw new InvalidOperationException(
                "Projection compass must be 0 or 180 degrees.");
        }
    }

    private static SurveyShot CopyShot(SurveyShot source)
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