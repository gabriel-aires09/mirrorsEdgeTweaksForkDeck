using System.Diagnostics;
using System.IO;

namespace MirrorsEdgeTweaks.Services
{
    public interface IGameLauncher
    {
        // Launches the game executable, trying several start strategies. Throws
        // InvalidOperationException if every strategy fails.
        void Launch(string exePath, string arguments);

        // True if the executable matches the known Steam build (used to warn the user that
        // launching outside Steam may fail).
        bool IsSteamVersionExecutable(string exePath);
    }

    public class GameLauncherService : IGameLauncher
    {
        private const long SteamMirrorsEdgeExeSize = 31946072;

        public void Launch(string exePath, string arguments)
        {
            string? workingDirectory = Path.GetDirectoryName(exePath);
            if (string.IsNullOrWhiteSpace(workingDirectory) || !Directory.Exists(workingDirectory))
            {
                throw new InvalidOperationException("Could not determine a valid game working directory.");
            }

            List<string> launchErrors = new List<string>();

            if (TryStartProcess(exePath, arguments, workingDirectory, useShellExecute: false, launchErrors))
            {
                return;
            }

            if (TryStartProcess(exePath, arguments, workingDirectory, useShellExecute: true, launchErrors))
            {
                return;
            }

            if (TryStartViaSteam(launchErrors))
            {
                return;
            }

            throw new InvalidOperationException($"All launch strategies failed. {string.Join(" | ", launchErrors)}");
        }

        public bool IsSteamVersionExecutable(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                return false;
            }

            try
            {
                return new FileInfo(exePath).Length == SteamMirrorsEdgeExeSize;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryStartProcess(
            string exePath,
            string arguments,
            string workingDirectory,
            bool useShellExecute,
            List<string> launchErrors)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = useShellExecute
                };

                Process? process = Process.Start(startInfo);
                if (process == null)
                {
                    launchErrors.Add($"UseShellExecute={useShellExecute}: Process.Start returned null.");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                launchErrors.Add($"UseShellExecute={useShellExecute}: {ex.Message}");
                return false;
            }
        }
        private static bool TryStartViaSteam(List<string> launchErrors)
        {
        try
          {
              ProcessStartInfo startInfo = new ProcessStartInfo
              {
                  FileName = "steam",
                  Arguments = "steam://rungameid/17410",
                  UseShellExecute = false
              };

              Process? process = Process.Start(startInfo);
              if (process == null)
              {
                  launchErrors.Add("steam fallback: Process.Start returned null.");
                  return false;
              }

              return true;
          }
          catch (Exception ex)
          {
              launchErrors.Add($"steam fallback: {ex.Message}");
              return false;
          }
        }
    }
}
