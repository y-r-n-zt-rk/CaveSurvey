
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.Services;

namespace CaveSurvey.ViewModels;

public partial class CaveViewerViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private CaveProject? _project;
    
    public ViewerMode Mode { get; private set; }

    public bool CanEditCave =>
        Mode == ViewerMode.CaveEditor;

    public bool CanEditAnchors =>
        Mode == ViewerMode.SrtEditor;

    [ObservableProperty]
    private string projectName = "";

    [ObservableProperty]
    private string pageTitle = "3D overview";

    [ObservableProperty]
    private bool isBusy;

    public CaveViewerViewModel(CaveSurveyDatabase database)
    {
        _database = database;
    }

    public void Initialize(
        CaveProject project,
        ViewerMode mode)
    {
        _project = project;

        Mode = mode;

        ProjectName = project.Name;

        PageTitle = mode switch
        {
            ViewerMode.Overview => "3D overview",

            ViewerMode.CaveEditor => "3D cave editor",

            ViewerMode.SrtEditor => "3D SRT editor",

            _ => "3D viewer"
        };
    }
    
    public async Task<string> LoadGeometryAsync()
    {
        var project = _project;

        if (project == null)
        {
            throw new InvalidOperationException(
                "No project selected.");
        }

        IsBusy = true;

        try
        {
            var shots = await _database.GetSurveyShotsAsync(
                project.Id);

            var statistics =
                SurveyStatisticsService.Calculate(shots);

            if (!statistics.CanGenerateGeometry)
            {
                throw new InvalidOperationException(
                    "The survey data is incomplete or invalid.");
            }

            return await Task.Run(() =>
            {
                var stations =
                    CaveGeometry.CalculateStations(shots);

                var lrudVectors =
                    CaveGeometry.CalculateLrudVectors(
                        shots,
                        stations);

                var wallMesh =
                    CaveGeometry.GenerateWallMesh(
                        shots,
                        lrudVectors);

                var data = new
                {
                    viewerMode = Mode.ToString(),

                    permissions = new
                    {
                        canEditCave = CanEditCave,

                        canEditAnchors = CanEditAnchors
                    },

                    cameraSettings = new
                    {
                        moveSensitivity =
                            CameraSettingsService.MoveSensitivity,

                        orbitSensitivity =
                            CameraSettingsService.OrbitSensitivity
                    },

                    stations = stations.Values,

                    legs = shots
                        .Where(s => !s.IsEntrance)
                        .Select(s => new
                        {
                            from = s.From,
                            to = s.To,
                            isWallShot = s.IsWallShot
                        })
                        .ToList(),

                    lrudVectors,

                    wallMesh
                };

                return JsonSerializer.Serialize(
                    data,
                    new JsonSerializerOptions
                    {
                        PropertyNamingPolicy =
                            JsonNamingPolicy.CamelCase
                    });
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task Back()
    {
        if (IsBusy)
            return;

        await Shell.Current.GoToAsync("..");
    }
}
