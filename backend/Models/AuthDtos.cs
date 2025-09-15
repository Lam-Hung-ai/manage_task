using Microsoft.AspNetCore.Http;

namespace backend.Models;

public record RegisterRequest(string Email, string UserName, string Password, string FullName);
public record LoginRequest(string Identifier, string Password); // Identifier can be Email or UserName
public record AuthResponse(string Token);

public record ForgotPasswordRequest(string Identifier);
public record ResetPasswordRequest(string Token, string NewPassword);

public record MeResponse(string Email, string UserName, string FullName, string? AvatarUrl);
public record UpdateMeRequest(string UserName, string FullName);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public class UploadAvatarRequest
{
    public IFormFile File { get; set; } = default!;
}
