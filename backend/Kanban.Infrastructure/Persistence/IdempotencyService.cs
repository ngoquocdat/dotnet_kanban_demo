using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Infrastructure.Persistence;

public sealed class IdempotencyConflictException() : Exception("Idempotency-Key was already used with a different payload.");

// A single SQLite transaction records both entity insertion and the replayable response ID.
public sealed class IdempotencyService(KanbanDbContext db)
{
    public async Task<Guid?> ExecuteAsync(string key, string scope, string payload, Func<Task<Guid?>> create, CancellationToken ct)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var previous = await db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Scope == scope && x.Key == key, ct);
        if (previous is not null)
        {
            if (previous.Fingerprint != fingerprint) throw new IdempotencyConflictException();
            return previous.ResourceId;
        }
        var id = await create();
        if (id is null) return null; // Missing parent: do not cache 404 as success.
        db.IdempotencyRecords.Add(new IdempotencyRecord { Scope = scope, Key = key, Fingerprint = fingerprint, ResourceId = id.Value });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return id;
    }
}
