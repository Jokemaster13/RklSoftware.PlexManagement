using System.ComponentModel.DataAnnotations;

namespace RKLSoftware.PlexManagement.Web.Models;

public sealed class LoginViewModel
{
    [Required]
    public string Username { get; set; } = "";

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}
