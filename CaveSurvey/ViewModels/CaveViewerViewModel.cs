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
    
    private string? _initialSessionSnapshot;
    
    private bool _isLeaving;

    public bool IsLeaving => _isLeaving;

    [ObservableProperty]
    private bool hasSavedDraft;

    [ObservableProperty]
    private string editorStatus = "";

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
        
        _initialSessionSnapshot = null;

        HasSavedDraft = false;

        EditorStatus = "";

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

                if (_sessionCorrections == null)
                {
                    HasSavedDraft =
                        await _database.HasCaveDraftAsync(project.Id);

                    _sessionCorrections =
                        await _database.GetCaveCorrectionsAsync(
                            project.Id,
                            HasSavedDraft);

                    _initialSessionSnapshot =
                        CreateSessionSnapshot();

                    UpdateEditorStatus();
                }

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
                            isWallShot = s.IsWallShot,

                            distance = s.Distance,
                            compass = s.Compass,
                            inclination = s.Inclination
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
    
    private string CreateSessionSnapshot()
    {
        if (_sessionCorrections == null)
            return "";

        var snapshot = new
        {
            Corrections = _sessionCorrections.Corrections
                .OrderBy(c => c.SurveyShotId)
                .Select(c => new
                {
                    c.SurveyShotId,

                    c.L,
                    c.R,
                    c.U,
                    c.D,

                    c.Distance,
                    c.Compass,
                    c.Inclination,

                    c.IsDeleted
                })
                .ToList(),

            AddedWallShots = _sessionCorrections.AddedWallShots
                .OrderBy(s => s.WallShotKey)
                .Select(s => new
                {
                    s.WallShotKey,

                    s.ParentSurveyShotId,

                    s.Name,

                    s.Distance,
                    s.Compass,
                    s.Inclination,

                    s.Notes
                })
                .ToList()
        };

        return JsonSerializer.Serialize(snapshot);
    }
    
    private void UpdateEditorStatus()
    {
        if (!CanEditCave)
        {
            EditorStatus = "";

            return;
        }

        if (HasUnsavedChanges)
        {
            EditorStatus = HasSavedDraft
                ? "Saved draft · Unsaved changes"
                : "Unsaved changes";
        }
        else
        {
            EditorStatus = HasSavedDraft
                ? "Saved draft"
                : "No unsaved changes";
        }
    }
    
    private void UpdateSessionChanges()
    {
        if (_initialSessionSnapshot == null)
            return;

        HasUnsavedChanges =
            CreateSessionSnapshot() !=
            _initialSessionSnapshot;

        UpdateEditorStatus();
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

        UpdateSessionChanges();
    }
    
    private static void ValidateWallShotMeasurements(
        double distance,
        double compass,
        double inclination)
    {
        if (!double.IsFinite(distance) ||
            distance < 0)
        {
            throw new InvalidOperationException(
                "Distance must be a non-negative number.");
        }

        if (!double.IsFinite(compass) ||
            compass < 0 ||
            compass > 360)
        {
            throw new InvalidOperationException(
                "Compass must be between 0 and 360 degrees.");
        }

        if (!double.IsFinite(inclination) ||
            inclination < -90 ||
            inclination > 90)
        {
            throw new InvalidOperationException(
                "Inclination must be between -90 and 90 degrees.");
        }
    }
    
    public void EditWallShot(
    string wallShotName,
    double distance,
    double compass,
    double inclination)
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

    ValidateWallShotMeasurements(
        distance,
        compass,
        inclination);

    // Check newly added wall shots first.

    var added = _sessionCorrections.AddedWallShots
        .FirstOrDefault(s => s.Name == wallShotName);

    if (added != null)
    {
        if (added.Distance == distance &&
            added.Compass == compass &&
            added.Inclination == inclination)
        {
            return;
        }

        added.Distance = distance;

        added.Compass = compass;

        added.Inclination = inclination;

        UpdateSessionChanges();

        return;
    }

    // Otherwise, find the original wall shot.

    var original = _originalShots.FirstOrDefault(s =>
        s.IsWallShot &&
        s.To == wallShotName);

    if (original == null)
    {
        throw new InvalidOperationException(
            "Wall shot was not found.");
    }

    var correction = _sessionCorrections.Corrections
        .FirstOrDefault(c =>
            c.SurveyShotId == original.Id);

    if (correction?.IsDeleted == true)
    {
        throw new InvalidOperationException(
            "This wall shot has been deleted.");
    }

    double? currentDistance =
        correction?.Distance ?? original.Distance;

    double? currentCompass =
        correction?.Compass ?? original.Compass;

    double? currentInclination =
        correction?.Inclination ?? original.Inclination;

    if (currentDistance == distance &&
        currentCompass == compass &&
        currentInclination == inclination)
    {
        return;
    }

    if (correction == null)
    {
        correction = new SurveyCorrection
        {
            ProjectId = original.ProjectId,

            SurveyShotId = original.Id
        };

        _sessionCorrections.Corrections.Add(correction);
    }

    correction.Distance =
        distance == original.Distance
            ? null
            : distance;

    correction.Compass =
        compass == original.Compass
            ? null
            : compass;

    correction.Inclination =
        inclination == original.Inclination
            ? null
            : inclination;

    if (correction.Distance == null &&
        correction.Compass == null &&
        correction.Inclination == null)
    {
        _sessionCorrections.Corrections.Remove(correction);
    }

    UpdateSessionChanges();
}
    
    public void AddWallShot(
    string stationName,
    string wallShotName,
    double distance,
    double compass,
    double inclination,
    string notes)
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

    ValidateWallShotMeasurements(
        distance,
        compass,
        inclination);

    var parent = _originalShots.FirstOrDefault(s =>
        !s.IsWallShot &&
        s.To == stationName);

    if (parent == null)
    {
        throw new InvalidOperationException(
            "Parent station was not found.");
    }

    wallShotName = wallShotName.Trim();

    if (string.IsNullOrWhiteSpace(wallShotName))
    {
        throw new InvalidOperationException(
            "Enter a wall shot name.");
    }

    if (!wallShotName.Contains(
            "ws",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Wall shot names must contain 'ws'.");
    }

    bool originalNameExists =
        _originalShots.Any(s =>
            string.Equals(
                s.To,
                wallShotName,
                StringComparison.OrdinalIgnoreCase));

    bool addedNameExists =
        _sessionCorrections.AddedWallShots.Any(s =>
            string.Equals(
                s.Name,
                wallShotName,
                StringComparison.OrdinalIgnoreCase));

    if (originalNameExists || addedNameExists)
    {
        throw new InvalidOperationException(
            "This station or wall shot name already exists.");
    }

    var added = new AddedWallShot
    {
        ProjectId = parent.ProjectId,

        ParentSurveyShotId = parent.Id,

        WallShotKey = Guid.NewGuid().ToString("N"),

        Name = wallShotName,

        Distance = distance,

        Compass = compass,

        Inclination = inclination,

        Notes = notes.Trim()
    };

    _sessionCorrections.AddedWallShots.Add(added);

    UpdateSessionChanges();
}
    
    public void DeleteWallShot(string wallShotName)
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

        // Newly added wall shot.

        var added = _sessionCorrections.AddedWallShots
            .FirstOrDefault(s => s.Name == wallShotName);

        if (added != null)
        {
            _sessionCorrections.AddedWallShots.Remove(added);

            UpdateSessionChanges();

            return;
        }

        // Original wall shot.

        var original = _originalShots.FirstOrDefault(s =>
            s.IsWallShot &&
            s.To == wallShotName);

        if (original == null)
        {
            throw new InvalidOperationException(
                "Wall shot was not found.");
        }

        var correction = _sessionCorrections.Corrections
            .FirstOrDefault(c =>
                c.SurveyShotId == original.Id);

        if (correction?.IsDeleted == true)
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

        correction.IsDeleted = true;

        UpdateSessionChanges();
    }
    
    private async Task SaveEditorChangesAsync(bool isDraft)
    {
        if (!CanEditCave ||
            _project == null ||
            _originalShots == null ||
            _sessionCorrections == null)
        {
            throw new InvalidOperationException(
                "The editing session is not initialized.");
        }

        var effectiveShots =
            CaveCorrectionService.ApplyCorrections(
                _originalShots,
                _sessionCorrections);

        var statistics =
            SurveyStatisticsService.Calculate(effectiveShots);

        if (!statistics.CanGenerateGeometry)
        {
            throw new InvalidOperationException(
                "The corrected survey data is invalid.");
        }

        await _database.SaveCaveCorrectionsAsync(
            _project.Id,
            _sessionCorrections,
            isDraft);

        HasSavedDraft = isDraft;

        _initialSessionSnapshot =
            CreateSessionSnapshot();

        UpdateSessionChanges();
    }
    
    private static void ValidateWallShotMeasurements(
        double distance,
        double compass,
        double inclination)
    {
        if (!double.IsFinite(distance) ||
            distance < 0)
        {
            throw new InvalidOperationException(
                "Distance must be a non-negative number.");
        }

        if (!double.IsFinite(compass) ||
            compass < 0 ||
            compass > 360)
        {
            throw new InvalidOperationException(
                "Compass must be between 0 and 360 degrees.");
        }

        if (!double.IsFinite(inclination) ||
            inclination < -90 ||
            inclination > 90)
        {
            throw new InvalidOperationException(
                "Inclination must be between -90 and 90 degrees.");
        }
    }
    
    public void EditWallShot(
    string wallShotName,
    double distance,
    double compass,
    double inclination)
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

    ValidateWallShotMeasurements(
        distance,
        compass,
        inclination);

    // Check newly added wall shots first.

    var added = _sessionCorrections.AddedWallShots
        .FirstOrDefault(s => s.Name == wallShotName);

    if (added != null)
    {
        if (added.Distance == distance &&
            added.Compass == compass &&
            added.Inclination == inclination)
        {
            return;
        }

        added.Distance = distance;

        added.Compass = compass;

        added.Inclination = inclination;

        HasUnsavedChanges = true;

        return;
    }

    // Otherwise, find the original wall shot.

    var original = _originalShots.FirstOrDefault(s =>
        s.IsWallShot &&
        s.To == wallShotName);

    if (original == null)
    {
        throw new InvalidOperationException(
            "Wall shot was not found.");
    }

    var correction = _sessionCorrections.Corrections
        .FirstOrDefault(c =>
            c.SurveyShotId == original.Id);

    if (correction?.IsDeleted == true)
    {
        throw new InvalidOperationException(
            "This wall shot has been deleted.");
    }

    double? currentDistance =
        correction?.Distance ?? original.Distance;

    double? currentCompass =
        correction?.Compass ?? original.Compass;

    double? currentInclination =
        correction?.Inclination ?? original.Inclination;

    if (currentDistance == distance &&
        currentCompass == compass &&
        currentInclination == inclination)
    {
        return;
    }

    if (correction == null)
    {
        correction = new SurveyCorrection
        {
            ProjectId = original.ProjectId,

            SurveyShotId = original.Id
        };

        _sessionCorrections.Corrections.Add(correction);
    }

    correction.Distance =
        distance == original.Distance
            ? null
            : distance;

    correction.Compass =
        compass == original.Compass
            ? null
            : compass;

    correction.Inclination =
        inclination == original.Inclination
            ? null
            : inclination;

    if (correction.Distance == null &&
        correction.Compass == null &&
        correction.Inclination == null)
    {
        _sessionCorrections.Corrections.Remove(correction);
    }

    HasUnsavedChanges = true;
}
    
    public void AddWallShot(
    string stationName,
    string wallShotName,
    double distance,
    double compass,
    double inclination,
    string notes)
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

    ValidateWallShotMeasurements(
        distance,
        compass,
        inclination);

    var parent = _originalShots.FirstOrDefault(s =>
        !s.IsWallShot &&
        s.To == stationName);

    if (parent == null)
    {
        throw new InvalidOperationException(
            "Parent station was not found.");
    }

    wallShotName = wallShotName.Trim();

    if (string.IsNullOrWhiteSpace(wallShotName))
    {
        throw new InvalidOperationException(
            "Enter a wall shot name.");
    }

    if (!wallShotName.Contains(
            "ws",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Wall shot names must contain 'ws'.");
    }

    bool originalNameExists =
        _originalShots.Any(s =>
            string.Equals(
                s.To,
                wallShotName,
                StringComparison.OrdinalIgnoreCase));

    bool addedNameExists =
        _sessionCorrections.AddedWallShots.Any(s =>
            string.Equals(
                s.Name,
                wallShotName,
                StringComparison.OrdinalIgnoreCase));

    if (originalNameExists || addedNameExists)
    {
        throw new InvalidOperationException(
            "This station or wall shot name already exists.");
    }

    var added = new AddedWallShot
    {
        ProjectId = parent.ProjectId,

        ParentSurveyShotId = parent.Id,

        WallShotKey = Guid.NewGuid().ToString("N"),

        Name = wallShotName,

        Distance = distance,

        Compass = compass,

        Inclination = inclination,

        Notes = notes.Trim()
    };

    _sessionCorrections.AddedWallShots.Add(added);

    HasUnsavedChanges = true;
}
    
    public void DeleteWallShot(string wallShotName)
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

        // Newly added wall shot.

        var added = _sessionCorrections.AddedWallShots
            .FirstOrDefault(s => s.Name == wallShotName);

        if (added != null)
        {
            _sessionCorrections.AddedWallShots.Remove(added);

            HasUnsavedChanges = true;

            return;
        }

        // Original wall shot.

        var original = _originalShots.FirstOrDefault(s =>
            s.IsWallShot &&
            s.To == wallShotName);

        if (original == null)
        {
            throw new InvalidOperationException(
                "Wall shot was not found.");
        }

        var correction = _sessionCorrections.Corrections
            .FirstOrDefault(c =>
                c.SurveyShotId == original.Id);

        if (correction?.IsDeleted == true)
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

        correction.IsDeleted = true;

        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private async Task Back()
    {
        await RequestBackAsync();
    }

    public async Task RequestBackAsync()
    {
        if (IsBusy || _isLeaving)
            return;

        _isLeaving = true;

        try
        {
            if (CanEditCave &&
                (HasUnsavedChanges || HasSavedDraft))
            {
                var page = Shell.Current;

                string choice;

                if (HasUnsavedChanges)
                {
                    choice = await page.DisplayActionSheetAsync(
                        "Unsaved changes",
                        "Cancel",
                        "Discard changes",
                        "Apply changes to project",
                        "Save changes in editor");
                }
                else
                {
                    choice = await page.DisplayActionSheetAsync(
                        "Saved draft",
                        "Cancel",
                        null,
                        "Apply changes to project",
                        "Keep draft and exit");
                }

                switch (choice)
                {
                    case "Apply changes to project":

                        IsBusy = true;

                        await SaveEditorChangesAsync(false);

                        break;

                    case "Save changes in editor":

                        IsBusy = true;

                        await SaveEditorChangesAsync(true);

                        break;

                    case "Discard changes":

                        break;

                    case "Keep draft and exit":

                        break;

                    default:

                        return;
                }
            }

            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Editor error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;

            _isLeaving = false;
        }
    }
}