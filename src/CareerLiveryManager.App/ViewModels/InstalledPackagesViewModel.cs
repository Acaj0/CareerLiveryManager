using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CareerLiveryManager.Core.Models;
using CareerLiveryManager.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CareerLiveryManager.App.ViewModels;

/// <summary>One row of the installed-packages list: the package plus whether its Remove button is
/// currently asking "are you sure?".</summary>
public sealed partial class InstalledPackageItem : ObservableObject
{
    public InstalledPackageItem(InstalledPackageInfo info)
    {
        Info = info;
        _priorityLevel = info.PriorityLevel;
    }

    public InstalledPackageInfo Info { get; }

    public string Title => Info.Title;
    public string AircraftSimObjectName => Info.AircraftSimObjectName;
    public string PackageFolder => Info.PackageFolder;
    public string? ThumbnailPath => Info.ThumbnailPath;
    // The small label under the title: the Career activity, or - for the A330 and MD-11 - the aircraft
    // version(s) the livery is for.
    public bool HasActivity => Info.HasActivity || Info.HasVariant;
    public string ActivityDisplayName => Info.HasActivity ? Info.ActivityDisplayName : Info.VariantDisplay;

    [ObservableProperty]
    private bool _isConfirmingRemove;

    [NotifyPropertyChangedFor(nameof(PriorityText), nameof(CanRaise), nameof(CanReset))]
    [ObservableProperty]
    private int _priorityLevel;

    public bool CanRaisePriority => Info.CanRaisePriority;
    public bool CanRaise => Info.CanRaisePriority && PriorityLevel < PriorityBooster.MaxLevel;
    public bool CanReset => Info.CanRaisePriority && PriorityLevel > 0;
    public string PriorityText => PriorityLevel == 0 ? "Priority: normal" : $"Priority: raised ({PriorityLevel} of {PriorityBooster.MaxLevel})";
}

public sealed partial class InstalledPackagesViewModel : ObservableObject
{
    private readonly InstalledPackagesManager _manager;
    private readonly SimProcessChecker _simProcessChecker;
    private readonly LogService _log;
    private readonly AppConfig _config;
    private readonly PriorityBooster _booster = new();

    public event EventHandler? BackRequested;

    public ObservableCollection<InstalledPackageItem> Packages { get; } = new();

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    /// <summary>"3 packages · 2 aircraft", shown under the title.</summary>
    [ObservableProperty]
    private string _summaryText = string.Empty;

    public bool IsEmpty => Packages.Count == 0;

    public InstalledPackagesViewModel(InstalledPackagesManager manager, SimProcessChecker simProcessChecker, LogService log, AppConfig config)
    {
        _manager = manager;
        _simProcessChecker = simProcessChecker;
        _log = log;
        _config = config;
        Reload();
    }

    private void Reload()
    {
        Packages.Clear();

        // Sorted for reading here only: the aircraft list relies on the manager's own order when it
        // picks which installed package's thumbnail to show, so that order is left alone.
        var ordered = _manager.List(_config.CommunityPath)
            .OrderBy(p => p.AircraftSimObjectName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.ActivityDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var package in ordered)
        {
            Packages.Add(new InstalledPackageItem(package));
        }

        var aircraftCount = ordered.Select(p => p.AircraftSimObjectName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        SummaryText = ordered.Count == 0
            ? string.Empty
            : $"{ordered.Count} {(ordered.Count == 1 ? "package" : "packages")} · {aircraftCount} aircraft";
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void AskRemove(InstalledPackageItem item)
    {
        foreach (var other in Packages)
        {
            other.IsConfirmingRemove = ReferenceEquals(other, item);
        }
    }

    [RelayCommand]
    private void CancelRemove(InstalledPackageItem item) => item.IsConfirmingRemove = false;

    [RelayCommand]
    private void ConfirmRemove(InstalledPackageItem item)
    {
        if (_simProcessChecker.IsSimRunning())
        {
            item.IsConfirmingRemove = false;
            StatusMessage = "Close MSFS completely before removing a package.";
            return;
        }

        try
        {
            _manager.Remove(item.PackageFolder);
            _log.Info($"Package removed: '{item.PackageFolder}'.");
            StatusMessage = string.Empty;
            Reload();
        }
        catch (Exception ex)
        {
            item.IsConfirmingRemove = false;
            StatusMessage = $"Error removing package: {ex.Message}";
            _log.Error($"Failed to remove package '{item.PackageFolder}'.", ex);
        }
    }

    [RelayCommand]
    private void RaisePriority(InstalledPackageItem item) => ChangePriority(item, raise: true);

    [RelayCommand]
    private void ResetPriority(InstalledPackageItem item) => ChangePriority(item, raise: false);

    private void ChangePriority(InstalledPackageItem item, bool raise)
    {
        if (_simProcessChecker.IsSimRunning())
        {
            StatusMessage = "Close MSFS completely before changing a package's priority.";
            return;
        }

        try
        {
            var result = raise ? _booster.Raise(item.PackageFolder) : _booster.Reset(item.PackageFolder);
            _log.Info($"Priority {(raise ? "raise" : "reset")} for '{item.PackageFolder}': {(result.Success ? "ok" : "not done")}, level {result.Level}. {result.Message}");
            StatusMessage = result.Success
                ? result.Message + " Restart MSFS and check Career again."
                : result.Message;
            if (result.Success)
            {
                Reload();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Couldn't change the priority: {ex.Message}";
            _log.Error($"Failed to change the priority of '{item.PackageFolder}'.", ex);
        }
    }

    [RelayCommand]
    private void OpenFolder(InstalledPackageItem item)
    {
        try
        {
            if (!Directory.Exists(item.PackageFolder))
            {
                StatusMessage = "That package folder no longer exists.";
                Reload();
                return;
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{item.PackageFolder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Couldn't open the folder: {ex.Message}";
            _log.Error($"Failed to open package folder '{item.PackageFolder}'.", ex);
        }
    }

    [RelayCommand]
    private void Back() => BackRequested?.Invoke(this, EventArgs.Empty);
}
