
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaveSurvey.Data;
using CaveSurvey.Models;

namespace CaveSurvey.ViewModels;

public partial class SurveyDataViewModel : ObservableObject
{
    private readonly CaveSurveyDatabase _database;

    private CaveProject? _project;

    public ObservableCollection<SurveyRowViewModel> Rows
        { get; } = new();

    [ObservableProperty]
    private string projectName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRow))]
    private SurveyRowViewModel? selectedRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveStatus))]
    private bool hasUnsavedChanges;

    [ObservableProperty]
    private int rowCount;

    public bool HasSelectedRow => SelectedRow != null;

    public bool IsNotBusy => !IsBusy;

    public string SaveStatus => HasUnsavedChanges
        ? "Unsaved changes"
        : "Saved";

    public SurveyDataViewModel(
        CaveSurveyDatabase database)
    {
        _database = database;
    }

    public void Initialize(CaveProject project)
    {
        _project = project;

        ProjectName = project.Name;
    }

    public async Task LoadSurveyDataAsync()
    {
        if (_project == null || IsBusy)
            return;

        IsBusy = true;

        try
        {
            await ReloadRowsAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Load error",
                ex.Message,
                "OK");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReloadRowsAsync()
    {
        var shots = await _database.GetSurveyShotsAsync(
            _project!.Id);

        foreach (var row in Rows)
        {
            row.PropertyChanged -= OnRowPropertyChanged;
        }

        Rows.Clear();

        SelectedRow = null;

        foreach (var shot in shots)
        {
            var row = SurveyRowViewModel.ConvertShot(shot);

            row.PropertyChanged += OnRowPropertyChanged;

            Rows.Add(row);
        }

        UpdateRowNumbers();

        HasUnsavedChanges = false;
    }

    private void OnRowPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName ==
            nameof(SurveyRowViewModel.RowNumber))
        {
            return;
        }

        HasUnsavedChanges = true;
    }

    private void UpdateRowNumbers()
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            Rows[i].RowNumber = i + 1;
        }

        RowCount = Rows.Count;
    }

    [RelayCommand]
    private void SelectRow(SurveyRowViewModel row)
    {
        SelectedRow = row;
    }

    [RelayCommand]
    private void AddRow()
    {
        if (IsBusy)
            return;

        var row = new SurveyRowViewModel();

        row.PropertyChanged += OnRowPropertyChanged;

        Rows.Add(row);

        SelectedRow = row;

        UpdateRowNumbers();

        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private void InsertRow()
    {
        if (IsBusy || SelectedRow == null)
            return;

        int index = Rows.IndexOf(SelectedRow);

        if (index < 0)
            return;

        var row = new SurveyRowViewModel();

        row.PropertyChanged += OnRowPropertyChanged;

        Rows.Insert(index, row);

        SelectedRow = row;

        UpdateRowNumbers();

        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private async Task DeleteRow()
    {
        if (IsBusy || SelectedRow == null)
            return;

        var row = SelectedRow;

        bool confirmed =
            await Shell.Current.DisplayAlertAsync(
                "Delete row",
                $"Delete survey row {row.RowNumber}?",
                "Delete",
                "Cancel");

        if (!confirmed)
            return;

        int index = Rows.IndexOf(row);

        if (index < 0)
            return;

        row.PropertyChanged -= OnRowPropertyChanged;

        Rows.Remove(row);

        SelectedRow = Rows.Count == 0
            ? null
            : Rows[Math.Min(index, Rows.Count - 1)];

        UpdateRowNumbers();

        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private async Task Save()
    {
        if (IsBusy || _project == null)
            return;

        IsBusy = true;

        try
        {
            var shots = new List<SurveyShot>();

            for (int i = 0; i < Rows.Count; i++)
            {
                shots.Add(
                    Rows[i].MakeShot(_project.Id, i));
            }

            await _database.SaveSurveyDataAsync(
                _project.Id,
                shots);

            await ReloadRowsAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync(
                "Save error",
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

        if (HasUnsavedChanges)
        {
            bool discard =
                await Shell.Current.DisplayAlertAsync(
                    "Unsaved changes",
                    "Leave without saving your changes?",
                    "Discard",
                    "Cancel");

            if (!discard)
                return;
        }

        await Shell.Current.GoToAsync("..");
    }
}
