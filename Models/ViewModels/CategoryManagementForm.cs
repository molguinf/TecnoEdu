using System.ComponentModel.DataAnnotations;

namespace TecnoEdu.Models.ViewModels;

public class CategoryManagementForm
{
    public int CategoryId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(300)]
    public string? Description { get; set; }
}
