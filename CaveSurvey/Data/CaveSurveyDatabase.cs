using SQLite;
using CaveSurvey.Models;

namespace CaveSurvey.Data;

public class CaveSurveyDatabase
{
    private SQLiteAsyncConnection? _database;

    private readonly SemaphoreSlim _initLock = new(1, 1);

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

            _database = database;
        }
        finally
        {
            _initLock.Release();
        }
    }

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

        return await _database!.DeleteAsync(project);
    }
}