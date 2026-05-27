using System.Text.RegularExpressions;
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
            Console.WriteLine("2. Диалоги");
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
            catch (Exception exception)
            {
                WriteError(exception.Message);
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
            Console.WriteLine("1. Показать все");
            Console.WriteLine("2. Поиск");
            Console.WriteLine("3. Добавить задачу");
            Console.WriteLine("4. Назад");
            Console.Write("\nВыберите действие: ");

            var choice = Console.ReadLine()?.Trim();
            switch (choice)
            {
                case "1":
                    ListAndSelect(app, app.GetTasks(), out var selected1);
                    if (selected1 != null)
                    {
                        await TaskActionsMenu(app, ai, selected1.Id);
                    }
                    break;
                case "2":
                    var filtered = SearchTasksMenu(app);
                    if (filtered == null)
                    {
                        break;
                    }
                    ListAndSelect(app, filtered, out var selected2);
                    if (selected2 != null)
                    {
                        await TaskActionsMenu(app, ai, selected2.Id);
                    }
                    break;
                case "3":
                    AddTaskInteractive(app);
                    break;
                case "4":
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

        Console.Write("Название: ");
        string title = ReadRequired();
        Console.Write("Категория: ");
        string category = ReadRequired();
        Console.Write("Описание (можно пусто): ");
        string? descriptionLine = Console.ReadLine();
        string description;
        if (descriptionLine == null)
        {
            description = "";
        }
        else
        {
            description = descriptionLine;
        }
        Console.Write("Важность (1-низкая, 2-средняя, 3-высокая): ");
        PriorityLevel importance = ReadImportance();

        Console.Write("Дедлайн (dd.MM.yyyy) или Enter: ");
        DateOnly? deadline = ReadOptionalDate();

        TaskItem created = app.AddTask(title, category, description, importance, deadline);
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
                {
                    return null;
                }

                var list = app.SearchTasks(query);
                if (list.Count == 0)
                {
                    throw new InvalidOperationException("Ничего не найдено");
                }

                return list;
            }
            catch (Exception exception)
            {
                WriteError(exception.Message);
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
                        Console.WriteLine("|--- Завершение задачи ---|\n");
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
                        Console.Write("Точно удалить? (y/n): ");
                        if (ReadYesNo())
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
            catch (Exception exception)
            {
                WriteError(exception.Message);
                Pause();
            }
        }
    }

    private static void CompleteTaskInteractive(TaskAppService app, TaskItem task)
    {
        SafeClear();
        ShowTask(task);
        Console.WriteLine();

        if (task.IsCompleted)
        {
            Console.WriteLine("Задача уже отмечена как выполненная.");
            Pause();
            return;
        }

        Console.Write("Описание фактически выполненного: ");
        string actualDescription = ReadRequired();
        Console.Write("Дата завершения (dd.MM.yyyy, Enter — сегодня): ");
        DateTime completedAt = ReadCompletionDate();

        app.AddResult(task.Id, task.Title, actualDescription, completedAt);
        app.SetTaskCompleted(task.Id, true);
        Console.WriteLine("\nРезультат сохранён, задача отмечена как выполненная.");
        Pause();
    }

    private static DateTime ReadCompletionDate()
    {
        while (true)
        {
            string? completionDateLine = Console.ReadLine();
            string inputLine;
            if (completionDateLine == null)
            {
                inputLine = "";
            }
            else
            {
                inputLine = completionDateLine.Trim();
            }

            if (inputLine.Length == 0)
            {
                return DateTime.Today;
            }

            if (TryParseDateByRegex(inputLine, out DateOnly completionDate))
            {
                return completionDate.ToDateTime(TimeOnly.MinValue);
            }

            WriteError("Неверный формат даты. Пример: 10.05.2026");
        }
    }

    private static void EditTaskInteractive(TaskAppService app, TaskItem task)
    {
        SafeClear();
        Console.WriteLine("|--- Редактирование задачи ---|\n");
        ShowTask(task);

        Console.WriteLine("\nВведите новые значения (Enter = оставить как есть).");

        Console.Write($"Название [{task.Title}]: ");
        string? titleInput = ReadOptional();
        string title;
        if (titleInput == null)
        {
            title = task.Title;
        }
        else
        {
            title = titleInput;
        }

        Console.Write($"Категория [{task.Category}]: ");
        string? categoryInput = ReadOptional();
        string category;
        if (categoryInput == null)
        {
            category = task.Category;
        }
        else
        {
            category = categoryInput;
        }

        string currentDescription;
        if (string.IsNullOrWhiteSpace(task.Description))
        {
            currentDescription = "—";
        }
        else
        {
            currentDescription = task.Description;
        }
        Console.Write($"Описание [{currentDescription}]: ");
        string? descriptionInput = Console.ReadLine();
        string description;
        if (descriptionInput == null)
        {
            description = task.Description;
        }
        else
        {
            description = descriptionInput.Trim();
        }

        Console.Write($"Важность (1-низкая, 2-средняя, 3-высокая) [{ToImportanceLabel(task.Importance)}]: ");
        PriorityLevel? importanceInput = ReadImportance(allowEmpty: true);
        PriorityLevel importance;
        if (importanceInput == null)
        {
            importance = task.Importance;
        }
        else
        {
            importance = importanceInput.Value;
        }

        string currentDeadline;
        if (task.Deadline.HasValue)
        {
            currentDeadline = task.Deadline.Value.ToString("dd.MM.yyyy");
        }
        else
        {
            currentDeadline = "—";
        }
        Console.WriteLine($"Дедлайн (dd.MM.yyyy) [{currentDeadline}], '-' убрать: ");
        DateOnly? deadlineInput = ReadOptionalDate();
        DateOnly? deadline;
        if (deadlineInput == null)
        {
            if (ReadLastInputWasDash)
            {
                deadline = null;
            }
            else
            {
                deadline = task.Deadline;
            }
        }
        else
        {
            deadline = deadlineInput;
        }

        app.UpdateTask(task.Id, title, category, description, importance, deadline);
        Console.WriteLine("\nСохранено");
        Pause();
    }

    private static void ListAndSelect(TaskAppService app, List<TaskItem> tasks, out TaskItem? selected)
    {
        selected = null;
        if (tasks.Count == 0)
        {
            Console.WriteLine("\nНет задач");
            Pause();
            return;
        }

        List<TaskItem> sortedTasks = SortTasksInteractive(app, tasks);

        SafeClear();
        Console.WriteLine("|--- Список задач ---|\n");
        Console.WriteLine("#------#---------------------#---------------------#------------#------------------#--------------#-------------#");
        Console.WriteLine("#  ID  #       TITLE         #       CATEGORY      #    IMP.    #      STATUS      #  ADDED DATE  #   DEADLNE   #");
        Console.WriteLine("#------#---------------------#---------------------#------------#------------------#--------------#-------------#");
        foreach (TaskItem task in sortedTasks)
        {
            string statusText;
            if (task.IsCompleted)
            {
                statusText = "выполнено";
            }
            else
            {
                statusText = "не выполнено";
            }

            string deadlineText;
            if (task.Deadline.HasValue)
            {
                deadlineText = task.Deadline.Value.ToString("dd.MM.yyyy");
            }
            else
            {
                deadlineText = "—";
            }

            var added = task.AddedDate.ToString("dd.MM.yyyy");
            List<string> titleLines = SplitTextByWidth(task.Title, 19);
            for (int titleLineIndex = 0; titleLineIndex < titleLines.Count; titleLineIndex++)
            {
                string titleLine = titleLines[titleLineIndex];
                if (titleLineIndex == 0)
                {
                    Console.WriteLine($"# {task.Id,4} # {titleLine,-19} # {task.Category,-19} # {ToImportanceLabel(task.Importance),-10} # {statusText,-16} # {added,-12} # {deadlineText,-11} #");
                }
                else
                {
                    Console.WriteLine($"# {"",4} # {titleLine,-19} # {"",-19} # {"",-10} # {"",-16} # {"",-12} # {"",-11} #");
                }

                if (titleLineIndex == titleLines.Count - 1)
                {
                    Console.WriteLine("#------#---------------------#---------------------#------------#------------------#--------------#-------------#");
                }
            }
        }

        Console.Write("\nВведите ID задачи для выбора или Enter чтобы вернуться: ");
        string? taskIdInput = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(taskIdInput))
        {
            return;
        }

        if (!int.TryParse(taskIdInput, out int taskId))
        {
            WriteError("Неверный ID");
            Pause();
            return;
        }

        selected = sortedTasks.FirstOrDefault(task => task.Id == taskId);
        if (selected == null)
        {
            WriteError("Задача не найдена в текущем списке");
            Pause();
        }
    }

    private static List<string> SplitTextByWidth(string text, int width)
    {
        List<string> lines = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            lines.Add(string.Empty);
            return lines;
        }

        int index = 0;
        while (index < text.Length)
        {
            int remainingLength = text.Length - index;
            int currentLength = Math.Min(width, remainingLength);
            lines.Add(text.Substring(index, currentLength));
            index = index + currentLength;
        }

        return lines;
    }

    private static List<TaskItem> SortTasksInteractive(TaskAppService app, List<TaskItem> tasks)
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

        string? sortFieldLine = Console.ReadLine();
        string? sortFieldInput;
        if (sortFieldLine == null)
        {
            sortFieldInput = null;
        }
        else
        {
            sortFieldInput = sortFieldLine.Trim();
        }
        if (string.IsNullOrWhiteSpace(sortFieldInput))
        {
            List<TaskItem> tasksSortedById = new List<TaskItem>(tasks);
            tasksSortedById.Sort((left, right) => left.Id.CompareTo(right.Id));
            return tasksSortedById;
        }

        if (!int.TryParse(sortFieldInput, out int sortFieldNumber))
        {
            throw new ArgumentException("Неверное поле сортировки");
        }
        if (sortFieldNumber < 1 || sortFieldNumber > 6)
        {
            throw new ArgumentException("Неверное поле сортировки");
        }

        Console.Write("По возрастанию? (y/n): ");
        bool ascending = ReadYesNo();
        TaskSortField sortField = (TaskSortField)sortFieldNumber;
        return app.SortTasks(tasks, sortField, ascending);
    }

    private static void ShowTask(TaskItem task)
    {
        string descriptionText;
        if (string.IsNullOrWhiteSpace(task.Description))
        {
            descriptionText = "—";
        }
        else
        {
            descriptionText = task.Description;
        }

        string deadlineText;
        if (task.Deadline.HasValue)
        {
            deadlineText = task.Deadline.Value.ToString("dd.MM.yyyy");
        }
        else
        {
            deadlineText = "—";
        }

        string statusText;
        if (task.IsCompleted)
        {
            statusText = "выполнено";
        }
        else
        {
            statusText = "не выполнено";
        }

        Console.WriteLine($"[{task.Id}] {task.Title}");
        Console.WriteLine($"Категория: {task.Category}");
        Console.WriteLine($"Описание: {descriptionText}");
        Console.WriteLine($"Важность: {ToImportanceLabel(task.Importance)}");
        Console.WriteLine($"Дата добавления: {task.AddedDate:dd.MM.yyyy}");
        Console.WriteLine($"Дедлайн: {deadlineText}");
        Console.WriteLine($"Статус: {statusText}");
    }

    private static void ShowDialogs(List<DialogItem> dialogs)
    {
        SafeClear();
        Console.WriteLine("### Диалоги ###\n");
        if (dialogs.Count == 0)
        {
            Console.WriteLine("Нет диалогов");
            return;
        }

        foreach (DialogItem dialog in dialogs.OrderBy(dialog => dialog.Id))
        {
            Console.WriteLine(
                $"[{dialog.Id}] {dialog.TaskTitle} | {dialog.Role} | {dialog.SentDate:dd.MM.yyyy}\n{dialog.Message}\n");
        }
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

            foreach (ResultItem resultItem in results.OrderBy(item => item.Id))
            {
                Console.WriteLine(
                    $"[{resultItem.Id}] {resultItem.TaskTitle} | {resultItem.CompletedAt:dd.MM.yyyy}\n{resultItem.Description}\n");
            }

            Console.Write("\nВведите ID результата для подробностей или Enter — назад: ");
            string? resultIdInput = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(resultIdInput))
            {
                return;
            }

            if (!int.TryParse(resultIdInput.Trim(), out int resultId))
            {
                WriteError("Неверный ID");
                Pause();
                continue;
            }

            ResultItem? result = app.GetResultById(resultId);
            if (result == null)
            {
                WriteError("Результат не найден");
                Pause();
                continue;
            }

            ShowResultDetails(app, result);
            Pause();
        }
    }

    private static void ShowResultDetails(TaskAppService app, ResultItem result)
    {
        SafeClear();
        Console.WriteLine("|--- Результат выполненной задачи ---|\n");

        TaskItem? relatedTask = app.FindTaskForResult(result);

        string title;
        string category;
        string importanceText;
        string plannedDescription;
        string startDate;

        if (relatedTask == null)
        {
            title = result.TaskTitle;
            category = "— (задача не найдена)";
            importanceText = "— (задача не найдена)";
            plannedDescription = "— (задача не найдена)";
            startDate = "— (задача не найдена)";
        }
        else
        {
            title = relatedTask.Title;
            category = relatedTask.Category;
            importanceText = ToImportanceLabel(relatedTask.Importance);
            if (string.IsNullOrWhiteSpace(relatedTask.Description))
            {
                plannedDescription = "—";
            }
            else
            {
                plannedDescription = relatedTask.Description;
            }
            startDate = relatedTask.AddedDate.ToString("dd.MM.yyyy");
        }

        Console.WriteLine($"Название: {title}");
        Console.WriteLine($"Категория: {category}");
        Console.WriteLine($"Важность: {importanceText}");
        Console.WriteLine($"Описание планируемое: {plannedDescription}");
        Console.WriteLine($"Описание фактически выполненного: {result.Description}");
        Console.WriteLine($"Дата старта: {startDate}");
        Console.WriteLine($"Дата завершения: {result.CompletedAt:dd.MM.yyyy}");
        Console.WriteLine($"Выполнена ли в срок дедлайна: {FormatDeadlineCompliance(relatedTask, result.CompletedAt)}");
    }

    /// <summary>Сравнивает дату завершения с дедлайном по календарным дням.</summary>
    private static string FormatDeadlineCompliance(TaskItem? task, DateTime completedAt)
    {
        if (task == null)
        {
            return "не удалось определить (задача не найдена)";
        }

        if (!task.Deadline.HasValue)
        {
            return "не был установлен дедлайн";
        }

        DateOnly completionDay = DateOnly.FromDateTime(completedAt);
        if (completionDay <= task.Deadline.Value)
        {
            return "да";
        }
        return "нет";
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

        List<DialogItem> dialogHistory = app.GetDialogsForTaskTitle(task.Title);
        if (dialogHistory.Count > 0)
        {
            Console.WriteLine("История:\n");
            foreach (DialogItem dialogMessage in dialogHistory)
            {
                string roleLower = dialogMessage.Role.Trim().ToLower();
                string speakerName;
                if (roleLower == "user")
                {
                    speakerName = "Вы";
                }
                else if (roleLower == "assistant")
                {
                    speakerName = "ИИ";
                }
                else
                {
                    speakerName = dialogMessage.Role;
                }

                Console.WriteLine($"{speakerName}:\n{dialogMessage.Message}\n");
            }
        }
        Console.WriteLine("|----------------------------------------------------------------------------------|");
        while (true)
        {
            Console.Write("\nВы: ");
            (string inputText, bool cancelled) = ReadLineOrEsc();
            if (cancelled)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(inputText))
            {
                continue;
            }

            string userMessage = inputText.Trim();
            app.AddDialogMessage(task.Title, "user", userMessage, DateOnly.FromDateTime(DateTime.Now));

            dialogHistory = app.GetDialogsForTaskTitle(task.Title);
            try
            {
                string assistantAnswer = await ai.SendAsync(
                    task.Title, dialogHistory, userMessage, CancellationToken.None);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"ИИ:\n{assistantAnswer}\n");
                Console.ForegroundColor = ConsoleColor.White;
                app.AddDialogMessage(task.Title, "assistant", assistantAnswer, DateOnly.FromDateTime(DateTime.Now));
            }
            catch (Exception exception)
            {
                WriteError(exception.Message);
            }
        }
    }

    private static (string text, bool cancelled) ReadLineOrEsc()
    {
        var inputBuilder = new System.Text.StringBuilder();

        while (true)
        {
            ConsoleKeyInfo keyInfo = Console.ReadKey(intercept: true);
            switch (keyInfo.Key)
            {
                case ConsoleKey.Escape:
                    Console.WriteLine();
                    return ("", true);

                case ConsoleKey.Enter:
                    Console.WriteLine();
                    return (inputBuilder.ToString(), false);

                case ConsoleKey.Backspace:
                    if (inputBuilder.Length > 0)
                    {
                        inputBuilder.Length--;
                        if (Console.CursorLeft > 0)
                        {
                            Console.CursorLeft--;
                            Console.Write(' ');
                            Console.CursorLeft--;
                        }
                    }
                    break;

                default:
                    if (keyInfo.KeyChar != '\0')
                    {
                        inputBuilder.Append(keyInfo.KeyChar);
                        Console.Write(keyInfo.KeyChar);
                    }
                    break;
            }
        }
    }

    private static string ReadRequired()
    {
        while (true)
        {
            string? inputLine = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(inputLine))
            {
                return inputLine.Trim();
            }
            WriteError("Пустой ввод");
        }
    }

    private static string? ReadOptional()
    {
        string? inputLine = Console.ReadLine();
        if (inputLine == null)
        {
            return null;
        }
        inputLine = inputLine.Trim();
        if (inputLine.Length == 0)
        {
            return null;
        }
        return inputLine;
    }

    private static bool ReadYesNo()
    {
        while (true)
        {
            string? answerLine = Console.ReadLine();
            string answer;
            if (answerLine == null)
            {
                answer = "";
            }
            else
            {
                answer = answerLine.Trim().ToLower();
            }

            if (answer == "y" || answer == "yes" || answer == "д" || answer == "да")
            {
                return true;
            }
            if (answer == "n" || answer == "no" || answer == "н" || answer == "нет")
            {
                return false;
            }
            WriteError("Введите y/n");
        }
    }

    private static PriorityLevel ReadImportance()
    {
        PriorityLevel? importance = ReadImportance(allowEmpty: false);
        return importance!.Value;
    }

    private static PriorityLevel? ReadImportance(bool allowEmpty)
    {
        while (true)
        {
            string? importanceLine = Console.ReadLine();
            string inputLine;
            if (importanceLine == null)
            {
                inputLine = "";
            }
            else
            {
                inputLine = importanceLine.Trim();
            }

            if (allowEmpty && inputLine.Length == 0)
            {
                return null;
            }

            if (TryParseImportanceByRegex(inputLine, out PriorityLevel importance))
            {
                return importance;
            }

            WriteError("Неверный формат важности. Введите 1, 2 или 3");
        }
    }

    private static DateOnly? ReadOptionalDate()
    {
        ReadLastInputWasDash = false;
        while (true)
        {
            string? dateLine = Console.ReadLine();
            string inputLine;
            if (dateLine == null)
            {
                inputLine = "";
            }
            else
            {
                inputLine = dateLine.Trim();
            }

            if (inputLine.Length == 0)
            {
                return null;
            }
            if (inputLine == "-")
            {
                ReadLastInputWasDash = true;
                return null;
            }
            if (TryParseDateByRegex(inputLine, out DateOnly date))
            {
                return date;
            }
            WriteError("Неверный формат даты. Пример: 13.04.2026");
        }
    }

    private static bool TryParseDateByRegex(string inputLine, out DateOnly date)
    {
        date = default;

        // dd.MM.yyyy (день 01–31, месяц 01–12, год 1900–2099)
        string datePattern = @"^(0[1-9]|[12][0-9]|3[01])\.(0[1-9]|1[0-2])\.(19|20)\d{2}$";
        if (!Regex.IsMatch(inputLine, datePattern))
        {
            return false;
        }

        return DateOnly.TryParseExact(inputLine, "dd.MM.yyyy", out date);
    }

    private static bool TryParseImportanceByRegex(string inputLine, out PriorityLevel importance)
    {
        switch (inputLine)
        {
            case "1":
                importance = PriorityLevel.Low;
                return true;
            case "2":
                importance = PriorityLevel.Medium;
                return true;
            case "3":
                importance = PriorityLevel.High;
                return true;
            default:
                importance = PriorityLevel.Medium;
                return false;
        }
    }

    private static string ToImportanceLabel(PriorityLevel importanceLevel)
    {
        if (importanceLevel == PriorityLevel.High)
        {
            return "высокая";
        }
        if (importanceLevel == PriorityLevel.Medium)
        {
            return "средняя";
        }
        return "низкая";
    }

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