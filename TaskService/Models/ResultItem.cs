namespace TaskService.Models;

public sealed class ResultItem
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public string TaskTitle { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime CompletedAt { get; set; } = DateTime.Now;
}

