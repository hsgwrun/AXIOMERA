namespace Axiomera.Agent.Core;
public sealed record ConversationMessage(string Role, string Content);
public sealed record AgentProfile(string DisplayName, string SystemInstruction)
{
    public static AgentProfile Default { get; } = new("AXIOMERA", "あなたはAXIOMERAのAIアシスタントです。ユーザーの依頼を正確に理解し、安全な範囲で支援してください。");
}
public sealed record MemoryEntry(Guid Id, string Category, string Content, int Importance, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public interface ILLMProvider
{
    string ProviderName { get; }
    Task<string> GenerateAsync(IReadOnlyList<ConversationMessage> conversation, CancellationToken cancellationToken);
}
public interface IMemoryStore
{
    Task<IReadOnlyList<MemoryEntry>> SearchAsync(string query, int limit, CancellationToken cancellationToken);
}