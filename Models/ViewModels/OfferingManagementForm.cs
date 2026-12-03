using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TecnoEdu.Models.ViewModels;

public class OfferingManagementForm
{
    public int OfferingId { get; set; }

    [Range(1, int.MaxValue)]
    public int CourseId { get; set; }

    public string CourseTitle { get; set; } = "";

    [BindRequired]
    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.Today.AddDays(1);

    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    [Required, StringLength(200)]
    public string ScheduleDescription { get; set; } = "";

    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Price { get; set; }

    [Required]
    [RegularExpression("^(BOB|USD)$", ErrorMessage = "Select BOB or USD.")]
    public string Currency { get; set; } = "BOB";

    [Range(1, int.MaxValue)]
    public int TotalCapacity { get; set; } = 20;

    public bool IsOpen { get; set; } = true;

}

public class OfferingManagementItem
{
    public bool CanPublish { get; set; }
    public int OfferingId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string ScheduleDescription { get; set; } = "";
    public decimal Price { get; set; }
    public string Currency { get; set; } = "";
    public int TotalCapacity { get; set; }
    public int ConfirmedCount { get; set; }
    public int PendingCount { get; set; }
    public string Status { get; set; } = "";
}
