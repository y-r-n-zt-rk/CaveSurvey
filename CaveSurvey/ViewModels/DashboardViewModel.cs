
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

    public ObservableCollection<CaveProject> Projects { get; }
        = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProject))]
    [NotifyPropertyChangedFor(nameof(HasNoProject))]
    private CaveProject? selectedProject;

    public bool HasProject => SelectedProject != null;

    public bool HasNoProject => SelectedProject == null;

    public DashboardViewModel(CaveSurveyDatabase database)
    {
        _database = database;
    }

    public async Task LoadProjectsAsync()
    {
        try
        {
            int? selectedId = SelectedProject?.Id;

            var projects = await _database.GetProjectsAsync();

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
    private async Task ImportProject()
    {
        await Shell.Current.DisplayAlertAsync(
            "Open project",
            "Project file import will be implemented later.",
            "OK");
    }

    [RelayCommand]
    private async Task CreateProject()
    {
        var page = Shell.Current;

        string? name = await page.DisplayPromptAsync(
            "New Project",
            "Enter the cave project name:",
            "Continue",
            "Cancel",
            placeholder: "Cave name");

        if (string.IsNullOrWhiteSpace(name))
            return;

        string? location = await page.DisplayPromptAsync(
            "Project Location",
            "Enter the cave location:",
            "Create",
            "Cancel",
            placeholder: "Location");

        if (location == null)
            return;

        var project = new CaveProject
        {
            Name = name.Trim(),
            Location = location.Trim(),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        try
        {
            await _database.SaveProjectAsync(project);

            Projects.Add(project);

            SelectedProject = project;
        }
        catch (Exception ex)
        {
            await page.DisplayAlertAsync(
                "Project creation error",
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
            { "Project", SelectedProject },
            { "Feature", feature }
        };

        await Shell.Current.GoToAsync(
            nameof(FeaturePage),
            parameters);
    }
}
