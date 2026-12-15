using CaveSurvey.Services;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Models;
using CaveSurvey.Views;
using CaveSurvey.Data;

namespace CaveSurvey.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private int? _returnedProjectId;
    private int _statisticsRequestId;

    public ObservableCollection<CaveProject> Projects { get; }
        = new();

    [ObservableProperty]
    private string stationCount = "-";
    
    [ObservableProperty]
    private string anchorCount = "-";

    [ObservableProperty]
    private string totalLength = "-";

    [ObservableProperty]
    private string depth = "-";

    [ObservableProperty]
    private bool hasSurveyData;

    [ObservableProperty]
    private bool canGenerateGeometry;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProject))]
    [NotifyPropertyChangedFor(nameof(HasNoProject))]
    private CaveProject? selectedProject;

    public bool HasProject => SelectedProject != null;

    public bool HasNoProject => SelectedProject == null;

    public DashboardViewModel(
        CaveSurveyDatabase database)
    {
        _database = database;
    }

    public void SetReturnedProjectId(int id)
    {
        _returnedProjectId = id;
    }

    
    
    public async Task LoadProjectsAsync()
    {
        try
        {
            await SampleProjectService.InstallAsync(
                _database);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Sample project error",
                ex.Message,
                "OK");
        }

        try
        {
            int? selectedId =
                _returnedProjectId ?? SelectedProject?.Id;

            _returnedProjectId = null;

            var projects =
                await _database.GetProjectsAsync();

            SelectedProject = null;

            Projects.Clear();

            foreach (var project in projects)
            {
                Projects.Add(project);
            }

            SelectedProject = Projects.FirstOrDefault(
                p => p.Id == selectedId);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Database error",
                ex.Message,
                "OK");
        }
    }

    
    partial void OnSelectedProjectChanged(CaveProject? value)
    {
        _ = LoadStatisticsAsync();
    }
    
    
    private async Task LoadStatisticsAsync()
    {
        int requestId = ++_statisticsRequestId;

        var project = SelectedProject;

        StationCount = "—";

        AnchorCount = "—";

        TotalLength = "—";

        Depth = "—";

        HasSurveyData = false;

        CanGenerateGeometry = false;

        if (project == null)
            return;

        try
        {
            var shots =
                await _database.GetSurveyShotsAsync(
                    project.Id);

            var approvedSrtChanges =
                await _database.GetSrtChangesAsync(
                    project.Id,
                    false);

            var statistics =
                SurveyStatisticsService.Calculate(shots);

            var deletedAnchorIds =
                approvedSrtChanges.DeletedAnchorPoints
                    .Select(a => a.SurveyShotId)
                    .ToHashSet();

            int approvedAnchorCount =
                shots.Count(s =>
                    s.IsAnchorPoint &&
                    !deletedAnchorIds.Contains(s.Id))
                +
                approvedSrtChanges.AddedAnchorPoints.Count;

            // Ignore outdated requests.

            if (requestId != _statisticsRequestId)
                return;

            HasSurveyData =
                statistics.HasSurveyData;

            CanGenerateGeometry =
                statistics.CanGenerateGeometry;

            if (!HasSurveyData)
                return;

            StationCount =
                statistics.StationCount.ToString();

            AnchorCount =
                approvedAnchorCount.ToString();

            TotalLength =
                $"{statistics.TotalLength:0.##} m";

            Depth = statistics.Depth.HasValue
                ? $"{statistics.Depth.Value:0.##} m"
                : "—";
        }
        catch (Exception ex)
        {
            if (requestId != _statisticsRequestId)
                return;

            await Shell.Current.DisplayAlertAsync(
                "Statistics error",
                ex.Message,
                "OK");
        }
    }
    
    [RelayCommand]
    private async Task CreateProject()
    {
        var parameters =
            new ShellNavigationQueryParameters
            {
                { "Mode", ProjectDetailsMode.Create }
            };

        await Shell.Current.GoToAsync(
            nameof(ProjectDetailsPage),
            parameters);
    }

    [RelayCommand]
    private async Task EditProject()
    {
        if (SelectedProject == null)
            return;

        var parameters =
            new ShellNavigationQueryParameters
            {
                { "Mode", ProjectDetailsMode.Edit },
                { "Project", SelectedProject }
            };

        await Shell.Current.GoToAsync(
            nameof(ProjectDetailsPage),
            parameters);
    }
    
    [RelayCommand]
    private async Task ImportProject()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(
                new PickOptions
                {
                    PickerTitle = "Select survey CSV file"
                });

            if (file == null)
                return;

            if (!string.Equals(
                    Path.GetExtension(file.FileName),
                    ".csv",
                    StringComparison.OrdinalIgnoreCase))
            {
                await Shell.Current.DisplayAlertAsync(
                    "Invalid file",
                    "Please select a CSV file.",
                    "OK");

                return;
            }

            List<SurveyShot> shots;

            using (var stream = await file.OpenReadAsync())
            {
                shots = await Task.Run(
                    () => SurveyCsvService.Read(stream));
            }

            var parameters =
                new ShellNavigationQueryParameters
                {
                    { "Mode", ProjectDetailsMode.Import },

                    { "SurveyShots", shots },

                    { "FileName", file.FileName }
                };

            await Shell.Current.GoToAsync(
                nameof(ProjectDetailsPage),
                parameters);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Import error",
                ex.Message,
                "OK");
        }
    }

    [RelayCommand]
    private void CloseProject()
    {
        SelectedProject = null;
    }
    
    
    
    [RelayCommand]
    private async Task OpenFeature(string feature)
    {
        if (SelectedProject == null)
        {
            await Shell.Current.DisplayAlertAsync(
                "No Project Selected",
                "Please create or select a cave project first.",
                "OK");

            return;
        }

        var parameters = new ShellNavigationQueryParameters
        {
            { "Project", SelectedProject }
        };

        switch (feature)
        {
            case "data":

                await Shell.Current.GoToAsync(
                    nameof(SurveyDataPage),
                    parameters);

                break;

            case "export":

                await Shell.Current.GoToAsync(
                    nameof(ExportPage),
                    parameters);

                break;

            case "overview":
            case "cave":
            case "srt":
            case "projection":

                if (!CanGenerateGeometry)
                    return;

                ViewerMode mode = feature switch
                {
                    "overview" => ViewerMode.Overview,

                    "cave" => ViewerMode.CaveEditor,

                    "srt" => ViewerMode.SrtEditor,
                    
                    "projection" => ViewerMode.MapProjection,

                    _ => ViewerMode.Overview
                };

                parameters.Add("Mode", mode);

                await Shell.Current.GoToAsync(
                    nameof(CaveViewerPage),
                    parameters);

                break;

            default:

                parameters.Add("Feature", feature);

                await Shell.Current.GoToAsync(
                    nameof(FeaturePage),
                    parameters);

                break;
        }
    }
    
    [RelayCommand]
    private async Task OpenMenu()
    {
        string? selected = await Shell.Current.DisplayActionSheetAsync(
            "Menu",
            "Cancel",
            null,
            "Settings");

        if (selected == "Settings")
        {
            await Shell.Current.GoToAsync(
                nameof(SettingsPage));
        }
    }
}
