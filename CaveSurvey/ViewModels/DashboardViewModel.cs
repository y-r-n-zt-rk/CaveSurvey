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

    public ObservableCollection<CaveProject> Projects { get; }
        = new();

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
            int? selectedId =
                _returnedProjectId ?? SelectedProject?.Id;

            _returnedProjectId = null;

            var projects =
                await _database.GetProjectsAsync();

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

        var parameters =
            new ShellNavigationQueryParameters
            {
                { "Project", SelectedProject },
                { "Feature", feature }
            };

        await Shell.Current.GoToAsync(
            nameof(FeaturePage),
            parameters);
    }
}
