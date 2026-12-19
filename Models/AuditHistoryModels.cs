namespace Garage_spare_parts.Models;

public sealed record AuditHistoryRow(long Id,DateTime ChangedUtc,int? ActorId,string? UserName,string? TargetType,int? TargetId,string Action,string? Details,string? ActorName,string? ActorArabicName);
public sealed record AuditHistoryPage(DateOnly From,DateOnly To,string? Target,int? ActorId,int? TargetId,IReadOnlyList<AuditHistoryRow> Rows,long? Next,IReadOnlyList<string> TargetTypes,IReadOnlyList<AuditActorOption> Actors);
public sealed record AuditActorOption(int Id,string? UserName,string? Name,string? ArabicName);
