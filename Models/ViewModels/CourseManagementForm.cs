using System.ComponentModel.DataAnnotations;

namespace TecnoEdu.Models.ViewModels;

public class CourseManagementForm
{
    public int CourseId { get; set; }

    [Required, StringLength(180)]
    public string Title { get; set; } = "";

    [Required]
    public string Description { get; set; } = "";

    public string? Requirements { get; set; }

    [Range(1, int.MaxValue)]
    public int? DurationHours { get; set; }

    [Required, StringLength(30)]
    public string Modality { get; set; } = "Presencial";

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    public bool IsActive { get; set; } = true;

    public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>
        Categories { get; set; } = new();
}

public class CourseManagementItem
{
    public int CourseId { get; set; }
    public string Title { get; set; } = "";
    public string InstituteName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string Modality { get; set; } = "";
    public bool IsActive { get; set; }
    public int OfferingCount { get; set; }
}
