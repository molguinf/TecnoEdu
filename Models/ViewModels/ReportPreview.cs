namespace TecnoEdu.Models.ViewModels;

public enum ReportType { Demand, Courses, Sessions, Reservations, Institutes }

public class ReportFilters
{
    public ReportType Type { get; set; }
    public int? InstituteId { get; set; }
    public string? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public record ReportInstitute(int Id, string Name);
public record ReportDefinition(string Title, string Description, string? DateLabel, string[] Statuses);
public record ReportTable(string[] Columns, IReadOnlyList<string[]> Rows);
public record ReportPreview(ReportFilters Filters, ReportDefinition Definition,
    IReadOnlyList<ReportInstitute> Institutes, ReportTable? Table);
