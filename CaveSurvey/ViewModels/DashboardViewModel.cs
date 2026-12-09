
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Models;
using CaveSurvey.Views;

namespace CaveSurvey.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    public ObservableCollection<CaveProject> Projects { get; }
        = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProject))]
    [NotifyPropertyChangedFor(nameof(HasNoProject))]
    private CaveProject? selectedProject;

    public bool HasProject => SelectedProject != null;

    public bool HasNoProject => SelectedProject == null;

    public DashboardViewModel()
    {
        // Temporary sample project.
        Projects.Add(new CaveProject
        {
            Id = 1,
            Name = "Köpek Düdeni — PL3/95",
            Location = "Bolkar Mountains, Niğde",
            Description = "Sample cave survey project."
        });
    }

    [RelayCommand]
    private async Task ImportProject()
    {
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
            Id = Projects.Count == 0
                ? 1
                : Projects.Max(p => p.Id) + 1,

            Name = name.Trim(),
            Location = location.Trim(),
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        Projects.Add(project);

        SelectedProject = project;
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
