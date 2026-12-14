namespace Kanban.Infrastructure.Persistence;
// Unique (scope,key) is persisted so retries after restarts still reuse the original response.
public sealed class IdempotencyRecord
{
    public string Scope { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Fingerprint { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
}
