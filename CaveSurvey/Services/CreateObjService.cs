using System.Globalization;
using System.Text;
using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class CaveObjService
{
    public static string Write(
        List<SurveyShot> shots,
        Dictionary<string, Station> stations,
        List<LrudVector> lrudVectors,
        CaveMesh wallMesh,
        ObjExportOptions options)
    {
        if (!options.HasSelection)
        {
            throw new InvalidOperationException(
                "Select at least one geometry type.");
        }

        var vertices = new StringBuilder();

        var geometry = new StringBuilder();

        var vertexIndices =
            new Dictionary<(double X, double Y, double Z), int>();

        int vertexCount = 0;

        int elementCount = 0;

        int AddVertex(double x, double y, double z)
        {
            var position = (x, y, z);

            if (vertexIndices.TryGetValue(
                    position, out int existingIndex))
            {
                return existingIndex;
            }

            vertexCount++;

            vertexIndices.Add(position, vertexCount);

            vertices.AppendLine(
                FormattableString.Invariant(
                    $"v {x:G17} {y:G17} {z:G17}"));

            return vertexCount;
        }

        int AddStationVertex(Station station)
        {
            return AddVertex(
                station.X,
                station.Y,
                station.Z);
        }

        void AddGroup(string name)
        {
            geometry.AppendLine();

            geometry.AppendLine($"g {name}");
        }

        void AddLine(int start, int end)
        {
            if (start == end)
                return;

            geometry.AppendLine($"l {start} {end}");

            elementCount++;
        }

        void AddFace(int a, int b, int c)
        {
            if (a == b || b == c || a == c)
                return;

            geometry.AppendLine($"f {a} {b} {c}");

            elementCount++;
        }

        void AddPoint(string name, int index)
        {
            geometry.AppendLine(
                $"o {MakeObjectName(name)}");

            geometry.AppendLine($"p {index}");

            elementCount++;
        }

        // Wall mesh vertices.

        var wallVertexIndices = new List<int>();

        if (options.IncludeWalls ||
            options.IncludeWireframe)
        {
            for (int i = 0;
                 i < wallMesh.Vertices.Count;
                 i += 3)
            {
                wallVertexIndices.Add(
                    AddVertex(
                        wallMesh.Vertices[i],
                        wallMesh.Vertices[i + 1],
                        wallMesh.Vertices[i + 2]));
            }
        }

        // Cave walls.

        if (options.IncludeWalls)
        {
            AddGroup("CaveWalls");

            for (int i = 0;
                 i < wallMesh.Indices.Count;
                 i += 3)
            {
                int a =
                    wallVertexIndices[wallMesh.Indices[i]];

                int b =
                    wallVertexIndices[wallMesh.Indices[i + 1]];

                int c =
                    wallVertexIndices[wallMesh.Indices[i + 2]];

                AddFace(a, b, c);
            }
        }

        // Wireframe.

        if (options.IncludeWireframe)
        {
            AddGroup("Wireframe");

            var edges = new HashSet<(int A, int B)>();

            void AddEdge(int a, int b)
            {
                if (a == b)
                    return;

                var edge = (
                    Math.Min(a, b),
                    Math.Max(a, b));

                if (edges.Add(edge))
                {
                    AddLine(edge.Item1, edge.Item2);
                }
            }

            for (int i = 0;
                 i < wallMesh.Indices.Count;
                 i += 3)
            {
                int a =
                    wallVertexIndices[wallMesh.Indices[i]];

                int b =
                    wallVertexIndices[wallMesh.Indices[i + 1]];

                int c =
                    wallVertexIndices[wallMesh.Indices[i + 2]];

                AddEdge(a, b);

                AddEdge(b, c);

                AddEdge(c, a);
            }
        }

        // Survey centerline.

        if (options.IncludeCenterline)
        {
            AddGroup("Centerline");

            foreach (var shot in shots)
            {
                if (shot.IsEntrance || shot.IsWallShot)
                    continue;

                if (!stations.TryGetValue(
                        shot.From, out var from) ||
                    !stations.TryGetValue(
                        shot.To, out var to))
                {
                    continue;
                }

                AddLine(
                    AddStationVertex(from),
                    AddStationVertex(to));
            }
        }

        // Wall-shot vectors.

        if (options.IncludeWallShotVectors)
        {
            AddGroup("WallShotVectors");

            foreach (var shot in shots)
            {
                if (!shot.IsWallShot)
                    continue;

                if (!stations.TryGetValue(
                        shot.From, out var from) ||
                    !stations.TryGetValue(
                        shot.To, out var to))
                {
                    continue;
                }

                AddLine(
                    AddStationVertex(from),
                    AddStationVertex(to));
            }
        }

        // LRUD vectors.

        if (options.IncludeLrudVectors)
        {
            AddGroup("LRUDVectors");

            foreach (var vector in lrudVectors)
            {
                if (vector.Length <= 0)
                    continue;

                int start = AddVertex(
                    vector.StartX,
                    vector.StartY,
                    vector.StartZ);

                int end = AddVertex(
                    vector.EndX,
                    vector.EndY,
                    vector.EndZ);

                AddLine(start, end);
            }
        }

        // Named point objects are written last.

        // Survey stations.

        if (options.IncludeStations)
        {
            foreach (var station in stations.Values)
            {
                if (station.IsWallShot)
                    continue;

                AddGroup("Stations");

                AddPoint(
                    station.Name,
                    AddStationVertex(station));
            }
        }

        // Wall-shot endpoints.

        if (options.IncludeWallShotEndpoints)
        {
            foreach (var station in stations.Values)
            {
                if (!station.IsWallShot)
                    continue;

                AddGroup("WallShotEndpoints");

                AddPoint(
                    station.Name,
                    AddStationVertex(station));
            }
        }

        // LRUD endpoints.

        if (options.IncludeLrudEndpoints)
        {
            foreach (var vector in lrudVectors)
            {
                if (vector.Length <= 0)
                    continue;

                AddGroup("LRUDEndpoints");

                string name =
                    $"{vector.StationName}_{vector.Direction}";

                int index = AddVertex(
                    vector.EndX,
                    vector.EndY,
                    vector.EndZ);

                AddPoint(name, index);
            }
        }

        if (elementCount == 0)
        {
            throw new InvalidOperationException(
                "The selected geometry contains no exportable elements.");
        }

        return vertices.ToString() +
               geometry.ToString();
    }

    private static string MakeObjectName(string name)
    {
        return string.Concat(
            name.Select(c =>
                char.IsWhiteSpace(c) ||
                char.IsControl(c) ||
                c == '#'
                    ? '_'
                    : c));
    }
}