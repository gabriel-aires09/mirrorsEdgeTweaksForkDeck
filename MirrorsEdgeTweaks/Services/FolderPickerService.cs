using global::Avalonia;
using global::Avalonia.Controls.ApplicationLifetimes;
using global::Avalonia.Platform.Storage;

namespace MirrorsEdgeTweaks.Services
{
    public interface IFolderPickerService
    {
        Task<string?> PickFolderAsync(string description, string? initialPath);
    }

    // Resolves the main window lazily, at call time, rather than taking it as a constructor
    // dependency - the DI container builds the whole service graph (including this one) while
    // resolving MainWindow itself, so a constructor-injected Window would be a circular
    // dependency. By the time a caller actually invokes PickFolderAsync (a user clicking a
    // button), the main window is guaranteed to already exist.
    public class FolderPickerService : IFolderPickerService
    {
        public async Task<string?> PickFolderAsync(string description, string? initialPath)
        {
            var window = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
            if (window == null)
                return null;

            var storageProvider = window.StorageProvider;
            IStorageFolder? startLocation = !string.IsNullOrEmpty(initialPath)
                ? await storageProvider.TryGetFolderFromPathAsync(initialPath)
                : null;

            var result = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = description,
                SuggestedStartLocation = startLocation,
                AllowMultiple = false,
            });

            return result.Count > 0 ? result[0].Path.LocalPath : null;
        }
    }
}
