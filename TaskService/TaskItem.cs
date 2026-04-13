namespace TaskService
{
    public class TaskItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";

        // "Важность" по заданию
        public PriorityLevel Importance { get; set; } = PriorityLevel.Medium;

        // "Дата добавления" по заданию
        public DateOnly AddedDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);

        // "Дедлайн" по заданию
        public DateOnly? Deadline { get; set; }

        // "Статус" для фильтрации
        public bool IsCompleted { get; set; }
        public PriorityLevel Priority { get; internal set; }
        public DateTime CreatedAt { get; internal set; }
    }
}
