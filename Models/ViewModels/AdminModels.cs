namespace TecnoEdu.Models.ViewModels;

public record AdminAccount(string Id, string FullName, string? Email, bool Locked, IReadOnlyList<string> Roles);
public record AdminAccounts(IReadOnlyList<AdminAccount> Accounts, IReadOnlyList<string> Roles,
    string? Search, string? Role, string? Status, int Page, int PageCount);

public record AdminMetric(string Name, int Count);
public record AdminReport(DateOnly? From, DateOnly? To, IReadOnlyList<AdminMetric> Metrics);
