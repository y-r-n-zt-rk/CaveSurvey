using CaveSurvey.Data;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class DashboardPage :
    ContentPage, IQueryAttributable
{
    private readonly DashboardViewModel _viewModel;

    private bool _openSurveyEditor;

    public DashboardPage()
    {
        InitializeComponent();

        var database = CaveSurveyDatabase.Instance;

        _viewModel = new DashboardViewModel(database);

        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue(
                "SelectedProjectId", out var value)
            && value is int projectId)
        {
            _viewModel.SetReturnedProjectId(projectId);
        }

        if (query.TryGetValue(
                "OpenSurveyEditor", out var openValue)
            && openValue is bool shouldOpen)
        {
            _openSurveyEditor = shouldOpen;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await _viewModel.LoadProjectsAsync();

        if (_openSurveyEditor)
        {
            _openSurveyEditor = false;

            if (_viewModel.HasProject)
            {
                await _viewModel.OpenFeatureCommand
                    .ExecuteAsync("data");
            }
        }
    }
}