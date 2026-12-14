namespace Kanban.Domain.Models;
// Typed failures distinguish expected domain violations from unexpected server exceptions.
public sealed class DomainValidationException(string message) : ArgumentException(message);
public sealed class InvalidTaskTransitionException(string message) : InvalidOperationException(message);
