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
            "data" =>
                "Enter, import and edit survey measurements.",

            "overview" =>
                "View cave geometry and anchor points.",

            "cave" =>
                "Edit cave geometry independently of SRT data.",

            "srt" =>
                "Create and edit anchor points while keeping cave geometry locked.",

            "projection" =>
                "Generate and edit two-dimensional cave projections.",

            "export" =>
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