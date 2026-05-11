using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskService.Models;

namespace TaskService.Storage;

public sealed class AppStorage
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public string BaseDirectory { get; }
    public string TasksPath { get; }
    public string DialogsPath { get; }
    public string ResultsPath { get; }

    public AppStorage()
    {
        BaseDirectory = ProjectRootLocator.FindProjectRoot("TaskService.csproj");
        TasksPath = Path.Combine(BaseDirectory, "tasks.json");
        DialogsPath = Path.Combine(BaseDirectory, "dialogs.json");
        ResultsPath = Path.Combine(BaseDirectory, "results.json");
    }

    public List<TaskItem> LoadTasks() => LoadList<TaskItem>(TasksPath);
    public List<DialogItem> LoadDialogs() => LoadList<DialogItem>(DialogsPath);
    public List<ResultItem> LoadResults() => LoadList<ResultItem>(ResultsPath);

    public void SaveTasks(List<TaskItem> items) => SaveList(TasksPath, items);
    public void SaveDialogs(List<DialogItem> items) => SaveList(DialogsPath, items);
    public void SaveResults(List<ResultItem> items) => SaveList(ResultsPath, items);

    public void EnsureFilesExist()
    {
        EnsureFileExists(TasksPath);
        EnsureFileExists(DialogsPath);
        EnsureFileExists(ResultsPath);
    }

    private static void EnsureFileExists(string path)
    {
        if (File.Exists(path)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "[]");
    }

    private List<T> LoadList<T>(string path)
    {
        EnsureFileExists(path);

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<T>>(json, _jsonOptions) ?? new List<T>();
        }
        catch
        {
            // Некорректный JSON или неподдерживаемый формат — считаем как "пусто"
            return new List<T>();
        }
    }

    private void SaveList<T>(string path, List<T> items)
    {
        EnsureFileExists(path);
        var json = JsonSerializer.Serialize(items, _jsonOptions);
        File.WriteAllText(path, json);
    }
}

