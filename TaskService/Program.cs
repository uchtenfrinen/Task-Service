using System.Globalization;
using TaskService.Ai;
using TaskService.Models;
using TaskService.Services;
using TaskService.Storage;

namespace TaskService;

internal static class Program
{
    private static readonly HttpClient Http = new();
    private static bool ReadLastInputWasDash { get; set; }

    private static async Task Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var storage = new AppStorage();
        var app = new TaskAppService(storage);
        var ai = new AiChatClient(Http);

        while (true)
        {
            SafeClear();
            Console.WriteLine("### Task Service ###\n");
            Console.WriteLine("1. Задачи");
            Console.WriteLine("2. Диалоги (просмотр всех)");
            Console.WriteLine("3. Результаты");
            Console.WriteLine("4. Выход");
            Console.Write("\nВыберите действие: ");

            var choice = Console.ReadLine()?.Trim();
            try
            {
                switch (choice)
                {
                    case "1":
                        await TasksMenu(app, ai);
                        break;
                    case "2":
                        ShowDialogs(app.GetDialogs());
                        Pause();
                        break;
                    case "3":
                        ResultsMenu(app);
                        break;
                    case "4":
                        return;
                    default:
                        WriteError("Неверный выбор");
                        Pause();
                        break;
                }
            }
            catch (Exception ex)
            {
                WriteError(ex.Message);
                Pause();
            }
        }
    }

    private static async Task TasksMenu(TaskAppService app, AiChatClient ai)
    {
        while (true)
        {
            SafeClear();
            Console.WriteLine("### Задачи ###\n");
            Console.WriteLine("1. Показать все (с сортировкой)");
            Console.WriteLine("2. Поиск");
            Console.WriteLine("3. Добавить задачу");
            Console.WriteLine("4. Выбрать задачу по ID");
            Console.WriteLine("5. Назад");
            Console.Write("\nВыберите действие: ");

            var choice = Console.ReadLine()?.Trim();
            switch (choice)
            {
                case "1":
                    ListAndSelect(app, app.GetTasks().ToList(), allowSelect: true, out var selected1);
                    if (selected1 is not null)
                        await TaskActionsMenu(app, ai, selected1.Id);
                    break;
                case "2":
                    var filtered = SearchTasksMenu(app);
                    if (filtered is null) break;
                    ListAndSelect(app, filtered.ToList(), allowSelect: true, out var selected2);
                    if (selected2 is not null)
                        await TaskActionsMenu(app, ai, selected2.Id);
                    break;
                case "3":
                    AddTaskInteractive(app);
                    break;
                case "4":
                    var id = ReadInt("Введите ID: ");
                    await TaskActionsMenu(app, ai, id);
                    break;
                case "5":
                    return;
                default:
                    WriteError("Неверный выбор");
                    Pause();
                    break;
            }
        }
    }

    private static void AddTaskInteractive(TaskAppService app)
    {
        SafeClear();
        Console.WriteLine("|--- Добавление задачи ---|\n");

        var title = ReadRequired("Название: ");
        var category = ReadRequired("Категория: ");
        Console.Write("Описание (можно пусто): ");
        var desc = Console.ReadLine() ?? "";
        var importance = ReadImportance();
        var deadline = ReadOptionalDate("Дедлайн (dd.MM.yyyy) или Enter: ");

        var created = app.AddTask(title, category, desc, importance, deadline);
        Console.WriteLine($"\nДобавлено: [{created.Id}] {created.Title}");
        Pause();
    }

    private static List<TaskItem>? SearchTasksMenu(TaskAppService app)
    {
        while (true)
        {
            SafeClear();
            Console.WriteLine("|--- Поиск задач ---|\n");
            Console.WriteLine("Введите текст для поиска по всем полям (Enter = назад).");
            Console.Write("\nПоиск: ");
            var query = Console.ReadLine();
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                    return null;

                var list = app.SearchTasks(query).ToList();
                if (list.Count == 0)
                    throw new InvalidOperationException("Ничего не найдено");

                return list;
            }
            catch (Exception ex)
            {
                WriteError(ex.Message);
                Pause();
            }
        }
    }

    private static async Task TaskActionsMenu(TaskAppService app, AiChatClient ai, int taskId)
    {
        while (true)
        {
            SafeClear();
            var task = app.GetTaskById(taskId);
            ShowTask(task);
            Console.WriteLine("\nДействия:");
            Console.WriteLine("1. Отметить как выполненную");
            Console.WriteLine("2. Снять отметку выполнено");
            Console.WriteLine("3. Редактировать");
            Console.WriteLine("4. Удалить");
            Console.WriteLine("5. Чат с ИИ");
            Console.WriteLine("6. Назад");
            Console.Write("\nВыберите действие: ");

            var choice = Console.ReadLine()?.Trim();
            try
            {
                switch (choice)
                {
                    case "1":
                        CompleteTaskInteractive(app, task);
                        break;
                    case "2":
                        app.SetTaskCompleted(taskId, false);
                        Console.WriteLine("\nГотово");
                        Pause();
                        break;
                    case "3":
                        EditTaskInteractive(app, task);
                        break;
                    case "4":
                        if (ReadYesNo("Точно удалить? (y/n): "))
                        {
                            app.DeleteTask(taskId);
                            Console.WriteLine("\nУдалено");
                            Pause();
                            return;
                        }
                        break;
                    case "5":
                        await ChatMenu(app, ai, task);
                        break;
                    case "6":
                        return;
                    default:
                        WriteError("Неверный выбор");
                        Pause();
                        break;
                }
            }
            catch (Exception ex)
            {
                WriteError(ex.Message);
                Pause();
            }
        }
    }

    private static void CompleteTaskInteractive(TaskAppService app, TaskItem task)
    {
        SafeClear();
        Console.WriteLine("|--- Завершение задачи ---|\n");
        ShowTask(task);
        Console.WriteLine();

        if (task.IsCompleted)
        {
            Console.WriteLine("Задача уже отмечена как выполненная.");
            Pause();
            return;
        }

        var actualDescription = ReadRequired("Фактически выполненное (описание): ");
        var completedAt = ReadCompletionDate(
            "Дата завершения (dd.MM.yyyy, Enter — сегодня): ");

        app.AddResult(task.Id, task.Title, actualDescription, completedAt);
        app.SetTaskCompleted(task.Id, true);
        Console.WriteLine("\nРезультат сохранён, задача отмечена как выполненная.");
        Pause();
    }

    /// <summary>Возвращает дату в 00:00:00 локального времени; пустой ввод — сегодня.</summary>
    private static DateTime ReadCompletionDate(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var raw = Console.ReadLine()?.Trim() ?? "";
            if (raw.Length == 0)
                return DateTime.Today;

            if (DateOnly.TryParseExact(raw, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out var dateOnly))
                return dateOnly.ToDateTime(TimeOnly.MinValue);

            WriteError("Неверный формат. Пример: 10.05.2026");
        }
    }

    private static void EditTaskInteractive(TaskAppService app, TaskItem task)
    {
        SafeClear();
        Console.WriteLine("|--- Редактирование задачи ---|\n");
        ShowTask(task);

        Console.WriteLine("\nВведите новые значения (Enter = оставить как есть).");
        var title = ReadOptional($"Название [{task.Title}]: ") ?? task.Title;
        var category = ReadOptional($"Категория [{task.Category}]: ") ?? task.Category;
        Console.Write($"Описание [{(string.IsNullOrWhiteSpace(task.Description) ? "—" : task.Description)}]: ");
        var descInput = Console.ReadLine();
        var desc = descInput is null ? task.Description : descInput.Trim();

        var importance = ReadImportance($"Важность (1-низк,2-средн,3-высок) [{ToImportanceLabel(task.Importance)}]: ", allowEmpty: true)
                         ?? task.Importance;

        var deadlineInput = ReadOptionalDate($"Дедлайн (dd.MM.yyyy) [{(task.Deadline.HasValue ? task.Deadline.Value.ToString("dd.MM.yyyy") : "—")}], '-' убрать: ");
        var deadline = deadlineInput is null
            ? (ReadLastInputWasDash ? null : task.Deadline)
            : deadlineInput;

        app.UpdateTask(task.Id, title, category, desc, importance, deadline);
        Console.WriteLine("\nСохранено");
        Pause();
    }

    private static void ListAndSelect(TaskAppService app, List<TaskItem> tasks, bool allowSelect, out TaskItem? selected)
    {
        selected = null;
        if (tasks.Count == 0)
        {
            Console.WriteLine("\nНет задач");
            Pause();
            return;
        }

        var sorted = SortTasksInteractive(app, tasks).ToList();

        SafeClear();
        Console.WriteLine("|--- Список задач ---|\n");
        foreach (var t in sorted)
        {
            var status = t.IsCompleted ? "выполнено" : "не выполнено";
            Console.WriteLine($"[{t.Id}] {t.Title} | {t.Category} | важность: {ToImportanceLabel(t.Importance)} | {status} | добавлено: {t.AddedDate:dd.MM.yyyy} | дедлайн: {(t.Deadline.HasValue ? t.Deadline.Value.ToString("dd.MM.yyyy") : "—")}");
        }

        if (!allowSelect)
        {
            Pause();
            return;
        }

        Console.Write("\nВведите ID задачи для выбора или Enter чтобы вернуться: ");
        var raw = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(raw))
            return;

        if (!int.TryParse(raw, out var id))
        {
            WriteError("Неверный ID");
            Pause();
            return;
        }

        selected = sorted.FirstOrDefault(t => t.Id == id);
        if (selected is null)
        {
            WriteError("Задача не найдена в текущем списке");
            Pause();
        }
    }

    private static IEnumerable<TaskItem> SortTasksInteractive(TaskAppService app, IEnumerable<TaskItem> tasks)
    {
        SafeClear();
        Console.WriteLine("|--- Сортировка ---|\n");
        Console.WriteLine("1. По названию");
        Console.WriteLine("2. По категории");
        Console.WriteLine("3. По важности");
        Console.WriteLine("4. По статусу");
        Console.WriteLine("5. По дате добавления");
        Console.WriteLine("6. По дедлайну");
        Console.Write("\nВыберите поле (Enter = без сортировки): ");

        var fieldRaw = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(fieldRaw))
            return tasks.OrderBy(t => t.Id);

        if (!int.TryParse(fieldRaw, out var f) || f < 1 || f > 6)
            throw new ArgumentException("Неверное поле сортировки");

        var ascending = ReadYesNo("По возрастанию? (y/n): ");
        var field = (TaskSortField)f;
        return app.SortTasks(tasks.ToList(), field, ascending);
    }

    private static void ShowTask(TaskItem t)
    {
        Console.WriteLine($"[{t.Id}] {t.Title}");
        Console.WriteLine($"Категория: {t.Category}");
        Console.WriteLine($"Описание: {(string.IsNullOrWhiteSpace(t.Description) ? "—" : t.Description)}");
        Console.WriteLine($"Важность: {ToImportanceLabel(t.Importance)}");
        Console.WriteLine($"Дата добавления: {t.AddedDate:dd.MM.yyyy}");
        Console.WriteLine($"Дедлайн: {(t.Deadline.HasValue ? t.Deadline.Value.ToString("dd.MM.yyyy") : "—")}");
        Console.WriteLine($"Статус: {(t.IsCompleted ? "выполнено" : "не выполнено")}");
    }

    private static void ShowDialogs(IReadOnlyList<DialogItem> dialogs)
    {
        SafeClear();
        Console.WriteLine("### Диалоги ###\n");
        if (dialogs.Count == 0)
        {
            Console.WriteLine("Нет диалогов");
            return;
        }

        foreach (var d in dialogs.OrderBy(d => d.Id))
            Console.WriteLine($"[{d.Id}] {d.TaskTitle} | {d.Role} | {d.SentDate:dd.MM.yyyy}\n{d.Message}\n");
    }

    private static void ResultsMenu(TaskAppService app)
    {
        while (true)
        {
            var results = app.GetResults();
            SafeClear();
            Console.WriteLine("|--- Результаты ---|\n");
            if (results.Count == 0)
            {
                Console.WriteLine("Нет результатов");
                Pause();
                return;
            }

            foreach (var r in results.OrderBy(r => r.Id))
                Console.WriteLine($"[{r.Id}] {r.TaskTitle} | {r.CompletedAt:dd.MM.yyyy}\n{r.Description}\n");

            Console.Write("\nВведите ID результата для подробностей или Enter — назад: ");
            var raw = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(raw))
                return;

            if (!int.TryParse(raw.Trim(), out var id))
            {
                WriteError("Неверный ID");
                Pause();
                continue;
            }

            var result = app.GetResultById(id);
            if (result is null)
            {
                WriteError("Результат не найден");
                Pause();
                continue;
            }

            ShowResultDetails(app, result);
            Pause();
        }
    }

    private static void ShowResultDetails(TaskAppService app, ResultItem r)
    {
        SafeClear();
        Console.WriteLine("|--- Карточка результата ---|\n");

        var task = app.FindTaskForResult(r);

        var title = task?.Title ?? r.TaskTitle;
        var category = task?.Category ?? "— (задача не найдена)";
        var importance = task is not null ? ToImportanceLabel(task.Importance) : "— (задача не найдена)";
        var plannedDescription = task is not null
            ? (string.IsNullOrWhiteSpace(task.Description) ? "—" : task.Description)
            : "— (задача не найдена)";
        var startDate = task is not null ? task.AddedDate.ToString("dd.MM.yyyy") : "— (задача не найдена)";

        Console.WriteLine($"Название: {title}");
        Console.WriteLine($"Категория: {category}");
        Console.WriteLine($"Важность: {importance}");
        Console.WriteLine($"Описание планируемое: {plannedDescription}");
        Console.WriteLine($"Описание фактически выполненного: {r.Description}");
        Console.WriteLine($"Дата старта: {startDate}");
        Console.WriteLine($"Дата завершения: {r.CompletedAt:dd.MM.yyyy}");
        Console.WriteLine($"Выполнена ли в срок дедлайна: {FormatDeadlineCompliance(task, r.CompletedAt)}");
    }

    /// <summary>Сравнивает дату завершения с дедлайном по календарным дням.</summary>
    private static string FormatDeadlineCompliance(TaskItem? task, DateTime completedAt)
    {
        if (task is null)
            return "не удалось определить (задача не найдена)";

        if (!task.Deadline.HasValue)
            return "не был установлен дедлайн";

        var completedDay = DateOnly.FromDateTime(completedAt);
        return completedDay <= task.Deadline.Value ? "да" : "нет";
    }

    // ---- CHAT ----
    private static async Task ChatMenu(TaskAppService app, AiChatClient ai, TaskItem task)
    {
        SafeClear();
        Console.WriteLine($"|--- Чат с ИИ по задаче: {task.Title} ---|\n");

        if (!ai.IsConfigured)
        {
            WriteError("Чат не настроен. Нужно задать переменную окружения GROQ_API_KEY.");
            Console.WriteLine("Также можно задать GROQ_MODEL и GROQ_BASE_URL (опционально).");
            Pause();
            return;
        }

        var history = app.GetDialogsForTaskTitle(task.Title).ToList();
        if (history.Count > 0)
        {
            Console.WriteLine("История:\n");
            foreach (var h in history)
            {
                var who = h.Role.Trim().ToLowerInvariant() switch
                {
                    "user" => "Вы",
                    "assistant" => "ИИ",
                    _ => h.Role
                };

                Console.WriteLine($"{who}:\n{h.Message}\n");
            }
        }
        Console.WriteLine("|----------------------------------------------------------------------------------|");
        while (true)
        {
            Console.Write("\nВы: ");
            var (text, cancelled) = ReadLineOrEsc();
            if (cancelled)
                return;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            var userText = text.Trim();
            app.AddDialogMessage(task.Title, "user", userText, DateOnly.FromDateTime(DateTime.Now));

            history = app.GetDialogsForTaskTitle(task.Title).ToList();
            try
            {
                var answer = await ai.SendAsync(task.Title, history, userText, CancellationToken.None);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"ИИ:\n{answer}\n");
                Console.ForegroundColor = ConsoleColor.White;
                app.AddDialogMessage(task.Title, "assistant", answer, DateOnly.FromDateTime(DateTime.Now));
            }
            catch (Exception ex)
            {
                WriteError(ex.Message);
            }
        }
    }

    private static (string text, bool cancelled) ReadLineOrEsc()
    {
        var sb = new System.Text.StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            switch (key.Key)
            {
                case ConsoleKey.Escape:
                    Console.WriteLine();
                    return ("", true);

                case ConsoleKey.Enter:
                    Console.WriteLine();
                    return (sb.ToString(), false);

                case ConsoleKey.Backspace:
                    if (sb.Length > 0)
                    {
                        sb.Length--;
                        if (Console.CursorLeft > 0)
                        {
                            Console.CursorLeft--;
                            Console.Write(' ');
                            Console.CursorLeft--;
                        }
                    }
                    break;

                default:
                    if (key.KeyChar != '\0')
                    {
                        sb.Append(key.KeyChar);
                        Console.Write(key.KeyChar);
                    }
                    break;
            }
        }
    }

    private static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var s = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(s))
                return s.Trim();
            WriteError("Пустой ввод");
        }
    }

    private static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        var s = Console.ReadLine();
        if (s is null) return null;
        s = s.Trim();
        return s.Length == 0 ? null : s;
    }

    private static int ReadInt(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var raw = Console.ReadLine();
            if (int.TryParse(raw, out var v))
                return v;
            WriteError("Неверный формат числа");
        }
    }

    private static bool ReadYesNo(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var s = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
            if (s is "y" or "yes" or "д" or "да") return true;
            if (s is "n" or "no" or "н" or "нет") return false;
            WriteError("Введите y/n");
        }
    }

    private static PriorityLevel ReadImportance() =>
        ReadImportance("Важность (1-низк,2-средн,3-высок): ", allowEmpty: false)!.Value;

    private static PriorityLevel? ReadImportance(string prompt, bool allowEmpty)
    {
        while (true)
        {
            Console.Write(prompt);
            var raw = (Console.ReadLine() ?? "").Trim();
            if (allowEmpty && raw.Length == 0) return null;

            if (!int.TryParse(raw, out var v))
            {
                WriteError("Неверный формат");
                continue;
            }

            return v switch
            {
                1 => PriorityLevel.Low,
                2 => PriorityLevel.Medium,
                3 => PriorityLevel.High,
                _ => throw new ArgumentException("Введите 1-3")
            };
        }
    }

    private static DateOnly ReadDate(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var raw = (Console.ReadLine() ?? "").Trim();
            if (DateOnly.TryParseExact(raw, "dd.MM.yyyy", out var d))
                return d;
            WriteError("Неверный формат даты. Пример: 13.04.2026");
        }
    }

    private static DateOnly? ReadOptionalDate(string prompt)
    {
        ReadLastInputWasDash = false;
        while (true)
        {
            Console.Write(prompt);
            var raw = (Console.ReadLine() ?? "").Trim();
            if (raw.Length == 0) return null;
            if (raw == "-")
            {
                ReadLastInputWasDash = true;
                return null;
            }
            if (DateOnly.TryParseExact(raw, "dd.MM.yyyy", out var d))
                return d;
            WriteError("Неверный формат даты. Пример: 13.04.2026");
        }
    }

    private static string ToImportanceLabel(PriorityLevel lvl) => lvl switch
    {
        PriorityLevel.High => "высокая",
        PriorityLevel.Medium => "средняя",
        _ => "низкая"
    };

    private static void WriteError(string message)
    {
        var old = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\nОшибка: {message}\n");
        Console.ForegroundColor = old;
    }

    private static void Pause()
    {
        Console.WriteLine("\nНажмите любую клавишу для продолжения...");
        Console.ReadKey(true);
    }

    private static void SafeClear()
    {
        Console.Clear();
    }
}