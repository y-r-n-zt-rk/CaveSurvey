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

        Routing.RegisterRoute(
            nameof(ProjectDetailsPage),
            typeof(ProjectDetailsPage));

        Routing.RegisterRoute(
            nameof(SurveyDataPage),
            typeof(SurveyDataPage));
        
        Routing.RegisterRoute(
            nameof(ExportPage),
            typeof(ExportPage));
        
        Routing.RegisterRoute(
            nameof(CaveViewerPage),
            typeof(CaveViewerPage));
        
        Routing.RegisterRoute(
            nameof(SettingsPage),
            typeof(SettingsPage));
    }
}