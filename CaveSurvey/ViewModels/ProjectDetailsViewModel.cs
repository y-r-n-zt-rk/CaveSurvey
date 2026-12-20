using CaveSurvey.Data;
using CaveSurvey.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CaveSurvey.ViewModels;

public partial class ProjectDetailsViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private CaveProject? _existingProject;

    private List<SurveyShot> _importedShots = new();

    private ProjectDetailsMode _mode =
        ProjectDetailsMode.Create;

    [ObservableProperty] private string name = "";

    [ObservableProperty] private string location = "";

    [ObservableProperty] private string description = "";

    [ObservableProperty] private string importedFileName = "";

    [ObservableProperty] private string createdAt = "";

    [ObservableProperty] private string updatedAt = "";

    [ObservableProperty] private int importedRowCount;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;

    public bool IsEditMode =>
        _mode == ProjectDetailsMode.Edit;

    public bool IsImportMode =>
        _mode == ProjectDetailsMode.Import;
    
    public bool IsCreateMode =>
        _mode == ProjectDetailsMode.Create;

    public string PageTitle => _mode switch
    {
        ProjectDetailsMode.Create => "Create project",
        ProjectDetailsMode.Import => "Import project",
        ProjectDetailsMode.Edit => "Edit project",
        _ => "Project details"
    };

    public string SaveButtonText => _mode switch
    {
        ProjectDetailsMode.Create => "Create project",
        ProjectDetailsMode.Import => "Import project",
        ProjectDetailsMode.Edit => "Save changes",
        _ => "Save"
    };

    public ProjectDetailsViewModel(
        CaveSurveyDatabase database)
    {
        _database = database;
    }

    public void Initialize(
        ProjectDetailsMode mode,
        CaveProject? project = null,
        List<SurveyShot>? importedShots = null,
        string fileName = "")
    {
        _mode = mode;

        _existingProject = project;

        _importedShots = importedShots ?? new();
        ImportedRowCount = _importedShots.Count;

        ImportedFileName = fileName;

        Name = project?.Name ?? "";

        Location = project?.Location ?? "";

        Description = project?.Description ?? "";

        CreatedAt = project?.CreatedAt
            .ToString("g") ?? "";

        UpdatedAt = project?.UpdatedAt
            .ToString("g") ?? "";

        if (IsImportMode &&
            string.IsNullOrWhiteSpace(Name))
        {
            Name = Path.GetFileNameWithoutExtension(
                fileName);
        }

        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(IsImportMode));
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(SaveButtonText));
    }

    [RelayCommand]
    private async Task Save()
    {
        if (IsBusy)
            return;

        if (string.IsNullOrWhiteSpace(Name))
        {
            await Shell.Current.DisplayAlertAsync(
                "Missing name",
                "Please enter a project name.",
                "OK");

            return;
        }

        IsBusy = true;

        try
        {
            var project = new CaveProject
            {
                Id = _existingProject?.Id ?? 0,

                Name = Name.Trim(),

                Location = Location.Trim(),

                Description = Description.Trim(),

                CreatedAt = _existingProject?.CreatedAt
                            ?? DateTime.Now,

                UpdatedAt = DateTime.Now
            };

            if (IsImportMode)
            {
                await _database
                    .CreateProjectWithSurveyDataAsync(
                        project,
                        _importedShots);
            }
            else
            {
                int affectedRows =
                    await _database.SaveProjectAsync(
                        project);

                if (affectedRows == 0)
                {
                    throw new InvalidOperationException(
                        "The project could not be saved.");
                }
            }

            var parameters =
                new ShellNavigationQueryParameters
                {
                    { "SelectedProjectId", project.Id },

                    {
                        "OpenSurveyEditor",
                        _mode == ProjectDetailsMode.Create
                    }
                };

            await Shell.Current.GoToAsync(
                "..",
                parameters);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Project error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task Delete()
    {
        if (IsBusy ||
            !IsEditMode ||
            _existingProject == null)
        {
            return;
        }

        IsBusy = true;

        try
        {
            bool confirmed =
                await Shell.Current.DisplayAlertAsync(
                    "Delete project",
                    $"Are you sure you want to delete " +
                    $"'{_existingProject.Name}'?\n\n" +
                    "All associated survey data will " +
                    "also be deleted. This action " +
                    "cannot be undone.",
                    "Delete",
                    "Cancel");

            if (!confirmed)
                return;

            await _database.DeleteProjectAsync(
                _existingProject);

            var parameters =
                new ShellNavigationQueryParameters
                {
                    { "SelectedProjectId", 0 }
                };

            await Shell.Current.GoToAsync(
                "..",
                parameters);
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
    private async Task Cancel()
    {
        if (IsBusy)
            return;

        await Shell.Current.GoToAsync("..");
    }
}