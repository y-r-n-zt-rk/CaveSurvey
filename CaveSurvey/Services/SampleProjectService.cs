using CaveSurvey.Data;
using CaveSurvey.Models;

namespace CaveSurvey.Services;

public static class SampleProjectService
{
    private const string PreferenceKey =
        "SampleProjectInstalled";

    private const string FileName =
        "kopek-dudeni.csv";

    private static readonly SemaphoreSlim _lock =
        new(1, 1);

    public static async Task InstallAsync(
        CaveSurveyDatabase database)
    {
        await _lock.WaitAsync();

        try
        {
            if (Preferences.Default.Get(
                    PreferenceKey, false))
            {
                return;
            }

            using var stream =
                await FileSystem.OpenAppPackageFileAsync(
                    FileName);

            var shots = await Task.Run(
                () => SurveyCsvService.Read(stream));

            var project = new CaveProject
            {
                Name = "Köpek Düdeni",

                Location =
                    "Bolkar Mountains, Ulukışla, Niğde",

                Description =
                    "Sample project",

                CreatedAt = DateTime.Now,

                UpdatedAt = DateTime.Now
            };

            await database
                .CreateProjectWithSurveyDataAsync(
                    project,
                    shots);

            Preferences.Default.Set(
                PreferenceKey, true);
        }
        finally
        {
            _lock.Release();
        }
    }
}