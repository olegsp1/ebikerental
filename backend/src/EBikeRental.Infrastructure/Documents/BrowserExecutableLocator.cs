using System.Text;

namespace EBikeRental.Infrastructure.Documents;

internal static class BrowserExecutableLocator
{
    public static string Resolve()
    {
        var configured = FirstNonEmpty(
            Environment.GetEnvironmentVariable("CONTRACT_BROWSER_PATH"),
            Environment.GetEnvironmentVariable("PUPPETEER_EXECUTABLE_PATH"),
            Environment.GetEnvironmentVariable("CHROME_PATH"));

        if (configured is not null)
        {
            if (File.Exists(configured))
            {
                return configured;
            }

            throw new InvalidOperationException(
                $"Browser executable '{configured}' configured for contract rendering was not found.");
        }

        foreach (var candidate in Candidates())
        {
            if (File.Exists(candidate) && !IsSnapWrapper(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            "No Chromium, Chrome or Edge executable was found for HTML contract rendering. " +
            "Install one or set CONTRACT_BROWSER_PATH (or PUPPETEER_EXECUTABLE_PATH).");
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    private static IEnumerable<string> Candidates()
    {
        if (OperatingSystem.IsWindows())
        {
            var programFiles = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFilesX86);
            var localAppData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);

            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                yield return Path.Combine(
                    localAppData, "Google", "Chrome", "Application", "chrome.exe");
            }

            if (!string.IsNullOrWhiteSpace(programFiles))
            {
                yield return Path.Combine(
                    programFiles, "Google", "Chrome", "Application", "chrome.exe");
                yield return Path.Combine(
                    programFiles, "Microsoft", "Edge", "Application", "msedge.exe");
            }

            if (!string.IsNullOrWhiteSpace(programFilesX86))
            {
                yield return Path.Combine(
                    programFilesX86, "Google", "Chrome", "Application", "chrome.exe");
                yield return Path.Combine(
                    programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe");
            }

            yield break;
        }

        if (OperatingSystem.IsMacOS())
        {
            yield return "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
            yield return "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge";
            yield return "/Applications/Chromium.app/Contents/MacOS/Chromium";
            yield break;
        }

        yield return "/usr/bin/google-chrome-stable";
        yield return "/usr/bin/google-chrome";
        yield return "/usr/bin/chromium";
        yield return "/usr/bin/chromium-browser";
        yield return "/usr/bin/microsoft-edge";
    }

    private static bool IsSnapWrapper(string path)
    {
        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var buffer = new byte[4096];
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read < 2 || buffer[0] != (byte)'#' || buffer[1] != (byte)'!')
            {
                return false;
            }

            var text = Encoding.ASCII.GetString(buffer, 0, read);
            return text.Contains("snap", StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
