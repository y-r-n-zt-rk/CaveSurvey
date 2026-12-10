
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Data;
using CaveSurvey.Models;
using CaveSurvey.Services;

namespace CaveSurvey.ViewModels;

public partial class ExportViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private CaveProject? _project;

    [ObservableProperty]
    private string projectName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    public bool IsNotBusy => !IsBusy;

    public ExportViewModel(CaveSurveyDatabase database)
    {
        _database = database;
    }

    public void Initialize(CaveProject project)
    {
        _project = project;

        ProjectName = project.Name;
    }

    [RelayCommand]
    private async Task ExportCsv()
    {
        if (_project == null || IsBusy)
            return;

        IsBusy = true;

        try
        {
            var shots = await _database.GetSurveyShotsAsync(
                _project.Id);

            if (shots.Count == 0)
            {
                await Shell.Current.DisplayAlertAsync(
                    "No survey data",
                    "There are no survey rows to export.",
                    "OK");

                return;
            }

            string csv = SurveyCsvService.Write(shots);

            bool saved =
                await FileExportService.SaveTextFileAsync(
                    _project.Name,
                    ".csv",
                    csv);

            if (saved)
            {
                await Shell.Current.DisplayAlertAsync(
                    "Export successful",
                    "Survey data exported successfully.",
                    "OK");
            }
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Export error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task Back()
    {
        if (IsBusy)
            return;

        await Shell.Current.GoToAsync("..");
    }
}
