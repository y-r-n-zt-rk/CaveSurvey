using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Services;

namespace CaveSurvey.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private double moveSensitivity;

    [ObservableProperty]
    private double orbitSensitivity;

    public SettingsViewModel()
    {
        MoveSensitivity =
            CameraSettingsService.MoveSensitivity;

        OrbitSensitivity =
            CameraSettingsService.OrbitSensitivity;
    }

    partial void OnMoveSensitivityChanged(double value)
    {
        CameraSettingsService.MoveSensitivity = value;
    }

    partial void OnOrbitSensitivityChanged(double value)
    {
        CameraSettingsService.OrbitSensitivity = value;
    }

    [RelayCommand]
    private void Reset()
    {
        CameraSettingsService.Reset();

        MoveSensitivity =
            CameraSettingsService.MoveSensitivity;

        OrbitSensitivity =
            CameraSettingsService.OrbitSensitivity;
    }

    [RelayCommand]
    private async Task Back()
    {
        await Shell.Current.GoToAsync("..");
    }
}