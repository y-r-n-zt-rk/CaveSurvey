
using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class CaveGeometry
{
    public static Dictionary<string, Station> CalculateStations(
        List<SurveyShot> shots)
    {
        var stations = new Dictionary<string, Station>();

        foreach (var shot in shots)
        {
            if (shot.IsAnchorPoint)
                continue;
            
            if (shot.IsEntrance)
            {
                stations[shot.To] = CreateStation(
                    shot, 0, 0, 0);

                continue;
            }

            if (!stations.TryGetValue(shot.From, out var from))
            {
                throw new InvalidOperationException(
                    $"Station {shot.From} was not found.");
            }

            if (shot.Distance == null ||
                shot.Compass == null ||
                shot.Inclination == null)
            {
                throw new InvalidOperationException(
                    $"Incomplete shot: {shot.From} → {shot.To}");
            }

            var (dx, dy, dz) = CalculateOffset(
                shot.Distance.Value / 100.0,
                shot.Compass.Value,
                shot.Inclination.Value);

            stations[shot.To] = CreateStation(
                shot,
                from.X + dx,
                from.Y + dy,
                from.Z + dz);
        }

        return stations;
    }
    
    public static List<AnchorPoint> CalculateAnchorPoints(
        List<SurveyShot> shots,
        Dictionary<string, Station> stations)
    {
        var anchors = new List<AnchorPoint>();

        foreach (var shot in shots.Where(s => s.IsAnchorPoint))
        {
            if (!stations.TryGetValue(
                    shot.From, out var parent) ||
                parent.IsWallShot)
            {
                throw new InvalidOperationException(
                    $"Parent station for {shot.To} was not found.");
            }

            if (shot.Distance == null ||
                shot.Compass == null ||
                shot.Inclination == null)
            {
                throw new InvalidOperationException(
                    $"Incomplete anchor point: {shot.To}");
            }

            var vector = CreateVector(
                parent,
                "AP",
                shot.Distance.Value / 100.0,
                shot.Compass.Value,
                shot.Inclination.Value);

            anchors.Add(new AnchorPoint
            {
                Name = shot.To,

                StationName = shot.From,

                X = vector.EndX,
                Y = vector.EndY,
                Z = vector.EndZ,

                Distance = shot.Distance.Value,

                Compass = shot.Compass.Value,

                Inclination = shot.Inclination.Value,

                Notes = shot.Notes
            });
        }

        return anchors;
    }

    public static List<LrudVector> CalculateLrudVectors(
        List<SurveyShot> shots,
        Dictionary<string, Station> stations)
    {
        var vectors = new List<LrudVector>();

        foreach (var station in stations.Values)
        {
            if (station.IsWallShot)
                continue;

            var incoming = shots.FirstOrDefault(s =>
                s.To == station.Name &&
                s.IsSurveyLeg);

            var outgoing = shots.FirstOrDefault(s =>
                s.From == station.Name &&
                s.IsSurveyLeg);

            double bearing = CalculateBisector(
                incoming?.Compass,
                outgoing?.Compass);

            vectors.Add(CreateVector(
                station,
                "L",
                station.L,
                NormalizeCompass(bearing - 90),
                0));

            vectors.Add(CreateVector(
                station,
                "R",
                station.R,
                NormalizeCompass(bearing + 90),
                0));

            vectors.Add(CreateVector(
                station,
                "U",
                station.U,
                0,
                90));

            vectors.Add(CreateVector(
                station,
                "D",
                station.D,
                0,
                -90));
        }

        return vectors;
    }

    // Generate polygonal cave walls.
    public static CaveMesh GenerateWallMesh(
        List<SurveyShot> shots,
        List<LrudVector> vectors)
    {
        var mesh = new CaveMesh();

        // Cross-section order.
        string[] directions = { "U", "R", "D", "L" };

        // Store the first vertex index of each station.
        var ringIndices = new Dictionary<string, int>();

        // Group LRUD vectors by station.
        var stationGroups = vectors.GroupBy(
            v => v.StationName);

        // Create four vertices for each station.
        foreach (var group in stationGroups)
        {
            var ring = group.ToDictionary(
                v => v.Direction);

            if (!directions.All(d => ring.ContainsKey(d)))
                continue;

            int startIndex = mesh.Vertices.Count / 3;

            ringIndices[group.Key] = startIndex;

            foreach (string direction in directions)
            {
                var vector = ring[direction];

                mesh.Vertices.Add(vector.EndX);
                mesh.Vertices.Add(vector.EndY);
                mesh.Vertices.Add(vector.EndZ);
            }
        }

        // Connect cross-sections along survey legs.
        foreach (var shot in shots)
        {
            if (!shot.IsSurveyLeg)
                continue;

            if (!ringIndices.TryGetValue(
                    shot.From, out int fromIndex))
                continue;

            if (!ringIndices.TryGetValue(
                    shot.To, out int toIndex))
                continue;

            // Four wall polygons per survey leg.
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;

                int a = fromIndex + i;
                int b = fromIndex + next;
                int c = toIndex + next;
                int d = toIndex + i;

                // First triangle.
                AddTriangle(mesh, a, b, c);

                // Second triangle.
                AddTriangle(mesh, a, c, d);
            }
        }

        return mesh;
    }

    // Add a triangle unless its area is effectively zero.
    private static void AddTriangle(
        CaveMesh mesh,
        int a,
        int b,
        int c)
    {
        double abX =
            mesh.Vertices[b * 3] -
            mesh.Vertices[a * 3];

        double abY =
            mesh.Vertices[b * 3 + 1] -
            mesh.Vertices[a * 3 + 1];

        double abZ =
            mesh.Vertices[b * 3 + 2] -
            mesh.Vertices[a * 3 + 2];

        double acX =
            mesh.Vertices[c * 3] -
            mesh.Vertices[a * 3];

        double acY =
            mesh.Vertices[c * 3 + 1] -
            mesh.Vertices[a * 3 + 1];

        double acZ =
            mesh.Vertices[c * 3 + 2] -
            mesh.Vertices[a * 3 + 2];

        // Cross product.
        double crossX = abY * acZ - abZ * acY;
        double crossY = abZ * acX - abX * acZ;
        double crossZ = abX * acY - abY * acX;

        double areaSquared =
            crossX * crossX +
            crossY * crossY +
            crossZ * crossZ;

        // Ignore collapsed triangles.
        if (areaSquared < 1e-16)
            return;

        mesh.Indices.Add(a);
        mesh.Indices.Add(b);
        mesh.Indices.Add(c);
    }

    private static double CalculateBisector(
        double? incoming,
        double? outgoing)
    {
        if (incoming == null)
            return NormalizeCompass(outgoing ?? 0);

        if (outgoing == null)
            return NormalizeCompass(incoming.Value);

        double a = ToRadians(incoming.Value);
        double b = ToRadians(outgoing.Value);

        double x = Math.Sin(a) + Math.Sin(b);
        double z = Math.Cos(a) + Math.Cos(b);

        if (Math.Sqrt(x * x + z * z) < 0.000001)
            return NormalizeCompass(incoming.Value);

        double average = Math.Atan2(x, z);

        return NormalizeCompass(
            average * 180.0 / Math.PI);
    }

    public static LrudVector CreateVector(
        Station station,
        string direction,
        double length,
        double compass,
        double inclination)
    {
        var (dx, dy, dz) = CalculateOffset(
            length,
            compass,
            inclination);

        return new LrudVector
        {
            StationName = station.Name,
            Direction = direction,

            Length = length,
            Compass = compass,
            Inclination = inclination,

            StartX = station.X,
            StartY = station.Y,
            StartZ = station.Z,

            EndX = station.X + dx,
            EndY = station.Y + dy,
            EndZ = station.Z + dz
        };
    }

    private static Station CreateStation(
        SurveyShot shot,
        double x,
        double y,
        double z)
    {
        return new Station
        {
            Name = shot.To,

            X = x,
            Y = y,
            Z = z,

            L = (shot.L ?? 0) / 100.0,
            R = (shot.R ?? 0) / 100.0,
            U = (shot.U ?? 0) / 100.0,
            D = (shot.D ?? 0) / 100.0,

            IsWallShot = shot.IsWallShot,
            Notes = shot.Notes
        };
    }

    private static double NormalizeCompass(double degrees)
    {
        return (degrees % 360 + 360) % 360;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }
    
    private static (double X, double Y, double Z) CalculateOffset(
        double distance,
        double compass,
        double inclination)
    {
        double a = ToRadians(compass);
        double i = ToRadians(inclination);

        double horizontal = distance * Math.Cos(i);

        double x = horizontal * Math.Sin(a);
        double y = distance * Math.Sin(i);
        double z = -horizontal * Math.Cos(a);

        return (x, y, z);
    }
}
