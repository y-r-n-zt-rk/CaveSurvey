using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class ExportPage :
    ContentPage, IQueryAttributable
{
    private readonly ExportViewModel _viewModel;

    public ExportPage()
    {
        InitializeComponent();

        var database = CaveSurveyDatabase.Instance;

        _viewModel = new ExportViewModel(database);

        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue("Project", out var value)
            && value is CaveProject project)
        {
            _viewModel.Initialize(project);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await _viewModel.LoadProjectionsAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.IsBusy)
            return true;

        return base.OnBackButtonPressed();
    }
}