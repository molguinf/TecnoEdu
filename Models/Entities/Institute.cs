using System.ComponentModel.DataAnnotations;

namespace TecnoEdu.Models.Entities;

// Institute entity used by the related foreign keys.
public class Institute
{
    [Key]
    public int InstituteId { get; set; }

    [Required, StringLength(180)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [Required, StringLength(150), EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Website { get; set; }

    [Required, StringLength(20)]
    public string VerificationStatus { get; set; } = "Pending";

    public DateTime? VerifiedAt { get; set; }

    [StringLength(450)]
    public string? VerifiedByUserId { get; set; }

    [StringLength(500)]
    public string? VerificationReason { get; set; }

    public ICollection<InstituteUser> InstituteUsers { get; set; } = new List<InstituteUser>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
