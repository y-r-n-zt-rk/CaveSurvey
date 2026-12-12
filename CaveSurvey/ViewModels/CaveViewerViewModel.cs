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

    private readonly EffectiveSurveyService _effectiveSurveyService;

    private CaveProject? _project;

    private List<SurveyShot>? _originalShots;

    private CaveCorrections? _sessionCorrections;

    [ObservableProperty] private bool hasUnsavedChanges;

    public ViewerMode Mode { get; private set; }

    public bool CanEditCave =>
        Mode == ViewerMode.CaveEditor;

    public bool CanEditAnchors =>
        Mode == ViewerMode.SrtEditor;

    [ObservableProperty] private string projectName = "";

    [ObservableProperty] private string pageTitle = "3D overview";

    [ObservableProperty] private bool isBusy;

    public CaveViewerViewModel(
        CaveSurveyDatabase database)
    {
        _database = database;

        _effectiveSurveyService =
            new EffectiveSurveyService(database);
    }

    public void Initialize(
        CaveProject project,
        ViewerMode mode)
    {
        _project = project;

        _originalShots = null;

        _sessionCorrections = null;

        HasUnsavedChanges = false;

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
            List<SurveyShot> shots;

            if (Mode == ViewerMode.CaveEditor)
            {
                _originalShots ??=
                    await _database.GetSurveyShotsAsync(project.Id);

                _sessionCorrections ??=
                    await _database.GetEditorCorrectionsAsync(project.Id);

                shots = CaveCorrectionService.ApplyCorrections(
                    _originalShots,
                    _sessionCorrections);
            }
            else
            {
                shots =
                    await _effectiveSurveyService.GetApprovedShotsAsync(
                        project.Id);
            }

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

    public void EditLrudDistance(
        string stationName,
        string direction,
        double distance)
    {
        if (!CanEditCave)
        {
            throw new InvalidOperationException(
                "Editing is not available in this viewer.");
        }

        if (_originalShots == null ||
            _sessionCorrections == null)
        {
            throw new InvalidOperationException(
                "The editing session is not initialized.");
        }

        if (!double.IsFinite(distance) || distance < 0)
        {
            throw new InvalidOperationException(
                "Distance must be a non-negative number.");
        }

        if (direction is not ("L" or "R" or "U" or "D"))
        {
            throw new InvalidOperationException(
                "Invalid LRUD direction.");
        }

        var original = _originalShots.FirstOrDefault(s =>
            !s.IsWallShot &&
            s.To == stationName);

        if (original == null)
        {
            throw new InvalidOperationException(
                "Station was not found.");
        }

        var correction = _sessionCorrections.Corrections
            .FirstOrDefault(c =>
                c.SurveyShotId == original.Id);

        double? originalDistance = direction switch
        {
            "L" => original.L,
            "R" => original.R,
            "U" => original.U,
            "D" => original.D,
            _ => null
        };

        double? currentCorrection = direction switch
        {
            "L" => correction?.L,
            "R" => correction?.R,
            "U" => correction?.U,
            "D" => correction?.D,
            _ => null
        };

        double currentDistance =
            currentCorrection ?? originalDistance ?? 0;

        if (currentDistance == distance)
            return;

        if (correction == null)
        {
            correction = new SurveyCorrection
            {
                ProjectId = original.ProjectId,

                SurveyShotId = original.Id
            };

            _sessionCorrections.Corrections.Add(correction);
        }

        double? newValue =
            distance == (originalDistance ?? 0)
                ? null
                : distance;

        switch (direction)
        {
            case "L":
                correction.L = newValue;
                break;

            case "R":
                correction.R = newValue;
                break;

            case "U":
                correction.U = newValue;
                break;

            case "D":
                correction.D = newValue;
                break;
        }

        if (correction.L == null &&
            correction.R == null &&
            correction.U == null &&
            correction.D == null)
        {
            _sessionCorrections.Corrections.Remove(correction);
        }

        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private async Task Back()
    {
        if (IsBusy)
            return;

        await Shell.Current.GoToAsync("..");
    }
}