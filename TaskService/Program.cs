using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace TaskService
{
    class Program
    {
        static void Main(string[] args)
        {
            var storage = new FileStorageService();
            var service = new TaskService(storage);

            while (true)
            {
                Console.Clear();
                Console.WriteLine("### Task Service ###\n");
                Console.WriteLine("1. Добавить задачу");
                Console.WriteLine("2. Показать все задачи");
                Console.WriteLine("3. Отметить задачу как выполненную");
                Console.WriteLine("4. Удалить задачу");
                Console.WriteLine("5. Фильтровать задачи");
                Console.WriteLine("6. Выход");
                Console.Write("\nВыберите действие: ");

                var choice = Console.ReadLine();
                Console.Clear();

                try
                {
                    switch (choice)
                    {
                        case "1":
                            AddTaskInteractive(service);
                            break;
                        case "2":
                            ShowTasks(service.GetTasks());
                            Pause();
                            break;
                        case "3":
                            MarkTaskDone(service);
                            break;
                        case "4":
                            DeleteTask(service);
                            break;
                        case "5":
                            FilterTasks(service);
                            break;
                        case "6":
                            return;
                        default:
                            Console.WriteLine("Неверный выбор. \nНажмите любую клавишу...");
                            Pause();
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\nОшибка: {ex.Message}");
                    Pause();
                }
            }
        }

        static void AddTaskInteractive(TaskService service)
        {
            Console.WriteLine("Добавление новой задачи\n");

            Console.Write("Название задачи: ");
            string title = Console.ReadLine();

            Console.Write("Описание (можно оставить пустым): ");
            string desc = Console.ReadLine();

            Console.Write("Категория (например: Работа, Личное): ");
            string category = Console.ReadLine();

            Console.WriteLine("Приоритет:");
            Console.WriteLine("1 - Низкий");
            Console.WriteLine("2 - Средний");
            Console.WriteLine("3 - Высокий");
            Console.Write("Выберите (1-3): ");
            PriorityLevel priority = PriorityLevel.Medium;
            if (int.TryParse(Console.ReadLine(), out int p))
            {
                priority = p switch
                {
                    1 => PriorityLevel.Low,
                    2 => PriorityLevel.Medium,
                    3 => PriorityLevel.High
                };
            }

            service.AddTask(title, desc, category, priority);
            Console.WriteLine("\nЗадача успешно добавлена");
            Pause();
        }

        static void MarkTaskDone(TaskService service)
        {
            var tasks = service.GetTasks(completed: false);
            if (!tasks.Any())
            {
                Console.WriteLine("Нет невыполненных задач");
                Pause();
                return;
            }

            ShowTasks(tasks);
            Console.Write("\nВведите ID задачи для отметки как выполненной: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                service.MarkAsCompleted(id);
                Console.WriteLine("Задача отмечена как выполненная");
            }
            else
            {
                Console.WriteLine("Неверный ID");
            }
            Pause();
        }

        static void DeleteTask(TaskService service)
        {
            var tasks = service.GetTasks();
            if (!tasks.Any())
            {
                Console.WriteLine("Нет задач для удаления");
                Pause();
                return;
            }

            ShowTasks(tasks);
            Console.Write("\nВведите ID задачи для удаления: ");
            if (int.TryParse(Console.ReadLine(), out int id))
            {
                service.DeleteTask(id);
                Console.WriteLine("Задача удалена");
            }
            else
            {
                Console.WriteLine("Неверный ID");
            }
            Pause();
        }

        static void FilterTasks(TaskService service)
        {
            Console.WriteLine("Фильтрация задач\n");

            Console.WriteLine("1. По статусу (выполнено / не выполнено)");
            Console.WriteLine("2. По категории");
            Console.WriteLine("3. По приоритету");
            Console.Write("Выберите тип фильтрации: ");
            Console.WriteLine();

            var filterChoice = Console.ReadLine();
            List<TaskItem> filtered = new();

            switch (filterChoice)
            {
                case "1":
                    Console.Write("Показать выполненные? (y/n): ");
                    bool completed = Console.ReadLine()?.Trim().ToLower() == "y";
                    filtered = service.GetTasks(completed: completed);
                    break;

                case "2":
                    var categories = service.GetAllCategories();
                    if (!categories.Any())
                    {
                        Console.WriteLine("Нет категорий");
                        Pause();
                        return;
                    }
                    Console.WriteLine("Доступные категории:");
                    for (int i = 0; i < categories.Count; i++)
                    {
                        Console.WriteLine($"{i + 1}. {categories[i]}");
                    }
                    Console.Write("Выберите номер категории: ");
                    if (int.TryParse(Console.ReadLine(), out int catIndex) && catIndex > 0 && catIndex <= categories.Count)
                    {
                        filtered = service.GetTasks(category: categories[catIndex - 1]);
                    }
                    else
                    {
                        Console.WriteLine("Неверный выбор");
                        Pause();
                        return;
                    }
                    break;

                case "3":
                    Console.WriteLine("1 - Низкий");
                    Console.WriteLine("2 - Средний");
                    Console.WriteLine("3 - Высокий");
                    Console.Write("Выберите приоритет: ");
                    if (int.TryParse(Console.ReadLine(), out int pri))
                    {
                        var priority = pri switch
                        {
                            1 => PriorityLevel.Low,
                            3 => PriorityLevel.High,
                            _ => PriorityLevel.Medium
                        };
                        filtered = service.GetTasks(priority: priority);
                    }
                    else
                    {
                        Console.WriteLine("Неверный ввод");
                        Pause();
                        return;
                    }
                    break;

                default:
                    Console.WriteLine("Фильтрация отменена");
                    Pause();
                    return;
            }

            Console.Clear();
            Console.WriteLine("Результаты фильтрации:\n");
            ShowTasks(filtered);
            Pause();
        }

        static void ShowTasks(List<TaskItem> tasks)
        {
            if (!tasks.Any())
            {
                Console.WriteLine("Нет задач");
                return;
            }

            foreach (var task in tasks.OrderBy(t => t.IsCompleted).ThenByDescending(t => t.Priority))
            {
                string status = task.IsCompleted ? "*выполнено*" : "*не выполнено*";
                string priorityStr = task.Priority switch
                {
                    PriorityLevel.High => "Высокий",
                    PriorityLevel.Medium => "Средний",
                    _ => "Низкий"
                };
                Console.WriteLine($"{status} [{task.Id}] {task.Title}");
                Console.WriteLine($"   Категория: {task.Category} | Приоритет: {priorityStr}");
                if (!string.IsNullOrEmpty(task.Description))
                    Console.WriteLine($"   Описание: {task.Description}");
                Console.WriteLine();
            }
        }

        static void Pause()
        {
            Console.WriteLine("\nНажмите любую клавишу для продолжения...");
            Console.ReadKey();
        }
    }
}