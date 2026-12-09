using CaveSurvey.Models;

namespace CaveSurvey.Views;

public partial class FeaturePage : ContentPage, IQueryAttributable
{
    private CaveProject? _project;

    public FeaturePage()
    {
        InitializeComponent();
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue("Project", out var project))
        {
            _project = project as CaveProject;
        }

        string feature = query.TryGetValue(
            "Feature", out var featureValue)
            ? featureValue?.ToString() ?? ""
            : "";

        Title = feature;

        FeatureTitle.Text = feature;

        ProjectName.Text = _project?.Name ?? "";

        FeatureDescription.Text = feature switch
        {
            "Survey Data" =>
                "Enter, import and edit survey measurements.",

            "3D Overview" =>
                "View cave geometry and anchor points.",

            "3D Cave Editor" =>
                "Edit cave geometry independently of SRT data.",

            "3D SRT Editor" =>
                "Create and edit anchor points while keeping cave geometry locked.",

            "2D Map Projection" =>
                "Generate and edit two-dimensional cave projections.",

            "Export" =>
                "Export survey data, 3D models and 2D drawings.",

            _ => ""
        };
    }

    private async void OnBackClicked(
        object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }
}