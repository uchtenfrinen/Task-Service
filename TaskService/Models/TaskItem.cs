namespace TaskService.Models;

public sealed class TaskItem
{
    public int Id { get; set; }

    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";

    public PriorityLevel Importance { get; set; } = PriorityLevel.Medium;

    public DateOnly AddedDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);

    public DateOnly? Deadline { get; set; }

    public bool IsCompleted { get; set; }
}

