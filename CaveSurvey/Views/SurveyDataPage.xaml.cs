using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class SurveyDataPage :
    ContentPage, IQueryAttributable
{
    private readonly SurveyDataViewModel _viewModel;

    private bool _isLoaded;

    public SurveyDataPage()
    {
        InitializeComponent();

        var database = CaveSurveyDatabase.Instance;

        _viewModel = new SurveyDataViewModel(database);

        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue("Project", out var value)
            && value is CaveProject project)
        {
            _viewModel.Initialize(project);

            _isLoaded = false;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_isLoaded)
            return;

        _isLoaded = true;

        await _viewModel.LoadSurveyDataAsync();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.IsBusy)
            return true;

        if (_viewModel.HasUnsavedChanges)
        {
            _viewModel.BackCommand.Execute(null);

            return true;
        }

        return base.OnBackButtonPressed();
    }
}