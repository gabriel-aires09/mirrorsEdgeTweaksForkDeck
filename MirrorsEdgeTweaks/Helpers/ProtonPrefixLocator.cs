using System.IO;

namespace MirrorsEdgeTweaks.Helpers
{
    public static class ProtonPrefixLocator
    {
        private const string MirrorsEdgeAppId = "17410"; // Steam AppID

        public static string? FindConfigDirectory()
        {
            string steamRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".steam", "steam", "steamapps", "compatdata", MirrorsEdgeAppId,
                "pfx", "drive_c", "users", "steamuser", "Documents");

            string candidate = Path.Combine(steamRoot, "EA Games", "Mirror's Edge", "TdGame", "Config");
            
            return Directory.Exists(candidate) ? candidate : null;
        }
    }
}
