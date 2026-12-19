using System.Text.Json;
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.ViewModels;
using CaveSurvey.Services;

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

        var database = CaveSurveyDatabase.Instance;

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

        if (_geometryLoaded && _viewerReady)
        {
            Viewer.SendRawMessage(JsonSerializer.Serialize(new
            {
                messageType = "cameraSettings",

                cameraSettings = new
                {
                    moveSensitivity =
                        CameraSettingsService.MoveSensitivity,

                    orbitSensitivity =
                        CameraSettingsService.OrbitSensitivity
                }
            }));

            return;
        }

        await LoadViewerAsync();
    }

    protected override void OnDisappearing()
    {
        _isAppearing = false;

        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_isLoading ||
            _viewModel.IsBusy ||
            _viewModel.IsLeaving)
        {
            return true;
        }

        _ = _viewModel.RequestBackAsync();

        return true;
    }

    private void OnRawMessageReceived(
        object? sender,
        HybridWebViewRawMessageReceivedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var message = e.Message;

            if (string.IsNullOrWhiteSpace(message))
                return;
            
            if (message == "ready")
            {
                _viewerReady = true;

                _geometryLoaded = false;

                await LoadViewerAsync();

                return;
            }

            if (!_isAppearing ||
                !_geometryLoaded ||
                _isLoading ||
                _viewModel.IsBusy ||
                _viewModel.IsLeaving ||
                (!_viewModel.CanEditCave &&
                 !_viewModel.CanEditAnchors &&
                 !_viewModel.CanEditProjection))
            {
                return;
            }

            _isLoading = true;

            _viewModel.IsBusy = true;
            
            try
            {
                var request =
                    JsonSerializer.Deserialize<CaveEditRequest>(
                        message,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });

                if (request == null)
                    return;

                if (_viewModel.CanEditAnchors)
                {
                    switch (request.Action)
                    {
                        case "addAnchorPoint":

                            _viewModel.AddAnchorPoint(
                                request.StationName,
                                request.AnchorPointName,
                                request.Distance,
                                request.Compass,
                                request.Inclination,
                                request.Notes);

                            break;

                        case "deleteAnchorPoint":

                            bool confirmed = await DisplayAlertAsync(
                                "Delete anchor point",
                                $"Delete anchor point {request.AnchorPointName}?",
                                "Delete",
                                "Cancel");

                            if (!confirmed)
                                return;

                            _viewModel.DeleteAnchorPoint(
                                request.AnchorPointName);

                            break;

                        default:
                            return;
                    }

                    string anchorJson =
                        await _viewModel.LoadGeometryAsync();

                    if (_isAppearing)
                    {
                        Viewer.SendRawMessage(anchorJson);
                    }

                    return;
                }

                if (_viewModel.CanEditProjection)
                {
                    if (request.Action == "saveProjection")
                    {
                        var projection =
                            await _viewModel.SaveProjectionAsync(
                                request.SvgContent);

                        if (_isAppearing)
                        {
                            string response = JsonSerializer.Serialize(
                                new
                                {
                                    messageType = "projectionSaved",

                                    projectionId = projection.Id,

                                    name = projection.Name
                                });

                            Viewer.SendRawMessage(response);
                        }

                        return;
                    }

                    _viewModel.EditProjection(request);

                    string projectionJson =
                        await _viewModel.LoadGeometryAsync();

                    if (_isAppearing)
                    {
                        Viewer.SendRawMessage(projectionJson);
                    }

                    return;
                }

                switch (request.Action)
                {
                    case "editLrud":

                        _viewModel.EditLrudDistance(
                            request.StationName,
                            request.Direction,
                            request.Distance);

                        break;

                    case "editWallShot":

                        _viewModel.EditWallShot(
                            request.WallShotName,
                            request.Distance,
                            request.Compass,
                            request.Inclination);

                        break;

                    case "addWallShot":

                        _viewModel.AddWallShot(
                            request.StationName,
                            request.WallShotName,
                            request.Distance,
                            request.Compass,
                            request.Inclination,
                            request.Notes);

                        break;

                    case "deleteWallShot":

                        bool confirmed = await DisplayAlertAsync(
                            "Delete wall shot",
                            $"Delete wall shot {request.WallShotName}?",
                            "Delete",
                            "Cancel");

                        if (!confirmed)
                            return;

                        _viewModel.DeleteWallShot(
                            request.WallShotName);

                        break;

                    default:
                        return;
                }

                string json =
                    await _viewModel.LoadGeometryAsync();

                if (_isAppearing)
                {
                    Viewer.SendRawMessage(json);
                }
            }
            catch (Exception ex)
            {
                if (_isAppearing)
                {
                    if (_viewModel.CanEditProjection)
                    {
                        string response = JsonSerializer.Serialize(
                            new
                            {
                                messageType = "projectionError",

                                message = ex.Message
                            });

                        Viewer.SendRawMessage(response);
                    }
                    else
                    {
                        await DisplayAlertAsync(
                            "Editing error",
                            ex.Message,
                            "OK");
                    }
                }
            }
            finally
            {
                _viewModel.IsBusy = false;

                _isLoading = false;
            }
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