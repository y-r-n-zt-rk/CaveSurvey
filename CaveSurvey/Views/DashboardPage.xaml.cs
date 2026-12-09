using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class DashboardPage : ContentPage
{
    public DashboardPage()
    {
        InitializeComponent();

        BindingContext = new DashboardViewModel();
    }
}