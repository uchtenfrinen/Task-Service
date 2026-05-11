namespace TaskService.Models;

public sealed class DialogItem
{
    public int Id { get; set; }
    public string TaskTitle { get; set; } = "";
    public string Role { get; set; } = "";
    public string Message { get; set; } = "";
    public DateOnly SentDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
}

