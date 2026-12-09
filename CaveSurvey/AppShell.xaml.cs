using CaveSurvey.Views;

namespace CaveSurvey;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(
            nameof(FeaturePage),
            typeof(FeaturePage));
    }
}