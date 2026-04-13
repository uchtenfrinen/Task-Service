namespace TaskService;

public enum TaskDateField
{
    AddedDate = 1,
    Deadline = 2
}

public enum TaskSortField
{
    Title = 1,
    Category = 2,
    Importance = 3,
    Status = 4,
    DateAdded = 5,
    Deadline = 6
}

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
            throw new ArgumentException("Задача не найдена");

        // диалоги/результаты привязаны по названию задачи (по заданию),
        // поэтому при удалении задачи ничего "жёстко" не каскадируем.
        SaveTasks();
    }

    public List<string> GetAllCategories() =>
        _tasks.Select(t => t.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IEnumerable<TaskItem> SearchTasksByTitle(string titlePart)
    {
        titlePart = (titlePart ?? "").Trim();
        if (string.IsNullOrWhiteSpace(titlePart))
            throw new ArgumentException("Введите строку для поиска");

        return _tasks.Where(t => t.Title.Contains(titlePart, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<TaskItem> SearchTasksByCategory(string category)
    {
        category = (category ?? "").Trim();
        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Введите категорию");

        return _tasks.Where(t => string.Equals(t.Category, category, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<TaskItem> SearchTasksByImportance(PriorityLevel importance) =>
        _tasks.Where(t => t.Importance == importance);

    public IEnumerable<TaskItem> SearchTasksByStatus(bool isCompleted) =>
        _tasks.Where(t => t.IsCompleted == isCompleted);

    public IEnumerable<TaskItem> SearchTasksByDate(TaskDateField field, DateOnly date)
    {
        return field switch
        {
            TaskDateField.AddedDate => _tasks.Where(t => t.AddedDate == date),
            TaskDateField.Deadline => _tasks.Where(t => t.Deadline.HasValue && t.Deadline.Value == date),
            _ => _tasks
        };
    }

    public IEnumerable<TaskItem> SortTasks(IEnumerable<TaskItem> tasks, TaskSortField field, bool ascending)
    {
        IOrderedEnumerable<TaskItem> ordered = field switch
        {
            TaskSortField.Title => ascending
                ? tasks.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
                : tasks.OrderByDescending(t => t.Title, StringComparer.OrdinalIgnoreCase),

            TaskSortField.Category => ascending
                ? tasks.OrderBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
                : tasks.OrderByDescending(t => t.Category, StringComparer.OrdinalIgnoreCase),

            TaskSortField.Importance => ascending
                ? tasks.OrderBy(t => t.Importance)
                : tasks.OrderByDescending(t => t.Importance),

            TaskSortField.Status => ascending
                ? tasks.OrderBy(t => t.IsCompleted)
                : tasks.OrderByDescending(t => t.IsCompleted),

            TaskSortField.DateAdded => ascending
                ? tasks.OrderBy(t => t.AddedDate)
                : tasks.OrderByDescending(t => t.AddedDate),

            TaskSortField.Deadline => ascending
                ? tasks.OrderBy(t => t.Deadline.HasValue ? 0 : 1).ThenBy(t => t.Deadline)
                : tasks.OrderBy(t => t.Deadline.HasValue ? 0 : 1).ThenByDescending(t => t.Deadline),

            _ => tasks.OrderBy(t => t.Id)
        };

        return ordered.ThenBy(t => t.Id);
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

    public ResultItem AddResult(string taskTitle, string description, DateOnly completedDate)
    {
        taskTitle = (taskTitle ?? "").Trim();
        description = (description ?? "").Trim();

        if (string.IsNullOrWhiteSpace(taskTitle))
            throw new ArgumentException("Название задачи не может быть пустым");
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Описание результата не может быть пустым");

        var id = _results.Count == 0 ? 1 : _results.Max(r => r.Id) + 1;
        var item = new ResultItem
        {
            Id = id,
            TaskTitle = taskTitle,
            Description = description,
            CompletedDate = completedDate
        };

        _results.Add(item);
        SaveResults();
        return item;
    }

    // ---------- SAVE ----------
    public void SaveTasks() => _storage.SaveTasks(_tasks);
    public void SaveDialogs() => _storage.SaveDialogs(_dialogs);
    public void SaveResults() => _storage.SaveResults(_results);
}
