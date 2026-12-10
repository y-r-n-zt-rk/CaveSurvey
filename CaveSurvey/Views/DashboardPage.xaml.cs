using CaveSurvey.Data;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class DashboardPage :
    ContentPage, IQueryAttributable
{
    private readonly DashboardViewModel _viewModel;

    public DashboardPage()
    {
        InitializeComponent();

        var database = new CaveSurveyDatabase();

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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await _viewModel.LoadProjectsAsync();
    }
}