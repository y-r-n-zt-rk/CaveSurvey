using System.Text;
using CommunityToolkit.Maui.Storage;

namespace CaveSurvey.Services;

public static class FileExportService
{
    public static async Task<bool> SaveTextFileAsync(
        string projectName,
        string extension,
        string content)
    {
        string fileName =
            MakeSafeFileName(projectName) + extension;

        byte[] bytes = Encoding.UTF8.GetBytes(content);

        using var stream = new MemoryStream(bytes);

        var result = await FileSaver.Default.SaveAsync(
            fileName,
            stream,
            CancellationToken.None);

        if (result.IsSuccessful)
            return true;

        if (result.Exception is OperationCanceledException)
            return false;

        throw result.Exception ??
              new IOException("The file could not be saved.");
    }

    private static string MakeSafeFileName(string name)
    {
        const string invalidCharacters = "<>:\"/\\|?*";

        var safeName = new string(
            name.Select(c =>
                    invalidCharacters.Contains(c) ||
                    char.IsControl(c)
                        ? '_'
                        : c)
                .ToArray());

        safeName = safeName.Trim().TrimEnd('.');

        return string.IsNullOrWhiteSpace(safeName)
            ? "survey"
            : safeName;
    }
}