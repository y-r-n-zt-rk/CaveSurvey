using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.Services;
using System.Collections.ObjectModel;
using CaveSurvey.Views;

namespace CaveSurvey.ViewModels;

public partial class ExportViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private readonly EffectiveSurveyService _effectiveSurveyService;

    private CaveProject? _project;

    [ObservableProperty]
    private string projectName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;
    
    public ObservableCollection<CaveProjection> Projections
    {
        get;
    } = new();

    public bool HasProjections =>
        Projections.Count > 0;

    public bool HasNoProjections =>
        Projections.Count == 0;

    public string ProjectionCountText =>
        Projections.Count == 1
            ? "1 saved projection"
            : $"{Projections.Count} saved projections";

    // OBJ export options.

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeWalls = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeWireframe;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeStations;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeCenterline;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeWallShotVectors;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeWallShotEndpoints;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeLrudVectors;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportObj))]
    private bool includeLrudEndpoints;

    public bool CanExportObj =>
        !IsBusy &&
        (IncludeWalls ||
         IncludeWireframe ||
         IncludeStations ||
         IncludeCenterline ||
         IncludeWallShotVectors ||
         IncludeWallShotEndpoints ||
         IncludeLrudVectors ||
         IncludeLrudEndpoints);

    public ExportViewModel(CaveSurveyDatabase database)
    {
        _database = database;

        _effectiveSurveyService =
            new EffectiveSurveyService(database);
    }

    public void Initialize(CaveProject project)
    {
        _project = project;

        ProjectName = project.Name;
    }
    
    public async Task LoadProjectionsAsync()
    {
        var project = _project;

        if (project == null || IsBusy)
            return;

        IsBusy = true;

        try
        {
            await RefreshProjectionsAsync(project.Id);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Projection error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshProjectionsAsync(
        int projectId)
    {
        var projections =
            await _database.GetProjectionsAsync(
                projectId);

        Projections.Clear();

        foreach (var projection in projections)
        {
            Projections.Add(projection);
        }

        OnPropertyChanged(nameof(HasProjections));

        OnPropertyChanged(nameof(HasNoProjections));

        OnPropertyChanged(nameof(ProjectionCountText));
    }

    // CSV export.

    [RelayCommand]
    private async Task ExportCsv()
    {
        if (_project == null || IsBusy)
            return;

        IsBusy = true;

        try
        {
            var shots =
                await _effectiveSurveyService
                    .GetApprovedShotsAsync(_project.Id);

            if (shots.Count == 0)
            {
                await Shell.Current.DisplayAlertAsync(
                    "No survey data",
                    "There are no survey rows to export.",
                    "OK");

                return;
            }

            string csv = SurveyCsvService.Write(shots);

            bool saved =
                await FileExportService.SaveTextFileAsync(
                    _project.Name,
                    ".csv",
                    csv);

            if (saved)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Export successful",
                    "Survey data exported successfully.",
                    "OK");
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Export error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // OBJ selection commands.

    [RelayCommand]
    private void SelectAllObj()
    {
        IncludeWalls = true;

        IncludeWireframe = true;

        IncludeStations = true;

        IncludeCenterline = true;

        IncludeWallShotVectors = true;

        IncludeWallShotEndpoints = true;

        IncludeLrudVectors = true;

        IncludeLrudEndpoints = true;
    }

    [RelayCommand]
    private void ClearAllObj()
    {
        IncludeWalls = false;

        IncludeWireframe = false;

        IncludeStations = false;

        IncludeCenterline = false;

        IncludeWallShotVectors = false;

        IncludeWallShotEndpoints = false;

        IncludeLrudVectors = false;

        IncludeLrudEndpoints = false;
    }

    private ObjExportOptions GetObjOptions()
    {
        return new ObjExportOptions
        {
            IncludeWalls = IncludeWalls,

            IncludeWireframe = IncludeWireframe,

            IncludeStations = IncludeStations,

            IncludeCenterline = IncludeCenterline,

            IncludeWallShotVectors = IncludeWallShotVectors,

            IncludeWallShotEndpoints = IncludeWallShotEndpoints,

            IncludeLrudVectors = IncludeLrudVectors,

            IncludeLrudEndpoints = IncludeLrudEndpoints
        };
    }

    // OBJ export.

    [RelayCommand]
    private async Task ExportObj()
    {
        var project = _project;

        if (project == null || !CanExportObj)
            return;

        var options = GetObjOptions();

        IsBusy = true;

        try
        {
            var shots =
                await _effectiveSurveyService
                    .GetApprovedShotsAsync(project.Id);

            var statistics =
                SurveyStatisticsService.Calculate(shots);

            if (!statistics.CanGenerateGeometry)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Invalid survey data",
                    "The survey data is incomplete or invalid.",
                    "OK");

                return;
            }

            string obj = await Task.Run(() =>
            {
                var stations =
                    CaveGeometry.CalculateStations(shots);

                var lrudVectors =
                    CaveGeometry.CalculateLrudVectors(
                        shots,
                        stations);

                var wallMesh =
                    options.IncludeWalls ||
                    options.IncludeWireframe
                        ? CaveGeometry.GenerateWallMesh(
                            shots,
                            lrudVectors)
                        : new CaveMesh();

                return CaveObjService.Write(
                    shots,
                    stations,
                    lrudVectors,
                    wallMesh,
                    options);
            });

            bool saved =
                await FileExportService.SaveTextFileAsync(
                    project.Name,
                    ".obj",
                    obj);

            if (saved)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Export successful",
                    "3D cave model exported successfully.",
                    "OK");
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Export error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    // SVG projection operations.

    [RelayCommand]
    private async Task PreviewProjection(
        CaveProjection? projection)
    {
        if (_project == null ||
            projection == null ||
            IsBusy)
        {
            return;
        }

        IsBusy = true;

        try
        {
            var savedProjection =
                await _database.GetProjectionAsync(
                    _project.Id,
                    projection.Id);

            if (savedProjection == null)
            {
                throw new InvalidOperationException(
                    "Projection was not found.");
            }

            var previewPage =
                new ProjectionPreviewPage(
                    savedProjection);

            await Shell.Current.Navigation
                .PushModalAsync(previewPage);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Preview error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    [RelayCommand]
    private async Task RenameProjection(
        CaveProjection? projection)
    {
        var project = _project;

        if (project == null ||
            projection == null ||
            IsBusy)
        {
            return;
        }

        IsBusy = true;

        try
        {
            string? name =
                await Shell.Current.DisplayPromptAsync(
                    "Rename projection",
                    "Enter a new name.",
                    accept: "Rename",
                    cancel: "Cancel",
                    maxLength: 100,
                    initialValue: projection.Name);

            if (name == null)
                return;

            name = name.Trim();

            if (name == projection.Name)
                return;

            await _database.RenameProjectionAsync(
                project.Id,
                projection.Id,
                name);

            await RefreshProjectionsAsync(
                project.Id);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Rename error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    [RelayCommand]
    private async Task ExportProjection(
        CaveProjection? projection)
    {
        if (_project == null ||
            projection == null ||
            IsBusy)
        {
            return;
        }

        IsBusy = true;

        try
        {
            var savedProjection =
                await _database.GetProjectionAsync(
                    _project.Id,
                    projection.Id);

            if (savedProjection == null)
            {
                throw new InvalidOperationException(
                    "Projection was not found.");
            }

            bool saved =
                await FileExportService.SaveTextFileAsync(
                    savedProjection.Name,
                    ".svg",
                    savedProjection.SvgContent);

            if (saved)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Export successful",
                    "Projection exported successfully.",
                    "OK");
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Export error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    [RelayCommand]
    private async Task DeleteProjection(
        CaveProjection? projection)
    {
        var project = _project;

        if (project == null ||
            projection == null ||
            IsBusy)
        {
            return;
        }

        IsBusy = true;

        try
        {
            bool confirmed =
                await Shell.Current.DisplayAlertAsync(
                    "Delete projection",
                    $"Delete {projection.Name}?",
                    "Delete",
                    "Cancel");

            if (!confirmed)
                return;

            await _database.DeleteProjectionAsync(
                project.Id,
                projection.Id);

            await RefreshProjectionsAsync(
                project.Id);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Delete error",
                ex.Message,
                "OK");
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