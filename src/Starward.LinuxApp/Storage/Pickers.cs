// Pickers: the WinAppSDK 1.7 picker surface (Microsoft.Windows.Storage.Pickers) over Uno's
// Windows.Storage.Pickers, which Uno drives through the desktop portal on Linux.
//
// Responsible for: letting upstream file/folder dialogs compile and run unchanged — the new
//                  instance-based pickers upstream uses, with the same filter and result shapes.
// Not responsible for: owning-window modal behaviour. Uno's pickers ignore WindowId and ask the
//                      portal instead; that difference is recorded as a platform seam.
// Update when: upstream starts using picker members that are not listed here, or Uno grows a
//              native Microsoft.Windows.Storage.Pickers implementation.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI;

namespace Microsoft.Windows.Storage.Pickers;

/// <summary>File chosen by a picker; upstream only reads <see cref="Path"/>.</summary>
public sealed class PickFileResult
{
    internal PickFileResult(string path) => Path = path;

    public string Path { get; }
}

/// <summary>WinAppSDK's start folder names; Uno's enum carries the same members.</summary>
public enum PickerLocationId
{
    DocumentsLibrary,
    ComputerFolder,
    Desktop,
    Downloads,
    HomeGroup,
    MusicLibrary,
    PicturesLibrary,
    VideosLibrary,
    Objects3D,
    Unspecified,
}

public sealed class FileOpenPicker
{
    private readonly global::Windows.Storage.Pickers.FileOpenPicker _picker = new();

    public FileOpenPicker(WindowId windowId) { }

    public PickerLocationId SuggestedStartLocation
    {
        get => (PickerLocationId)_picker.SuggestedStartLocation;
        set => _picker.SuggestedStartLocation = (global::Windows.Storage.Pickers.PickerLocationId)value;
    }

    public IList<string> FileTypeFilter => _picker.FileTypeFilter;

    public async Task<PickFileResult?> PickSingleFileAsync()
    {
        var file = await _picker.PickSingleFileAsync();
        return file is null ? null : new PickFileResult(file.Path);
    }

    public async Task<IReadOnlyList<PickFileResult>> PickMultipleFilesAsync()
    {
        var files = await _picker.PickMultipleFilesAsync();
        var results = new List<PickFileResult>(files.Count);
        foreach (var file in files)
        {
            results.Add(new PickFileResult(file.Path));
        }

        return results;
    }
}

public sealed class FileSavePicker
{
    private readonly global::Windows.Storage.Pickers.FileSavePicker _picker = new();

    public FileSavePicker(WindowId windowId) { }

    public PickerLocationId SuggestedStartLocation
    {
        get => (PickerLocationId)_picker.SuggestedStartLocation;
        set => _picker.SuggestedStartLocation = (global::Windows.Storage.Pickers.PickerLocationId)value;
    }

    public string SuggestedFileName
    {
        get => _picker.SuggestedFileName;
        set => _picker.SuggestedFileName = value;
    }

    public IDictionary<string, IList<string>> FileTypeChoices => _picker.FileTypeChoices;

    public async Task<PickFileResult?> PickSaveFileAsync()
    {
        var file = await _picker.PickSaveFileAsync();
        return file is null ? null : new PickFileResult(file.Path);
    }
}

public sealed class FolderPicker
{
    private readonly global::Windows.Storage.Pickers.FolderPicker _picker = new();

    public FolderPicker(WindowId windowId) { }

    public PickerLocationId SuggestedStartLocation
    {
        get => (PickerLocationId)_picker.SuggestedStartLocation;
        set => _picker.SuggestedStartLocation = (global::Windows.Storage.Pickers.PickerLocationId)value;
    }

    public async Task<PickFileResult?> PickSingleFolderAsync()
    {
        var folder = await _picker.PickSingleFolderAsync();
        return folder is null ? null : new PickFileResult(folder.Path);
    }
}
