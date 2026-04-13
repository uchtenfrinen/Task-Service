namespace TaskService;

internal static class Program
{
    private static readonly HttpClient Http = new();

    private static async Task Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var storage = new AppStorage(AppContext.BaseDirectory);
        var app = new TaskAppService(storage);
        var ai = new AiChatClient(Http);

        while (true)
        {
            SafeClear();
            Console.WriteLine("### Task Service ###\n");
            Console.WriteLine("1. Задачи");
            Console.WriteLine("2. Диалоги (просмотр всех)");
            Console.WriteLine("3. Результаты (просмотр всех)");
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
                        ShowResults(app.GetResults());
                        Pause();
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
            Console.WriteLine("2. Поиск/фильтрация");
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
        Console.WriteLine("### Добавление задачи ###\n");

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
            Console.WriteLine("### Поиск/фильтрация задач ###\n");
            Console.WriteLine("1. По названию");
            Console.WriteLine("2. По категории");
            Console.WriteLine("3. По важности");
            Console.WriteLine("4. По статусу");
            Console.WriteLine("5. По дате (добавления/дедлайн)");
            Console.WriteLine("6. Назад");
            Console.Write("\nВыберите действие: ");

            var choice = Console.ReadLine()?.Trim();
            try
            {
                IEnumerable<TaskItem> res = choice switch
                {
                    "1" => app.SearchTasksByTitle(ReadRequired("Введите часть названия: ")),
                    "2" => SearchByCategory(app),
                    "3" => app.SearchTasksByImportance(ReadImportance()),
                    "4" => app.SearchTasksByStatus(ReadYesNo("Показать выполненные? (y/n): ")),
                    "5" => SearchByDate(app),
                    "6" => null!,
                    _ => throw new ArgumentException("Неверный выбор")
                };

                if (choice == "6") return null;

                var list = res.ToList();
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

    private static IEnumerable<TaskItem> SearchByCategory(TaskAppService app)
    {
        var categories = app.GetAllCategories();
        if (categories.Count == 0)
            throw new InvalidOperationException("Категории отсутствуют");

        Console.WriteLine("\nКатегории:");
        for (var i = 0; i < categories.Count; i++)
            Console.WriteLine($"{i + 1}. {categories[i]}");

        var idx = ReadInt("Выберите номер категории: ");
        if (idx < 1 || idx > categories.Count)
            throw new ArgumentException("Неверный номер");

        return app.SearchTasksByCategory(categories[idx - 1]);
    }

    private static IEnumerable<TaskItem> SearchByDate(TaskAppService app)
    {
        Console.WriteLine("\n1. Дата добавления");
        Console.WriteLine("2. Дедлайн");
        var which = ReadInt("Выберите поле даты: ");
        var field = which == 2 ? TaskDateField.Deadline : TaskDateField.AddedDate;
        var date = ReadDate("Введите дату (dd.MM.yyyy): ");
        return app.SearchTasksByDate(field, date);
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
                        app.SetTaskCompleted(taskId, true);
                        Console.WriteLine("\nГотово");
                        Pause();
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

    private static void EditTaskInteractive(TaskAppService app, TaskItem task)
    {
        SafeClear();
        Console.WriteLine("### Редактирование задачи ###\n");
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

    // ---- LIST/SHOW ----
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
        Console.WriteLine("### Список задач ###\n");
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
        Console.WriteLine("### Сортировка ###\n");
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
        return app.SortTasks(tasks, field, ascending);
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

    private static void ShowResults(IReadOnlyList<ResultItem> results)
    {
        SafeClear();
        Console.WriteLine("### Результаты ###\n");
        if (results.Count == 0)
        {
            Console.WriteLine("Нет результатов");
            return;
        }

        foreach (var r in results.OrderBy(r => r.Id))
            Console.WriteLine($"[{r.Id}] {r.TaskTitle} | {r.CompletedDate:dd.MM.yyyy}\n{r.Description}\n");
    }

    // ---- CHAT ----
    private static async Task ChatMenu(TaskAppService app, AiChatClient ai, TaskItem task)
    {
        SafeClear();
        Console.WriteLine($"### Чат с ИИ по задаче: {task.Title} ###\n");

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

        Console.WriteLine("Введите сообщение (Esc = выход, Enter = отправить).");

        while (true)
        {
            Console.Write("\nСообщение: ");
            var (text, cancelled) = ReadLineOrEsc();
            if (cancelled)
                return;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            var userText = text.Trim();
            app.AddDialogMessage(task.Title, "user", userText, DateOnly.FromDateTime(DateTime.Now));
            Console.WriteLine($"\nВы:\n{userText}\n");

            history = app.GetDialogsForTaskTitle(task.Title).ToList();
            try
            {
                var answer = await ai.SendAsync(task.Title, history, userText, CancellationToken.None);
                Console.WriteLine($"ИИ:\n{answer}\n");
                app.AddDialogMessage(task.Title, "assistant", answer, DateOnly.FromDateTime(DateTime.Now));
            }
            catch (Exception ex)
            {
                WriteError(ex.Message);
            }
        }
    }

    // ---- INPUT HELPERS ----
    private static bool ReadLastInputWasDash { get; set; }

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
        try
        {
            Console.Clear();
        }
        catch (IOException)
        {
            // Например, при запуске без реальной консоли (CI/IDE runner).
        }
    }
}