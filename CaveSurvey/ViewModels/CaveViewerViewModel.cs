using System.Text.Json;
using System.Xml.Linq;
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Views;

namespace CaveSurvey.ViewModels;

public partial class CaveViewerViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private readonly EffectiveSurveyService _effectiveSurveyService;

    private CaveProject? _project;

    private List<SurveyShot>? _originalShots;

    private CaveCorrections? _sessionCorrections;

    private List<SurveyShot>? _srtBaseShots;

    private SrtChanges? _srtSessionChanges;

    private ProjectionSession? _projectionSession;

    private string? _initialSessionSnapshot;

    private bool _isLeaving;

    public bool IsLeaving => _isLeaving;

    [ObservableProperty] private bool hasSavedDraft;

    [ObservableProperty] private string editorStatus = "";

    [ObservableProperty] private bool hasUnsavedChanges;

    public ViewerMode Mode { get; private set; }

    public bool CanEditCave =>
        Mode == ViewerMode.CaveEditor;

    public bool CanEditAnchors =>
        Mode == ViewerMode.SrtEditor;

    public bool CanSaveEditorChanges =>
        CanEditCave || CanEditAnchors;

    public bool CanEditProjection =>
        Mode == ViewerMode.MapProjection;

    [ObservableProperty] private string projectName = "";

    [ObservableProperty] private string pageTitle = "3D overview";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;
    
    [RelayCommand]
    private async Task OpenMenu()
    {
        if (IsBusy || IsLeaving)
            return;
        
        await Shell.Current.GoToAsync(nameof(SettingsPage));
    }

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

        _srtBaseShots = null;

        _srtSessionChanges = null;

        _projectionSession = null;

        HasUnsavedChanges = false;

        _initialSessionSnapshot = null;

        HasSavedDraft = false;

        EditorStatus = "";

        Mode = mode;

        OnPropertyChanged(nameof(CanSaveEditorChanges));

        ProjectName = project.Name;

        PageTitle = mode switch
        {
            ViewerMode.Overview => "3D overview",

            ViewerMode.CaveEditor => "3D cave editor",

            ViewerMode.SrtEditor => "3D SRT editor",

            ViewerMode.MapProjection => "2D map projection",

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

                shots = GetCaveEditorShots();
            }
            else if (CanEditAnchors)
            {
                _srtBaseShots ??=
                    await _effectiveSurveyService
                        .GetSrtBaseShotsAsync(project.Id);

                if (_srtSessionChanges == null)
                {
                    HasSavedDraft =
                        await _database.HasSrtDraftAsync(
                            project.Id);

                    _srtSessionChanges =
                        await _database.GetSrtChangesAsync(
                            project.Id,
                            HasSavedDraft);

                    _initialSessionSnapshot =
                        CreateSessionSnapshot();

                    UpdateEditorStatus();
                }

                shots = SrtCorrectionService.ApplyChanges(
                    _srtBaseShots,
                    _srtSessionChanges);
            }
            else if (CanEditProjection)
            {
                if (_projectionSession == null)
                {
                    var approvedShots =
                        await _effectiveSurveyService
                            .GetApprovedShotsAsync(project.Id);

                    _projectionSession =
                        new ProjectionSession(approvedShots);
                }

                shots = _projectionSession.GetProjectedShots();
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

                var anchors =
                    CanEditAnchors || CanEditProjection
                        ? CaveGeometry.CalculateAnchorPoints(
                            shots,
                            stations)
                        : new List<AnchorPoint>();

                var data = new
                {
                    viewerMode = Mode.ToString(),

                    permissions = new
                    {
                        canEditCave = CanEditCave,

                        canEditAnchors = CanEditAnchors,

                        canEditProjection = CanEditProjection
                    },

                    projectionSettings = new
                    {
                        compassFlattened =
                            _projectionSession?.CompassFlattened ?? false,

                        inclinationFlattened =
                            _projectionSession?.InclinationFlattened ?? false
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
                        .Where(s => !s.IsEntrance && !s.IsAnchorPoint)
                        .Select(s => new
                        {
                            from = s.From,
                            to = s.To,

                            isWallShot = s.IsWallShot,

                            distance = s.Distance,
                            compass = s.Compass,
                            inclination = s.Inclination,

                            originalCompass =
                                _projectionSession?.GetOriginalCompass(s.To)
                                ?? s.Compass,

                            compassOverride =
                                _projectionSession?.GetCompassOverride(s.To)
                        })
                        .ToList(),

                    lrudVectors,

                    wallMesh,

                    anchors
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

    private string CreateSrtSessionSnapshot()
    {
        if (_srtSessionChanges == null)
            return "";

        var snapshot = new
        {
            AddedAnchorPoints =
                _srtSessionChanges.AddedAnchorPoints
                    .OrderBy(a => a.AnchorPointKey)
                    .Select(a => new
                    {
                        a.AnchorPointKey,

                        a.ParentSurveyShotId,

                        a.Name,

                        a.Distance,
                        a.Compass,
                        a.Inclination,

                        a.Notes
                    })
                    .ToList(),

            DeletedAnchorPoints =
                _srtSessionChanges.DeletedAnchorPoints
                    .OrderBy(a => a.SurveyShotId)
                    .Select(a => new
                    {
                        a.SurveyShotId
                    })
                    .ToList()
        };

        return JsonSerializer.Serialize(snapshot);
    }

    private string CreateSessionSnapshot()
    {
        if (CanEditAnchors)
            return CreateSrtSessionSnapshot();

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
        if (!CanSaveEditorChanges)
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

    public async Task<CaveProjection> SaveProjectionAsync(
        string svgContent)
    {
        if (!CanEditProjection ||
            _project == null ||
            _projectionSession == null)
        {
            throw new InvalidOperationException(
                "The projection session is not initialized.");
        }

        if (string.IsNullOrWhiteSpace(svgContent))
        {
            throw new InvalidOperationException(
                "The projection is empty.");
        }

        var document = XDocument.Parse(svgContent);

        XNamespace svgNamespace =
            "http://www.w3.org/2000/svg";

        if (document.Root?.Name != svgNamespace + "svg")
        {
            throw new InvalidOperationException(
                "Invalid SVG document.");
        }

        bool hasGeometry = document
            .Descendants()
            .Any(element =>
                element.Name == svgNamespace + "path" ||
                element.Name == svgNamespace + "circle");

        if (!hasGeometry)
        {
            throw new InvalidOperationException(
                "The projection contains no geometry.");
        }

        return await _database.SaveProjectionAsync(
            _project.Id,
            svgContent);
    }

    public void EditProjection(CaveEditRequest request)
    {
        if (!CanEditProjection ||
            _projectionSession == null)
        {
            throw new InvalidOperationException(
                "The projection session is not initialized.");
        }

        switch (request.Action)
        {
            case "setAllCompass":

                _projectionSession.SetAllCompass(
                    request.ProjectionValue);

                break;

            case "setAllInclination":

                if (request.ProjectionValue.HasValue &&
                    request.ProjectionValue.Value != 0)
                {
                    throw new InvalidOperationException(
                        "Projection inclination must be zero or unchanged.");
                }

                _projectionSession.SetAllInclination(
                    request.ProjectionValue.HasValue);

                break;

            case "setStationCompass":

                _projectionSession.SetStationCompass(
                    request.StationName,
                    request.ProjectionValue);

                break;

            case "flipCompass":

                _projectionSession.FlipCompass(
                    request.StationName,
                    false);

                break;

            case "flipDownstreamCompass":

                _projectionSession.FlipCompass(
                    request.StationName,
                    true);

                break;

            default:

                throw new InvalidOperationException(
                    "Unknown projection action.");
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
            s.IsRegularStation &&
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
            s.IsRegularStation &&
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

        if (wallShotName.Contains(
                "ap",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Wall shot names must not contain 'ap'.");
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

    public void AddAnchorPoint(
        string stationName,
        string anchorPointName,
        double distance,
        double compass,
        double inclination,
        string notes)
    {
        if (!CanEditAnchors)
        {
            throw new InvalidOperationException(
                "Anchor editing is not available in this viewer.");
        }

        if (_srtBaseShots == null ||
            _srtSessionChanges == null)
        {
            throw new InvalidOperationException(
                "The SRT editing session is not initialized.");
        }

        ValidateWallShotMeasurements(
            distance,
            compass,
            inclination);

        if (distance <= 0)
        {
            throw new InvalidOperationException(
                "Anchor distance must be greater than zero.");
        }

        var parent = _srtBaseShots.FirstOrDefault(s =>
            s.IsRegularStation &&
            s.To == stationName);

        if (parent == null)
        {
            throw new InvalidOperationException(
                "Parent station was not found.");
        }

        anchorPointName = anchorPointName.Trim();

        if (string.IsNullOrWhiteSpace(anchorPointName))
        {
            throw new InvalidOperationException(
                "Enter an anchor point name.");
        }

        if (!anchorPointName.Contains(
                "ap",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Anchor point names must contain 'ap'.");
        }

        if (anchorPointName.Contains(
                "ws",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Anchor point names must not contain 'ws'.");
        }

        bool originalNameExists =
            _srtBaseShots.Any(s =>
                string.Equals(
                    s.To,
                    anchorPointName,
                    StringComparison.OrdinalIgnoreCase));

        bool addedNameExists =
            _srtSessionChanges.AddedAnchorPoints.Any(a =>
                string.Equals(
                    a.Name,
                    anchorPointName,
                    StringComparison.OrdinalIgnoreCase));

        if (originalNameExists || addedNameExists)
        {
            throw new InvalidOperationException(
                "This station or anchor point name already exists.");
        }

        var added = new AddedAnchorPoint
        {
            ProjectId = parent.ProjectId,

            ParentSurveyShotId = parent.Id,

            AnchorPointKey = Guid.NewGuid().ToString("N"),

            Name = anchorPointName,

            Distance = distance,

            Compass = compass,

            Inclination = inclination,

            Notes = notes.Trim()
        };

        _srtSessionChanges.AddedAnchorPoints.Add(added);

        UpdateSessionChanges();
    }

    public void DeleteAnchorPoint(string anchorPointName)
    {
        if (!CanEditAnchors)
        {
            throw new InvalidOperationException(
                "Anchor editing is not available in this viewer.");
        }

        if (_srtBaseShots == null ||
            _srtSessionChanges == null)
        {
            throw new InvalidOperationException(
                "The SRT editing session is not initialized.");
        }

        // Editor-created anchor.

        var added = _srtSessionChanges.AddedAnchorPoints
            .FirstOrDefault(a => a.Name == anchorPointName);

        if (added != null)
        {
            _srtSessionChanges.AddedAnchorPoints.Remove(added);

            UpdateSessionChanges();

            return;
        }

        // Imported anchor.

        var original = _srtBaseShots.FirstOrDefault(s =>
            s.IsAnchorPoint &&
            s.To == anchorPointName);

        if (original == null)
        {
            throw new InvalidOperationException(
                "Anchor point was not found.");
        }

        bool alreadyDeleted =
            _srtSessionChanges.DeletedAnchorPoints.Any(a =>
                a.SurveyShotId == original.Id);

        if (alreadyDeleted)
            return;

        var deleted = new DeletedAnchorPoint
        {
            ProjectId = original.ProjectId,

            SurveyShotId = original.Id
        };

        _srtSessionChanges.DeletedAnchorPoints.Add(deleted);

        UpdateSessionChanges();
    }

    private async Task DeleteSavedDraftAsync()
    {
        if (_project == null ||
            !CanSaveEditorChanges ||
            !HasSavedDraft ||
            HasUnsavedChanges)
        {
            throw new InvalidOperationException(
                "The saved draft cannot be deleted.");
        }

        if (CanEditCave)
        {
            await _database.DeleteCaveDraftAsync(
                _project.Id);

            _sessionCorrections = null;
        }
        else if (CanEditAnchors)
        {
            await _database.DeleteSrtDraftAsync(
                _project.Id);

            _srtSessionChanges = null;
        }

        HasSavedDraft = false;

        HasUnsavedChanges = false;

        _initialSessionSnapshot = null;

        UpdateEditorStatus();
    }

    private async Task SaveEditorChangesAsync(bool isDraft)
    {
        if (!CanSaveEditorChanges || _project == null)
        {
            throw new InvalidOperationException(
                "The editing session is not initialized.");
        }

        if (CanEditCave)
        {
            if (_originalShots == null ||
                _sessionCorrections == null)
            {
                throw new InvalidOperationException(
                    "The cave editing session is not initialized.");
            }

            var effectiveShots = GetCaveEditorShots();

            var statistics =
                SurveyStatisticsService.Calculate(
                    effectiveShots);

            if (!statistics.CanGenerateGeometry)
            {
                throw new InvalidOperationException(
                    "The corrected survey data is invalid.");
            }

            await _database.SaveCaveCorrectionsAsync(
                _project.Id,
                _sessionCorrections,
                isDraft);
        }
        else if (CanEditAnchors)
        {
            if (_srtBaseShots == null ||
                _srtSessionChanges == null)
            {
                throw new InvalidOperationException(
                    "The SRT editing session is not initialized.");
            }

            var effectiveShots =
                SrtCorrectionService.ApplyChanges(
                    _srtBaseShots,
                    _srtSessionChanges);

            var statistics =
                SurveyStatisticsService.Calculate(
                    effectiveShots);

            if (!statistics.CanGenerateGeometry)
            {
                throw new InvalidOperationException(
                    "The SRT survey data is invalid.");
            }

            await _database.SaveSrtChangesAsync(
                _project.Id,
                _srtSessionChanges,
                isDraft);
        }

        HasSavedDraft = isDraft;

        _initialSessionSnapshot =
            CreateSessionSnapshot();

        UpdateSessionChanges();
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
            if (CanSaveEditorChanges &&
                (HasUnsavedChanges || HasSavedDraft))
            {
                var page = Shell.Current;

                string choice;

                if (HasUnsavedChanges)
                {
                    choice =
                        await page.DisplayActionSheetAsync(
                            "Unsaved changes",
                            "Cancel",
                            "Discard changes",
                            "Apply changes to project",
                            "Save changes in editor");
                }
                else
                {
                    choice =
                        await page.DisplayActionSheetAsync(
                            "Saved draft",
                            "Cancel",
                            "Delete draft completely",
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

                    case "Delete draft completely":

                        bool confirmed =
                            await page.DisplayAlertAsync(
                                "Delete saved draft",
                                "Permanently delete this saved draft? " +
                                "Previously approved changes will be kept.",
                                "Delete",
                                "Cancel");

                        if (!confirmed)
                            return;

                        IsBusy = true;

                        await DeleteSavedDraftAsync();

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

    private List<SurveyShot> GetCaveEditorShots()
    {
        if (_originalShots == null ||
            _sessionCorrections == null)
        {
            throw new InvalidOperationException(
                "The cave editing session is not initialized.");
        }

        return CaveCorrectionService.ApplyCorrections(
                _originalShots,
                _sessionCorrections)
            .Where(s => !s.IsAnchorPoint)
            .ToList();
    }
}