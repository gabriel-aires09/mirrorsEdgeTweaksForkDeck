using MirrorsEdgeTweaks.Models;
using System.IO;

namespace MirrorsEdgeTweaks.Helpers
{
    // Resolves the folder that holds the game's own TdEngine.ini/TdInput.ini (and the sibling
    // Published/ folder used by Tweaks Scripts). Prefers the user-selected override so the app
    // works when the real config lives somewhere other than this OS/user's Documents folder
    // (e.g. a Proton prefix on Steam Deck), falling back to the standard Windows location.
    public static class GameDocumentsPaths
    {
        public static string GetConfigDirectory(GameConfiguration config) =>
            !string.IsNullOrEmpty(config.ConfigDirectoryOverride)
                ? config.ConfigDirectoryOverride
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "EA Games", "Mirror's Edge", "TdGame", "Config");

        public static string GetPublishedDirectory(GameConfiguration config) =>
            Path.Combine(Path.GetDirectoryName(GetConfigDirectory(config))!, "Published");
    }
}
