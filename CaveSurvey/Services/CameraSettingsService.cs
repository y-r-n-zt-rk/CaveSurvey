namespace CaveSurvey.Services;

public static class CameraSettingsService
{
    public const double DefaultMoveSensitivity = 1.0;
    public const double DefaultOrbitSensitivity = 1.0;

    private const string MoveKey = "MoveSensitivity";
    private const string OrbitKey = "OrbitSensitivity";

    public static double MoveSensitivity
    {
        get => Preferences.Default.Get(
            MoveKey, DefaultMoveSensitivity);

        set => Preferences.Default.Set(
            MoveKey, Math.Clamp(value, 0.1, 3.0));
    }

    public static double OrbitSensitivity
    {
        get => Preferences.Default.Get(
            OrbitKey, DefaultOrbitSensitivity);

        set => Preferences.Default.Set(
            OrbitKey, Math.Clamp(value, 0.1, 3.0));
    }

    public static void Reset()
    {
        MoveSensitivity = DefaultMoveSensitivity;
        OrbitSensitivity = DefaultOrbitSensitivity;
    }
}