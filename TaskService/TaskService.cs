using System;
using System.Collections.Generic;
using System.Text;

namespace TaskService
{
    public class TaskService
    {
        private readonly FileStorageService _storage;
        private List<TaskItem> _tasks;

        public TaskService(FileStorageService storage)
        {
            _storage = storage;
            _tasks = _storage.LoadTasks();
        }

        public void AddTask(string title, string description, string category, PriorityLevel priority)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Title cannot be empty");

            var newTask = new TaskItem
            {
                Id = _tasks.Count > 0 ? _tasks.Max(t => t.Id) + 1 : 1,
                Title = title.Trim(),
                Description = description?.Trim() ?? string.Empty,
                Category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
                Priority = priority,
                IsCompleted = false,
                CreatedAt = DateTime.Now
            };

            _tasks.Add(newTask);
            _storage.SaveTasks(_tasks);
        }

        public void MarkAsCompleted(int id)
        {
            var task = _tasks.FirstOrDefault(t => t.Id == id);
            if (task == null)
                throw new ArgumentException("Task not found");

            task.IsCompleted = true;
            _storage.SaveTasks(_tasks);
        }

        public void DeleteTask(int id)
        {
            var countBefore = _tasks.Count;
            _tasks.RemoveAll(t => t.Id == id);
            if (_tasks.Count == countBefore)
                throw new ArgumentException("Task not found");

            _storage.SaveTasks(_tasks);
        }

        public List<TaskItem> GetTasks(bool? completed = null, string? category = null, PriorityLevel? priority = null)
        {
            var query = _tasks.AsQueryable();

            if (completed.HasValue)
                query = query.Where(t => t.IsCompleted == completed.Value);

            if (!string.IsNullOrEmpty(category))
                query = query.Where(t => string.Equals(t.Category, category, StringComparison.OrdinalIgnoreCase));

            if (priority.HasValue)
                query = query.Where(t => t.Priority == priority.Value);

            return query.ToList();
        }

        public List<string> GetAllCategories()
        {
            return _tasks.Select(t => t.Category).Distinct().OrderBy(c => c).ToList();
        }
    }
}
