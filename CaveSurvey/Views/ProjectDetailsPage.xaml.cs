using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class ProjectDetailsPage :
    ContentPage, IQueryAttributable
{
    private readonly ProjectDetailsViewModel _viewModel;

    public ProjectDetailsPage()
    {
        InitializeComponent();

        var database = CaveSurveyDatabase.Instance;

        _viewModel =
            new ProjectDetailsViewModel(database);

        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        var mode = ProjectDetailsMode.Create;

        if (query.TryGetValue("Mode", out var modeValue)
            && modeValue is ProjectDetailsMode pageMode)
        {
            mode = pageMode;
        }

        CaveProject? project = null;

        if (query.TryGetValue("Project", out var projectValue))
        {
            project = projectValue as CaveProject;
        }

        List<SurveyShot>? importedShots = null;

        if (query.TryGetValue("SurveyShots", out var shotsValue))
        {
            importedShots = shotsValue as List<SurveyShot>;
        }

        string fileName = "";

        if (query.TryGetValue("FileName", out var fileValue))
        {
            fileName = fileValue?.ToString() ?? "";
        }

        _viewModel.Initialize(
            mode,
            project,
            importedShots,
            fileName);
    }
}