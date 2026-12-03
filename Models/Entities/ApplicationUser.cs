using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace TecnoEdu.Models.Entities;

// Identity user in AspNetUsers, with a string/nvarchar(450) key.
public class ApplicationUser : IdentityUser
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;
}
