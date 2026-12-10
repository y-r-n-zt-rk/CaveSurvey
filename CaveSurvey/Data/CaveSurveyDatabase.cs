using SQLite;
using CaveSurvey.Models;

namespace CaveSurvey.Data;

public class CaveSurveyDatabase
{
    private SQLiteAsyncConnection? _database;

    private readonly SemaphoreSlim _initLock = new(1, 1);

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

    public async Task<int> DeleteProjectAsync(CaveProject project)
    {
        await Init();

        int deleted = 0;

        await _database!.RunInTransactionAsync(connection =>
        {
            connection.Execute(
                "DELETE FROM SurveyShot WHERE ProjectId = ?",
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

    public async Task<int> GetSurveyShotCountAsync(
        int projectId)
    {
        await Init();

        return await _database!
            .Table<SurveyShot>()
            .Where(s => s.ProjectId == projectId)
            .CountAsync();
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
                    connection.Update(shot);
                }
            }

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

    // HELPER METHODS

    private static SurveyShot CopySurveyShot(
        SurveyShot source,
        int projectId,
        int rowOrder)
    {
        return new SurveyShot
        {
            ProjectId = projectId,
            RowOrder = rowOrder,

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
