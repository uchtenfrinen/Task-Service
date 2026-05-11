using TaskService.Models;
using TaskService.Storage;

namespace TaskService.Services;

public sealed class TaskAppService
{
    private readonly AppStorage _storage;
    private readonly List<TaskItem> _tasks;
    private readonly List<DialogItem> _dialogs;
    private readonly List<ResultItem> _results;

    public TaskAppService(AppStorage storage)
    {
        _storage = storage;
        _storage.EnsureFilesExist();
        _tasks = _storage.LoadTasks();
        _dialogs = _storage.LoadDialogs();
        _results = _storage.LoadResults();
    }

    // ---------- TASKS ----------
    public IReadOnlyList<TaskItem> GetTasks() => _tasks;

    public TaskItem GetTaskById(int id) =>
        _tasks.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException("Задача не найдена");

    public TaskItem AddTask(string title, string category, string description, PriorityLevel importance, DateOnly? deadline)
    {
        title = (title ?? "").Trim();
        category = (category ?? "").Trim();
        description = (description ?? "").Trim();

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Название не может быть пустым");
        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Категория не может быть пустой");

        var id = _tasks.Count == 0 ? 1 : _tasks.Max(t => t.Id) + 1;

        var item = new TaskItem
        {
            Id = id,
            Title = title,
            Category = category,
            Description = description,
            Importance = importance,
            AddedDate = DateOnly.FromDateTime(DateTime.Now),
            Deadline = deadline,
            IsCompleted = false
        };

        _tasks.Add(item);
        SaveTasks();
        return item;
    }

    public void UpdateTask(int id, string title, string category, string description, PriorityLevel importance, DateOnly? deadline)
    {
        var t = GetTaskById(id);

        title = (title ?? "").Trim();
        category = (category ?? "").Trim();
        description = (description ?? "").Trim();

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Название не может быть пустым");
        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Категория не может быть пустой");

        t.Title = title;
        t.Category = category;
        t.Description = description;
        t.Importance = importance;
        t.Deadline = deadline;

        SaveTasks();
    }

    public void SetTaskCompleted(int id, bool completed)
    {
        var t = GetTaskById(id);
        t.IsCompleted = completed;
        SaveTasks();
    }

    public void DeleteTask(int id)
    {
        var before = _tasks.Count;
        _tasks.RemoveAll(t => t.Id == id);
        if (_tasks.Count == before)
        {
            throw new ArgumentException("Задача не найдена");
        }

        SaveTasks();
    }

    public List<string> GetAllCategories() =>
        _tasks.Select(t => t.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IEnumerable<TaskItem> SearchTasks(string query)
    {
        query = (query ?? string.Empty).Trim();
        if (query.Length == 0)
        {
            throw new ArgumentException("Введите текст для поиска");
        }
        string q = query.ToLowerInvariant();
        DateOnly? date = null;

        if (DateOnly.TryParseExact(query, "dd.MM.yyyy", out var parsedDate))
        {
            date = parsedDate;
        }

        PriorityLevel? importance = TryParseImportance(q);
        bool? status = TryParseStatus(q);
        var result = new List<TaskItem>();
        for (int i = 0; i < _tasks.Count; i++)
        {
            var t = _tasks[i];
            bool textMatch =
                t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                t.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(t.Description) &&
                 t.Description.Contains(query, StringComparison.OrdinalIgnoreCase));


            bool importanceMatch = importance.HasValue && t.Importance == importance.Value;
            bool statusMatch = status.HasValue && t.IsCompleted == status.Value;
            bool dateMatch =
                date.HasValue &&
                (t.AddedDate == date.Value ||
                 (t.Deadline.HasValue && t.Deadline.Value == date.Value));

            if (textMatch || importanceMatch || statusMatch || dateMatch)
            {
                result.Add(t);
            }
        }
        return result;
    }

    public List<TaskItem> SortTasks(List<TaskItem> tasks, TaskSortField field, bool ascending)
    {
        var sorted = new List<TaskItem>();
        foreach (var task in tasks)
            sorted.Add(task);

        var textComparer = StringComparer.OrdinalIgnoreCase;
        var direction = ascending ? 1 : -1;

        sorted.Sort((a, b) =>
        {
            var primary = field switch
            {
                TaskSortField.Title => textComparer.Compare(a.Title, b.Title),
                TaskSortField.Category => textComparer.Compare(a.Category, b.Category),
                TaskSortField.Importance => a.Importance.CompareTo(b.Importance),
                TaskSortField.Status => a.IsCompleted.CompareTo(b.IsCompleted),
                TaskSortField.DateAdded => a.AddedDate.CompareTo(b.AddedDate),
                TaskSortField.Deadline => CompareDeadline(a, b),
                _ => a.Id.CompareTo(b.Id)
            };

            if (primary != 0)
                return primary * direction;

            // Стабильный и предсказуемый tie-breaker.
            return a.Id.CompareTo(b.Id);
        });

        return sorted;
    }

    private static int CompareDeadline(TaskItem a, TaskItem b)
    {
        var aHas = a.Deadline.HasValue;
        var bHas = b.Deadline.HasValue;

        if (aHas && bHas)
            return a.Deadline!.Value.CompareTo(b.Deadline!.Value);
        if (aHas) return -1;
        if (bHas) return 1;
        return 0;
    }

    // ---------- DIALOGS ----------
    public IReadOnlyList<DialogItem> GetDialogs() => _dialogs;

    public IReadOnlyList<DialogItem> GetDialogsForTaskTitle(string taskTitle) =>
        _dialogs.Where(d => string.Equals(d.TaskTitle, taskTitle, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Id)
            .ToList();

    public DialogItem AddDialogMessage(string taskTitle, string role, string message, DateOnly sentDate)
    {
        taskTitle = (taskTitle ?? "").Trim();
        role = (role ?? "").Trim();
        message = (message ?? "").Trim();

        if (string.IsNullOrWhiteSpace(taskTitle))
            throw new ArgumentException("Название задачи не может быть пустым");
        if (string.IsNullOrWhiteSpace(role))
            throw new ArgumentException("Роль не может быть пустой");
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Сообщение не может быть пустым");

        var id = _dialogs.Count == 0 ? 1 : _dialogs.Max(d => d.Id) + 1;
        var item = new DialogItem
        {
            Id = id,
            TaskTitle = taskTitle,
            Role = role,
            Message = message,
            SentDate = sentDate
        };

        _dialogs.Add(item);
        SaveDialogs();
        return item;
    }

    // ---------- RESULTS ----------
    public IReadOnlyList<ResultItem> GetResults() => _results;

    public ResultItem? GetResultById(int id) =>
        _results.FirstOrDefault(r => r.Id == id);

    /// <summary>Находит задачу по сохранённому TaskId или по названию (старые записи).</summary>
    public TaskItem? FindTaskForResult(ResultItem result)
    {
        if (result.TaskId > 0)
        {
            var byId = _tasks.FirstOrDefault(t => t.Id == result.TaskId);
            if (byId is not null)
                return byId;
        }

        return _tasks.FirstOrDefault(t =>
            string.Equals(t.Title, result.TaskTitle, StringComparison.OrdinalIgnoreCase));
    }

    public ResultItem AddResult(int taskId, string taskTitle, string description, DateTime completedAt)
    {
        taskTitle = (taskTitle ?? "").Trim();
        description = (description ?? "").Trim();

        if (taskId <= 0)
            throw new ArgumentException("Некорректный ID задачи");
        if (string.IsNullOrWhiteSpace(taskTitle))
            throw new ArgumentException("Название задачи не может быть пустым");
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Описание результата не может быть пустым");

        var id = _results.Count == 0 ? 1 : _results.Max(r => r.Id) + 1;
        var item = new ResultItem
        {
            Id = id,
            TaskId = taskId,
            TaskTitle = taskTitle,
            Description = description,
            CompletedAt = completedAt
        };

        _results.Add(item);
        SaveResults();
        return item;
    }

    // ---------- SAVE ----------
    public void SaveTasks() => _storage.SaveTasks(_tasks);
    public void SaveDialogs() => _storage.SaveDialogs(_dialogs);
    public void SaveResults() => _storage.SaveResults(_results);

    private static PriorityLevel? TryParseImportance(string q)
    {
        // числа/слова
        if (q is "1" or "low" or "низкий" or "низкая") return PriorityLevel.Low;
        if (q is "2" or "medium" or "средний" or "средняя") return PriorityLevel.Medium;
        if (q is "3" or "high" or "высокий" or "высокая") return PriorityLevel.High;

        if (q.Contains("низк")) return PriorityLevel.Low;
        if (q.Contains("средн")) return PriorityLevel.Medium;
        if (q.Contains("высок")) return PriorityLevel.High;

        return null;
    }

    private static bool? TryParseStatus(string q)
    {
        if (q.Contains("выполн")) return true;
        if (q.Contains("готов")) return true;

        if (q.Contains("не выполн") || q.Contains("невыполн") || q.Contains("не готов"))
            return false;

        return null;
    }
}

