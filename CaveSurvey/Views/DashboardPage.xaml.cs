using CaveSurvey.Data;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class DashboardPage : ContentPage
{
    private readonly DashboardViewModel _viewModel;

    public DashboardPage()
    {
        InitializeComponent();

        var database = new CaveSurveyDatabase();

        _viewModel = new DashboardViewModel(database);

        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await _viewModel.LoadProjectsAsync();
    }
}