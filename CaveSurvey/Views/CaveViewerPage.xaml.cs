
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.ViewModels;

namespace CaveSurvey.Views;

public partial class CaveViewerPage :
    ContentPage, IQueryAttributable
{
    private readonly CaveViewerViewModel _viewModel;

    private bool _viewerReady;

    private bool _projectReady;

    private bool _isLoading;

    private bool _geometryLoaded;

    private bool _isAppearing;

    public CaveViewerPage()
    {
        InitializeComponent();

        var database = new CaveSurveyDatabase();

        _viewModel = new CaveViewerViewModel(database);

        BindingContext = _viewModel;

        Viewer.RawMessageReceived += OnRawMessageReceived;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue("Project", out var value)
            && value is CaveProject project)
        {
            ViewerMode mode = ViewerMode.Overview;

            if (query.TryGetValue("Mode", out var modeValue)
                && modeValue is ViewerMode selectedMode)
            {
                mode = selectedMode;
            }

            _viewModel.Initialize(project, mode);

            _projectReady = true;

            _geometryLoaded = false;

            _ = LoadViewerAsync();
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        _isAppearing = true;

        await LoadViewerAsync();
    }

    protected override void OnDisappearing()
    {
        _isAppearing = false;

        base.OnDisappearing();
    }

    private void OnRawMessageReceived(
        object? sender,
        HybridWebViewRawMessageReceivedEventArgs e)
    {
        if (e.Message != "ready")
            return;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            _viewerReady = true;

            _geometryLoaded = false;

            await LoadViewerAsync();
        });
    }

    private async Task LoadViewerAsync()
    {
        if (!_viewerReady ||
            !_projectReady ||
            !_isAppearing ||
            _isLoading ||
            _geometryLoaded)
        {
            return;
        }

        _isLoading = true;

        try
        {
            string json =
                await _viewModel.LoadGeometryAsync();

            if (!_isAppearing)
                return;

            Viewer.SendRawMessage(json);

            _geometryLoaded = true;
        }
        catch (Exception ex)
        {
            if (_isAppearing)
            {
                await DisplayAlertAsync(
                    "3D viewer error",
                    ex.Message,
                    "OK");
            }
        }
        finally
        {
            _isLoading = false;
        }
    }
}
