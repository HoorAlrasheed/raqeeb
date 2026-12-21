namespace Raqeeb.Api.Dtos;

public record DashboardResponse(
    IReadOnlyDictionary<string, int> ToolsByStatus,
    IReadOnlyDictionary<string, int> ApprovedToolsByRisk,
    IReadOnlyDictionary<string, int> OpenIncidentsBySeverity,
    int OverdueIncidents,
    int ActiveApiKeys,
    int GatewayCallsToday,
    DateTime GeneratedAt);
