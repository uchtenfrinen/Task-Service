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
    public List<TaskItem> GetTasks() => _tasks;

    public TaskItem GetTaskById(int id)
    {
        TaskItem? task = _tasks.FirstOrDefault(taskItem => taskItem.Id == id);
        if (task == null)
        {
            throw new ArgumentException("Задача не найдена");
        }
        return task;
    }

    public TaskItem AddTask(string title, string category, string description, PriorityLevel importance, DateOnly? deadline)
    {
        if (title == null)
        {
            title = "";
        }
        title = title.Trim();

        if (category == null)
        {
            category = "";
        }
        category = category.Trim();

        if (description == null)
        {
            description = "";
        }
        description = description.Trim();

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название не может быть пустым");
        }
        if (string.IsNullOrWhiteSpace(category))
        {
            throw new ArgumentException("Категория не может быть пустой");
        }

        int id;
        if (_tasks.Count == 0)
        {
            id = 1;
        }
        else
        {
            id = _tasks.Max(taskItem => taskItem.Id) + 1;
        }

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
        TaskItem task = GetTaskById(id);

        if (title == null)
        {
            title = "";
        }
        title = title.Trim();

        if (category == null)
        {
            category = "";
        }
        category = category.Trim();

        if (description == null)
        {
            description = "";
        }
        description = description.Trim();

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название не может быть пустым");
        }
        if (string.IsNullOrWhiteSpace(category))
        {
            throw new ArgumentException("Категория не может быть пустой");
        }

        task.Title = title;
        task.Category = category;
        task.Description = description;
        task.Importance = importance;
        task.Deadline = deadline;

        SaveTasks();
    }

    public void SetTaskCompleted(int id, bool completed)
    {
        TaskItem task = GetTaskById(id);
        task.IsCompleted = completed;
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

    public List<string> GetAllCategories()
    {
        var categories = new List<string>();
        for (int index = 0; index < _tasks.Count; index++)
        {
            string category = _tasks[index].Category;
            if (!string.IsNullOrWhiteSpace(category))
            {
                categories.Add(category);
            }
        }

        categories.Sort((left, right) => string.Compare(left.ToLower(), right.ToLower()));

        return categories;
    }

    public List<TaskItem> SearchTasks(string query)
    {
        if (query == null)
        {
            query = string.Empty;
        }
        query = query.Trim();
        if (query.Length == 0)
        {
            throw new ArgumentException("Введите текст для поиска");
        }
        string searchQueryLower = query.ToLower();
        DateOnly? date = null;

        if (DateOnly.TryParseExact(query, "dd.MM.yyyy", out var parsedDate))
        {
            date = parsedDate;
        }

        PriorityLevel? importance = TryParseImportance(searchQueryLower);
        bool? status = TryParseStatus(searchQueryLower);
        string queryLower = query.ToLower();
        var foundTasks = new List<TaskItem>();
        for (int index = 0; index < _tasks.Count; index++)
        {
            TaskItem task = _tasks[index];
            bool titleContainsQuery = task.Title.ToLower().Contains(queryLower);
            bool categoryContainsQuery = task.Category.ToLower().Contains(queryLower);
            bool descriptionContainsQuery =
                !string.IsNullOrWhiteSpace(task.Description) &&
                task.Description.ToLower().Contains(queryLower);
            bool textMatch = false;
            if (titleContainsQuery || categoryContainsQuery || descriptionContainsQuery)
            {
                textMatch = true;
            }

            bool importanceMatch = false;
            if (importance.HasValue && task.Importance == importance.Value)
            {
                importanceMatch = true;
            }

            bool statusMatch = false;
            if (status.HasValue && task.IsCompleted == status.Value)
            {
                statusMatch = true;
            }

            bool dateMatch = false;
            if (date.HasValue)
            {
                if (task.AddedDate == date.Value)
                {
                    dateMatch = true;
                }
                else if (task.Deadline.HasValue && task.Deadline.Value == date.Value)
                {
                    dateMatch = true;
                }
            }

            if (textMatch || importanceMatch || statusMatch || dateMatch)
            {
                foundTasks.Add(task);
            }
        }
        return foundTasks;
    }

    public List<TaskItem> SortTasks(List<TaskItem> tasks, TaskSortField field, bool ascending)
    {
        var sorted = new List<TaskItem>();
        foreach (var task in tasks)
        {
            sorted.Add(task);
        }

        int sortDirection;
        if (ascending)
        {
            sortDirection = 1;
        }
        else
        {
            sortDirection = -1;
        }

        sorted.Sort((leftTask, rightTask) => CompareTasksForSort(leftTask, rightTask, field, sortDirection));

        return sorted;
    }

    private static int CompareTasksForSort(TaskItem leftTask, TaskItem rightTask, TaskSortField field, int sortDirection)
    {
        int primaryCompareResult = CompareTasksByField(leftTask, rightTask, field);

        if (primaryCompareResult != 0)
        {
            return primaryCompareResult * sortDirection;
        }

        return leftTask.Id.CompareTo(rightTask.Id);
    }

    private static int CompareTasksByField(TaskItem leftTask, TaskItem rightTask, TaskSortField field)
    {
        switch (field)
        {
            case TaskSortField.Title:
                return string.Compare(leftTask.Title.ToLower(), rightTask.Title.ToLower());

            case TaskSortField.Category:
                return string.Compare(leftTask.Category.ToLower(), rightTask.Category.ToLower());

            case TaskSortField.Importance:
                return leftTask.Importance.CompareTo(rightTask.Importance);

            case TaskSortField.Status:
                return leftTask.IsCompleted.CompareTo(rightTask.IsCompleted);

            case TaskSortField.DateAdded:
                return leftTask.AddedDate.CompareTo(rightTask.AddedDate);

            case TaskSortField.Deadline:
                return CompareDeadline(leftTask, rightTask);

            default:
                return leftTask.Id.CompareTo(rightTask.Id);
        }
    }

    private static int CompareDeadline(TaskItem leftTask, TaskItem rightTask)
    {
        bool leftHasDeadline = leftTask.Deadline.HasValue;
        bool rightHasDeadline = rightTask.Deadline.HasValue;

        if (leftHasDeadline && rightHasDeadline)
        {
            return leftTask.Deadline!.Value.CompareTo(rightTask.Deadline!.Value);
        }
        if (leftHasDeadline)
        {
            return -1;
        }
        if (rightHasDeadline)
        {
            return 1;
        }
        return 0;
    }

    // ---------- DIALOGS ----------
    public List<DialogItem> GetDialogs() => _dialogs;

    public List<DialogItem> GetDialogsForTaskTitle(string taskTitle)
    {
        var dialogsForTask = new List<DialogItem>();
        string taskTitleLower = taskTitle.ToLower();

        for (int index = 0; index < _dialogs.Count; index++)
        {
            DialogItem dialog = _dialogs[index];
            if (dialog.TaskTitle.ToLower() == taskTitleLower)
            {
                dialogsForTask.Add(dialog);
            }
        }

        dialogsForTask.Sort((left, right) => left.Id.CompareTo(right.Id));
        return dialogsForTask;
    }

    public DialogItem AddDialogMessage(string taskTitle, string role, string message, DateOnly sentDate)
    {
        if (taskTitle == null)
        {
            taskTitle = "";
        }
        taskTitle = taskTitle.Trim();

        if (role == null)
        {
            role = "";
        }
        role = role.Trim();

        if (message == null)
        {
            message = "";
        }
        message = message.Trim();

        if (string.IsNullOrWhiteSpace(taskTitle))
        {
            throw new ArgumentException("Название задачи не может быть пустым");
        }
        if (string.IsNullOrWhiteSpace(role))
        {
            throw new ArgumentException("Роль не может быть пустой");
        }
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Сообщение не может быть пустым");
        }

        int id;
        if (_dialogs.Count == 0)
        {
            id = 1;
        }
        else
        {
            id = _dialogs.Max(dialog => dialog.Id) + 1;
        }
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
    public List<ResultItem> GetResults() => _results;

    public ResultItem? GetResultById(int id) =>
        _results.FirstOrDefault(r => r.Id == id);

    /// <summary>Находит задачу по сохранённому TaskId или по названию (старые записи).</summary>
    public TaskItem? FindTaskForResult(ResultItem result)
    {
        if (result.TaskId > 0)
        {
            for (int index = 0; index < _tasks.Count; index++)
            {
                TaskItem task = _tasks[index];
                if (task.Id == result.TaskId)
                {
                    return task;
                }
            }
        }

        string resultTaskTitleLower = result.TaskTitle.ToLower();
        for (int index = 0; index < _tasks.Count; index++)
        {
            TaskItem task = _tasks[index];
            if (task.Title.ToLower() == resultTaskTitleLower)
            {
                return task;
            }
        }

        return null;
    }

    public ResultItem AddResult(int taskId, string taskTitle, string description, DateTime completedAt)
    {
        if (taskTitle == null)
        {
            taskTitle = "";
        }
        taskTitle = taskTitle.Trim();

        if (description == null)
        {
            description = "";
        }
        description = description.Trim();

        if (taskId <= 0)
        {
            throw new ArgumentException("Некорректный ID задачи");
        }
        if (string.IsNullOrWhiteSpace(taskTitle))
        {
            throw new ArgumentException("Название задачи не может быть пустым");
        }
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Описание результата не может быть пустым");
        }

        int id;
        if (_results.Count == 0)
        {
            id = 1;
        }
        else
        {
            id = _results.Max(resultItem => resultItem.Id) + 1;
        }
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

    private static PriorityLevel? TryParseImportance(string searchQueryLower)
    {
        if (searchQueryLower == "1" || searchQueryLower == "low" || searchQueryLower == "низкий" ||
            searchQueryLower == "низкая")
        {
            return PriorityLevel.Low;
        }
        if (searchQueryLower == "2" || searchQueryLower == "medium" || searchQueryLower == "средний" ||
            searchQueryLower == "средняя")
        {
            return PriorityLevel.Medium;
        }
        if (searchQueryLower == "3" || searchQueryLower == "high" || searchQueryLower == "высокий" ||
            searchQueryLower == "высокая")
        {
            return PriorityLevel.High;
        }

        if (searchQueryLower.Contains("низк"))
        {
            return PriorityLevel.Low;
        }
        if (searchQueryLower.Contains("средн"))
        {
            return PriorityLevel.Medium;
        }
        if (searchQueryLower.Contains("высок"))
        {
            return PriorityLevel.High;
        }

        return null;
    }

    private static bool? TryParseStatus(string searchQueryLower)
    {
        if (searchQueryLower.Contains("выполн"))
        {
            return true;
        }
        if (searchQueryLower.Contains("готов"))
        {
            return true;
        }

        if (searchQueryLower.Contains("не выполн") || searchQueryLower.Contains("невыполн") ||
            searchQueryLower.Contains("не готов"))
        {
            return false;
        }

        return null;
    }
}

