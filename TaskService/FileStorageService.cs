using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace TaskService
{
    public class FileStorageService
    {
        private readonly string _filePath = "tasks.json";

        public List<TaskItem> LoadTasks()
        {
            if (!File.Exists(_filePath)) return new List<TaskItem>();

            try
            {
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<List<TaskItem>>(json) ?? new List<TaskItem>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}.");
                return new List<TaskItem>();
            }
        }

        public void SaveTasks(List<TaskItem> tasks)
        {
            try
            {
                var json = JsonSerializer.Serialize(tasks, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }
    }
}
