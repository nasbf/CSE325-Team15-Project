using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

public class RegisterModel
{
    [Required(ErrorMessage = "Username is required."), MinLength(3, ErrorMessage = "Username must be at least 3 characters long."), RegularExpression(@"^[a-zA-Z0-9]+$", ErrorMessage = "Username can only contain letters and numbers.")]
    public string Username { get; set; } = string.Empty;
    
    [Required(ErrorMessage = "Email is required."), RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", ErrorMessage = "Invalid email format.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required."), MinLength(6, ErrorMessage = "Password must be at least 6 characters long.")]
    public string Password { get; set; } = string.Empty;
    [Required(ErrorMessage = "Confirm Password is required.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}