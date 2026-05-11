namespace TaskService.Models;

public sealed class ResultItem
{
    public int Id { get; set; }
    /// <summary>ID задачи на момент завершения (для связи с актуальной карточкой).</summary>
    public int TaskId { get; set; }
    public string TaskTitle { get; set; } = "";
    /// <summary>Фактически выполненное (описание результата).</summary>
    public string Description { get; set; } = "";
    /// <summary>Дата и время завершения.</summary>
    public DateTime CompletedAt { get; set; } = DateTime.Now;
}

