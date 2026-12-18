using CaveSurvey.Models;
using SQLite;

namespace CaveSurvey.Data;

public class CaveSurveyDatabase
{
    private SQLiteAsyncConnection? _database;

    private readonly SemaphoreSlim _initLock = new(1, 1);

    public static CaveSurveyDatabase Instance { get; } = new();

    private CaveSurveyDatabase()
    {
    }

    // Database initialization

    private async Task Init()
    {
        await _initLock.WaitAsync();

        try
        {
            if (_database != null)
                return;

            string databasePath = Path.Combine(
                FileSystem.AppDataDirectory,
                "cavesurvey.db3");

            var database = new SQLiteAsyncConnection(
                databasePath);

            await database.CreateTableAsync<CaveProject>();

            await database.CreateTableAsync<SurveyShot>();

            await database.CreateTableAsync<SurveyCorrection>();

            await database.CreateTableAsync<AddedWallShot>();

            await database.CreateTableAsync<CaveEditState>();

            await database.CreateTableAsync<CaveProjection>();

            await database.CreateTableAsync<AddedAnchorPoint>();

            await database.CreateTableAsync<DeletedAnchorPoint>();

            await database.CreateTableAsync<SrtEditState>();

            _database = database;
        }
        finally
        {
            _initLock.Release();
        }
    }

    // PROJECT OPERATIONS

    public async Task<List<CaveProject>> GetProjectsAsync()
    {
        await Init();

        return await _database!
            .Table<CaveProject>()
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<CaveProject?> GetProjectAsync(int id)
    {
        await Init();

        return await _database!
            .Table<CaveProject>()
            .Where(p => p.Id == id)
            .FirstOrDefaultAsync();
    }

    public async Task<int> SaveProjectAsync(CaveProject project)
    {
        await Init();

        project.UpdatedAt = DateTime.Now;

        if (project.Id == 0)
        {
            return await _database!.InsertAsync(project);
        }

        return await _database!.UpdateAsync(project);
    }

    public async Task<int> DeleteProjectAsync(
        CaveProject project)
    {
        await Init();

        int deleted = 0;

        await _database!.RunInTransactionAsync(connection =>
        {
            connection.Execute(
                "DELETE FROM SurveyCorrection WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM AddedWallShot WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM CaveEditState WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM SurveyShot WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM CaveProjection WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM AddedAnchorPoint WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM DeletedAnchorPoint WHERE ProjectId = ?",
                project.Id);

            connection.Execute(
                "DELETE FROM SrtEditState WHERE ProjectId = ?",
                project.Id);

            deleted = connection.Delete(project);
        });

        return deleted;
    }

    // SURVEY DATA OPERATIONS

    public async Task<List<SurveyShot>> GetSurveyShotsAsync(
        int projectId)
    {
        await Init();

        return await _database!
            .Table<SurveyShot>()
            .Where(s => s.ProjectId == projectId)
            .OrderBy(s => s.RowOrder)
            .ToListAsync();
    }

    public async Task SaveSurveyDataAsync(
        int projectId,
        List<SurveyShot> shots)
    {
        await Init();

        await _database!.RunInTransactionAsync(connection =>
        {
            var project = connection.Find<CaveProject>(
                projectId);

            if (project == null)
            {
                throw new InvalidOperationException(
                    "Project was not found.");
            }

            var existingShots = connection
                .Table<SurveyShot>()
                .Where(s => s.ProjectId == projectId)
                .ToList();

            var existingIds = existingShots
                .Select(s => s.Id)
                .ToHashSet();

            var retainedIds = shots
                .Where(s => s.Id != 0)
                .Select(s => s.Id)
                .ToHashSet();

            // Make sure existing rows belong to this project.

            if (!retainedIds.IsSubsetOf(existingIds))
            {
                throw new InvalidOperationException(
                    "Invalid survey row ID.");
            }

            // Delete rows removed from the editor.

            foreach (var existing in existingShots)
            {
                if (!retainedIds.Contains(existing.Id))
                {
                    connection.Execute(
                        @"DELETE FROM SurveyCorrection
                                WHERE ProjectId = ?
                                AND SurveyShotId = ?",
                        projectId,
                        existing.Id);

                    connection.Execute(
                        @"DELETE FROM AddedWallShot
                                WHERE ProjectId = ?
                                AND ParentSurveyShotId = ?",
                        projectId,
                        existing.Id);

                    connection.Execute(
                        @"DELETE FROM AddedAnchorPoint
                                WHERE ProjectId = ?
                                AND ParentSurveyShotId = ?",
                        projectId,
                        existing.Id);

                    connection.Execute(
                        @"DELETE FROM DeletedAnchorPoint
                                WHERE ProjectId = ?
                                AND SurveyShotId = ?",
                        projectId,
                        existing.Id);

                    connection.Delete(existing);
                }
            }

            // Insert new rows and update existing rows.

            for (int i = 0; i < shots.Count; i++)
            {
                var shot = CopySurveyShot(
                    shots[i], projectId, i);

                shot.Id = shots[i].Id;

                if (shot.Id == 0)
                {
                    connection.Insert(shot);
                }
                else
                {
                    var original = existingShots.First(s => s.Id == shot.Id);

                    ReconcileSurveyRow(
                        connection,
                        original,
                        shot);

                    connection.Update(shot);
                }
            }

            ValidateAddedPointNames(
                connection,
                projectId,
                shots);

            project.UpdatedAt = DateTime.Now;

            connection.Update(project);
        });
    }

    // CREATE PROJECT WITH IMPORTED SURVEY DATA

    public async Task CreateProjectWithSurveyDataAsync(
        CaveProject project,
        List<SurveyShot> shots)
    {
        await Init();

        if (project.Id != 0)
        {
            throw new InvalidOperationException(
                "The project already has an ID.");
        }

        try
        {
            await _database!.RunInTransactionAsync(connection =>
            {
                project.CreatedAt = DateTime.Now;
                project.UpdatedAt = DateTime.Now;

                connection.Insert(project);

                for (int i = 0; i < shots.Count; i++)
                {
                    var shot = CopySurveyShot(
                        shots[i], project.Id, i);

                    connection.Insert(shot);
                }
            });
        }
        catch
        {
            project.Id = 0;
            throw;
        }
    }

    // CAVE CORRECTION OPERATIONS

    public async Task<bool> HasCaveDraftAsync(
        int projectId)
    {
        await Init();

        var state = await _database!
            .Table<CaveEditState>()
            .Where(s => s.ProjectId == projectId)
            .FirstOrDefaultAsync();

        return state?.HasDraft == true;
    }

    public async Task<CaveCorrections> GetCaveCorrectionsAsync(
        int projectId,
        bool isDraft)
    {
        await Init();

        var corrections = await _database!
            .Table<SurveyCorrection>()
            .Where(c =>
                c.ProjectId == projectId &&
                c.IsDraft == isDraft)
            .ToListAsync();

        var addedWallShots = await _database!
            .Table<AddedWallShot>()
            .Where(s =>
                s.ProjectId == projectId &&
                s.IsDraft == isDraft)
            .ToListAsync();

        return new CaveCorrections
        {
            Corrections = corrections,
            AddedWallShots = addedWallShots
        };
    }

    public async Task DeleteCaveDraftAsync(
        int projectId)
    {
        await Init();

        await _database!.RunInTransactionAsync(connection =>
        {
            connection.Execute(
                @"DELETE FROM SurveyCorrection
                  WHERE ProjectId = ?
                  AND IsDraft = 1",
                projectId);

            connection.Execute(
                @"DELETE FROM AddedWallShot
                  WHERE ProjectId = ?
                  AND IsDraft = 1",
                projectId);

            connection.InsertOrReplace(
                new CaveEditState
                {
                    ProjectId = projectId,

                    HasDraft = false
                });
        });
    }

    public async Task SaveCaveCorrectionsAsync(
        int projectId,
        CaveCorrections changes,
        bool isDraft)
    {
        await Init();

        await _database!.RunInTransactionAsync(connection =>
        {
            var project = connection.Find<CaveProject>(
                projectId);

            if (project == null)
            {
                throw new InvalidOperationException(
                    "Project was not found.");
            }

            var originalShots = connection
                .Table<SurveyShot>()
                .Where(s => s.ProjectId == projectId)
                .ToList()
                .ToDictionary(s => s.Id);

            var correctedIds = new HashSet<int>();

            foreach (var correction in changes.Corrections)
            {
                if (!originalShots.TryGetValue(
                        correction.SurveyShotId,
                        out var original))
                {
                    throw new InvalidOperationException(
                        "Original survey row was not found.");
                }

                if (!correctedIds.Add(correction.SurveyShotId))
                {
                    throw new InvalidOperationException(
                        "Duplicate survey correction.");
                }

                if (original.IsAnchorPoint)
                {
                    throw new InvalidOperationException(
                        "Anchor points cannot have cave corrections.");
                }

                bool hasLrudCorrection =
                    correction.L.HasValue ||
                    correction.R.HasValue ||
                    correction.U.HasValue ||
                    correction.D.HasValue;

                bool hasWallShotCorrection =
                    correction.Distance.HasValue ||
                    correction.Compass.HasValue ||
                    correction.Inclination.HasValue ||
                    correction.IsDeleted;

                if (original.IsWallShot && hasLrudCorrection)
                {
                    throw new InvalidOperationException(
                        "Wall shots cannot have LRUD corrections.");
                }

                if (!original.IsWallShot && hasWallShotCorrection)
                {
                    throw new InvalidOperationException(
                        "Regular survey shots cannot be modified.");
                }

                ValidateCorrectionDistance(correction.L);
                ValidateCorrectionDistance(correction.R);
                ValidateCorrectionDistance(correction.U);
                ValidateCorrectionDistance(correction.D);

                ValidateCorrectionDistance(correction.Distance);

                ValidateCorrectionAngle(
                    correction.Compass, 0, 360);

                ValidateCorrectionAngle(
                    correction.Inclination, -90, 90);
            }

            var wallShotKeys = new HashSet<string>();

            foreach (var wallShot in changes.AddedWallShots)
            {
                if (!originalShots.TryGetValue(
                        wallShot.ParentSurveyShotId,
                        out var parent) ||
                    !parent.IsRegularStation ||
                    string.IsNullOrWhiteSpace(parent.To))
                {
                    throw new InvalidOperationException(
                        "Invalid wall shot parent station.");
                }

                if (string.IsNullOrWhiteSpace(wallShot.WallShotKey) ||
                    !wallShotKeys.Add(wallShot.WallShotKey))
                {
                    throw new InvalidOperationException(
                        "Invalid or duplicate wall shot key.");
                }

                if (string.IsNullOrWhiteSpace(wallShot.Name) ||
                    !wallShot.Name.Contains(
                        "ws",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Wall shot names must contain 'ws'.");
                }

                if (wallShot.Name.Contains(
                        "ap",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Wall shot names must not contain 'ap'.");
                }

                ValidateCorrectionDistance(wallShot.Distance);

                ValidateCorrectionAngle(
                    wallShot.Compass, 0, 360);

                ValidateCorrectionAngle(
                    wallShot.Inclination, -90, 90);
            }

            // Replace the selected version.

            connection.Execute(
                @"DELETE FROM SurveyCorrection
              WHERE ProjectId = ? AND IsDraft = ?",
                projectId,
                isDraft ? 1 : 0);

            connection.Execute(
                @"DELETE FROM AddedWallShot
              WHERE ProjectId = ? AND IsDraft = ?",
                projectId,
                isDraft ? 1 : 0);

            foreach (var correction in changes.Corrections)
            {
                connection.Insert(new SurveyCorrection
                {
                    ProjectId = projectId,

                    SurveyShotId = correction.SurveyShotId,

                    IsDraft = isDraft,

                    L = correction.L,
                    R = correction.R,
                    U = correction.U,
                    D = correction.D,

                    Distance = correction.Distance,
                    Compass = correction.Compass,
                    Inclination = correction.Inclination,

                    IsDeleted = correction.IsDeleted
                });
            }

            foreach (var wallShot in changes.AddedWallShots)
            {
                connection.Insert(new AddedWallShot
                {
                    ProjectId = projectId,

                    ParentSurveyShotId =
                        wallShot.ParentSurveyShotId,

                    WallShotKey = wallShot.WallShotKey,

                    IsDraft = isDraft,

                    Name = wallShot.Name,

                    Distance = wallShot.Distance,
                    Compass = wallShot.Compass,
                    Inclination = wallShot.Inclination,

                    Notes = wallShot.Notes
                });
            }

            if (!isDraft)
            {
                // Applying changes clears the saved draft.

                connection.Execute(
                    @"DELETE FROM SurveyCorrection
                  WHERE ProjectId = ? AND IsDraft = 1",
                    projectId);

                connection.Execute(
                    @"DELETE FROM AddedWallShot
                  WHERE ProjectId = ? AND IsDraft = 1",
                    projectId);

                project.UpdatedAt = DateTime.Now;

                connection.Update(project);
            }

            connection.InsertOrReplace(new CaveEditState
            {
                ProjectId = projectId,
                HasDraft = isDraft
            });
        });
    }

    // SRT EDITOR OPERATIONS

    public async Task<bool> HasSrtDraftAsync(
        int projectId)
    {
        await Init();

        var state = await _database!
            .Table<SrtEditState>()
            .Where(s => s.ProjectId == projectId)
            .FirstOrDefaultAsync();

        return state?.HasDraft == true;
    }

    public async Task<SrtChanges> GetSrtChangesAsync(
        int projectId,
        bool isDraft)
    {
        await Init();

        var addedAnchors = await _database!
            .Table<AddedAnchorPoint>()
            .Where(a =>
                a.ProjectId == projectId &&
                a.IsDraft == isDraft)
            .ToListAsync();

        var deletedAnchors = await _database!
            .Table<DeletedAnchorPoint>()
            .Where(a =>
                a.ProjectId == projectId &&
                a.IsDraft == isDraft)
            .ToListAsync();

        return new SrtChanges
        {
            AddedAnchorPoints = addedAnchors,

            DeletedAnchorPoints = deletedAnchors
        };
    }

    public async Task DeleteSrtDraftAsync(
        int projectId)
    {
        await Init();

        await _database!.RunInTransactionAsync(connection =>
        {
            connection.Execute(
                @"DELETE FROM AddedAnchorPoint
                  WHERE ProjectId = ?
                  AND IsDraft = 1",
                projectId);

            connection.Execute(
                @"DELETE FROM DeletedAnchorPoint
                  WHERE ProjectId = ?
                  AND IsDraft = 1",
                projectId);

            connection.InsertOrReplace(
                new SrtEditState
                {
                    ProjectId = projectId,

                    HasDraft = false
                });
        });
    }

    public async Task SaveSrtChangesAsync(
        int projectId,
        SrtChanges changes,
        bool isDraft)
    {
        await Init();

        await _database!.RunInTransactionAsync(connection =>
        {
            var project = connection.Find<CaveProject>(
                projectId);

            if (project == null)
            {
                throw new InvalidOperationException(
                    "Project was not found.");
            }

            var originalShots = connection
                .Table<SurveyShot>()
                .Where(s => s.ProjectId == projectId)
                .ToList()
                .ToDictionary(s => s.Id);

            // Validate deleted imported anchors.

            var deletedIds = new HashSet<int>();

            foreach (var deleted in changes.DeletedAnchorPoints)
            {
                if (!originalShots.TryGetValue(
                        deleted.SurveyShotId,
                        out var original) ||
                    !original.IsAnchorPoint ||
                    original.IsWallShot)
                {
                    throw new InvalidOperationException(
                        "Original anchor point was not found.");
                }

                if (!deletedIds.Add(deleted.SurveyShotId))
                {
                    throw new InvalidOperationException(
                        "Duplicate anchor deletion.");
                }
            }

            // Reserve original survey endpoint names.

            var usedNames = originalShots.Values
                .Select(s => s.To)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Validate newly created anchors.

            var anchorKeys = new HashSet<string>();

            foreach (var anchor in changes.AddedAnchorPoints)
            {
                if (!originalShots.TryGetValue(
                        anchor.ParentSurveyShotId,
                        out var parent) ||
                    !parent.IsRegularStation ||
                    string.IsNullOrWhiteSpace(parent.To))
                {
                    throw new InvalidOperationException(
                        "Invalid anchor parent station.");
                }

                if (string.IsNullOrWhiteSpace(
                        anchor.AnchorPointKey) ||
                    !anchorKeys.Add(anchor.AnchorPointKey))
                {
                    throw new InvalidOperationException(
                        "Invalid or duplicate anchor key.");
                }

                if (string.IsNullOrWhiteSpace(anchor.Name) ||
                    !anchor.Name.Contains(
                        "ap",
                        StringComparison.OrdinalIgnoreCase) ||
                    anchor.Name.Contains(
                        "ws",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Anchor names must contain 'ap' " +
                        "and must not contain 'ws'.");
                }

                if (!usedNames.Add(anchor.Name))
                {
                    throw new InvalidOperationException(
                        $"Duplicate anchor name: {anchor.Name}");
                }

                ValidateCorrectionDistance(anchor.Distance);

                ValidateCorrectionAngle(
                    anchor.Compass, 0, 360);

                ValidateCorrectionAngle(
                    anchor.Inclination, -90, 90);
            }

            // Replace the selected version.

            connection.Execute(
                @"DELETE FROM AddedAnchorPoint
              WHERE ProjectId = ? AND IsDraft = ?",
                projectId,
                isDraft ? 1 : 0);

            connection.Execute(
                @"DELETE FROM DeletedAnchorPoint
              WHERE ProjectId = ? AND IsDraft = ?",
                projectId,
                isDraft ? 1 : 0);

            // Save added anchors.

            foreach (var anchor in changes.AddedAnchorPoints)
            {
                connection.Insert(new AddedAnchorPoint
                {
                    ProjectId = projectId,

                    ParentSurveyShotId =
                        anchor.ParentSurveyShotId,

                    AnchorPointKey = anchor.AnchorPointKey,

                    IsDraft = isDraft,

                    Name = anchor.Name,

                    Distance = anchor.Distance,

                    Compass = anchor.Compass,

                    Inclination = anchor.Inclination,

                    Notes = anchor.Notes
                });
            }

            // Save deleted imported anchors.

            foreach (var deleted in changes.DeletedAnchorPoints)
            {
                connection.Insert(new DeletedAnchorPoint
                {
                    ProjectId = projectId,

                    SurveyShotId = deleted.SurveyShotId,

                    IsDraft = isDraft
                });
            }

            if (!isDraft)
            {
                // Applying changes clears the saved draft.

                connection.Execute(
                    @"DELETE FROM AddedAnchorPoint
                  WHERE ProjectId = ? AND IsDraft = 1",
                    projectId);

                connection.Execute(
                    @"DELETE FROM DeletedAnchorPoint
                  WHERE ProjectId = ? AND IsDraft = 1",
                    projectId);

                project.UpdatedAt = DateTime.Now;

                connection.Update(project);
            }

            connection.InsertOrReplace(new SrtEditState
            {
                ProjectId = projectId,

                HasDraft = isDraft
            });
        });
    }

    // PROJECTION OPERATIONS

    public async Task<CaveProjection> SaveProjectionAsync(
        int projectId,
        string svgContent)
    {
        await Init();

        if (string.IsNullOrWhiteSpace(svgContent))
        {
            throw new InvalidOperationException(
                "The projection is empty.");
        }

        var projection = new CaveProjection();

        await _database!.RunInTransactionAsync(connection =>
        {
            var project = connection.Find<CaveProject>(
                projectId);

            if (project == null)
            {
                throw new InvalidOperationException(
                    "Project was not found.");
            }

            var existingNames = connection
                .Table<CaveProjection>()
                .Where(p => p.ProjectId == projectId)
                .ToList()
                .Select(p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            int number = 1;

            while (existingNames.Contains(
                       $"Projection {number}"))
            {
                number++;
            }

            projection = new CaveProjection
            {
                ProjectId = projectId,

                Name = $"Projection {number}",

                SvgContent = svgContent,

                CreatedAt = DateTime.Now
            };

            connection.Insert(projection);
        });

        return projection;
    }

    public async Task<List<CaveProjection>> GetProjectionsAsync(
        int projectId)
    {
        await Init();

        return await _database!
            .Table<CaveProjection>()
            .Where(p => p.ProjectId == projectId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
    }

    public async Task<CaveProjection?> GetProjectionAsync(
        int projectId,
        int projectionId)
    {
        await Init();

        return await _database!
            .Table<CaveProjection>()
            .Where(p =>
                p.ProjectId == projectId &&
                p.Id == projectionId)
            .FirstOrDefaultAsync();
    }

    public async Task RenameProjectionAsync(
        int projectId,
        int projectionId,
        string name)
    {
        await Init();

        name = name.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException(
                "Enter a projection name.");
        }

        await _database!.RunInTransactionAsync(connection =>
        {
            var projection = connection
                .Table<CaveProjection>()
                .FirstOrDefault(p =>
                    p.ProjectId == projectId &&
                    p.Id == projectionId);

            if (projection == null)
            {
                throw new InvalidOperationException(
                    "Projection was not found.");
            }

            bool nameExists = connection
                .Table<CaveProjection>()
                .Where(p => p.ProjectId == projectId)
                .ToList()
                .Any(p =>
                    p.Id != projectionId &&
                    string.Equals(
                        p.Name,
                        name,
                        StringComparison.OrdinalIgnoreCase));

            if (nameExists)
            {
                throw new InvalidOperationException(
                    "A projection with this name already exists.");
            }

            projection.Name = name;

            connection.Update(projection);
        });
    }

    public async Task DeleteProjectionAsync(
        int projectId,
        int projectionId)
    {
        await Init();

        await _database!.ExecuteAsync(
            @"DELETE FROM CaveProjection
          WHERE ProjectId = ? AND Id = ?",
            projectId,
            projectionId);
    }

    // HELPER METHODS

    private static SurveyShot CopySurveyShot(
        SurveyShot source,
        int projectId,
        int rowOrder)
    {
        var shot = source.Copy();

        shot.Id = 0;
        shot.ProjectId = projectId;
        shot.RowOrder = rowOrder;

        return shot;
    }

    private static void ValidateCorrectionDistance(
        double? value)
    {
        if (!value.HasValue)
            return;

        if (!double.IsFinite(value.Value) ||
            value.Value < 0)
        {
            throw new InvalidOperationException(
                "Distance must be a non-negative finite number.");
        }
    }

    private static void ValidateCorrectionAngle(
        double? value,
        double minimum,
        double maximum)
    {
        if (!value.HasValue)
            return;

        if (!double.IsFinite(value.Value) ||
            value.Value < minimum ||
            value.Value > maximum)
        {
            throw new InvalidOperationException(
                $"Angle must be between {minimum} and {maximum}.");
        }
    }

    private static void ReconcileSurveyRow(
        SQLiteConnection connection,
        SurveyShot original,
        SurveyShot updated)
    {
        bool changed =
            original.From != updated.From ||
            original.To != updated.To ||
            original.Distance != updated.Distance ||
            original.Compass != updated.Compass ||
            original.Inclination != updated.Inclination ||
            original.L != updated.L ||
            original.R != updated.R ||
            original.U != updated.U ||
            original.D != updated.D;

        if (!changed)
            return;

        bool typeChanged =
            original.IsWallShot != updated.IsWallShot ||
            original.IsAnchorPoint != updated.IsAnchorPoint;

        var corrections = connection
            .Table<SurveyCorrection>()
            .Where(c =>
                c.ProjectId == original.ProjectId &&
                c.SurveyShotId == original.Id)
            .ToList();

        foreach (var correction in corrections)
        {
            if (typeChanged)
            {
                connection.Delete(correction);
                continue;
            }

            if (original.L != updated.L)
                correction.L = null;

            if (original.R != updated.R)
                correction.R = null;

            if (original.U != updated.U)
                correction.U = null;

            if (original.D != updated.D)
                correction.D = null;

            if (original.Distance != updated.Distance)
                correction.Distance = null;

            if (original.Compass != updated.Compass)
                correction.Compass = null;

            if (original.Inclination != updated.Inclination)
                correction.Inclination = null;

            correction.IsDeleted = false;

            bool hasCorrection =
                correction.L.HasValue ||
                correction.R.HasValue ||
                correction.U.HasValue ||
                correction.D.HasValue ||
                correction.Distance.HasValue ||
                correction.Compass.HasValue ||
                correction.Inclination.HasValue;

            if (hasCorrection)
                connection.Update(correction);
            else
                connection.Delete(correction);
        }

        connection.Execute(
            @"DELETE FROM DeletedAnchorPoint
          WHERE ProjectId = ?
          AND SurveyShotId = ?",
            original.ProjectId,
            original.Id);

        if (!updated.IsRegularStation)
        {
            connection.Execute(
                @"DELETE FROM AddedWallShot
              WHERE ProjectId = ?
              AND ParentSurveyShotId = ?",
                original.ProjectId,
                original.Id);

            connection.Execute(
                @"DELETE FROM AddedAnchorPoint
              WHERE ProjectId = ?
              AND ParentSurveyShotId = ?",
                original.ProjectId,
                original.Id);
        }
    }

    private static void ValidateAddedPointNames(
        SQLiteConnection connection,
        int projectId,
        List<SurveyShot> shots)
    {
        var surveyNames = shots
            .Select(s => s.To)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var wallShotNames = connection
            .Table<AddedWallShot>()
            .Where(s => s.ProjectId == projectId)
            .ToList()
            .Select(s => s.Name);

        var anchorNames = connection
            .Table<AddedAnchorPoint>()
            .Where(a => a.ProjectId == projectId)
            .ToList()
            .Select(a => a.Name);

        foreach (var name in wallShotNames.Concat(anchorNames))
        {
            if (surveyNames.Contains(name))
            {
                throw new InvalidOperationException(
                    $"The name '{name}' is already used by " +
                    "a wall shot or anchor point created in an editor.");
            }
        }
    }
}