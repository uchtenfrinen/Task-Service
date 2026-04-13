namespace TaskService;

public class ResultItem
{
    public int Id { get; set; }
    public string TaskTitle { get; set; } = "";
    public string Description { get; set; } = "";
    public DateOnly CompletedDate { get; set; } = DateOnly.FromDateTime(DateTime.Now);
}

