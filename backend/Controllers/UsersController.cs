using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/users")] 
[Authorize]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public UsersController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet("me")]
    public async Task<ActionResult<MeResponse>> GetMe()
    {
        var publicId = GetCurrentUserPublicId();
        if (publicId == Guid.Empty) return Unauthorized();

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == publicId);
        if (user is null) return NotFound();

        return Ok(new MeResponse(user.Email, user.UserName, user.FullName, user.AvatarUrl));
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateMeRequest request)
    {
        var publicId = GetCurrentUserPublicId();
        if (publicId == Guid.Empty) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == publicId);
        if (user is null) return NotFound();

        // Optional uniqueness checks
        var usernameTaken = await _db.Users.AnyAsync(u => u.Id != user.Id && u.UserName == request.UserName);
        if (usernameTaken) return Conflict("UserName already exists.");

        user.UserName = request.UserName.Trim();
        user.FullName = request.FullName.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("me/change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var publicId = GetCurrentUserPublicId();
        if (publicId == Guid.Empty) return Unauthorized();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == publicId);
        if (user is null) return NotFound();

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            return Unauthorized();

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("me/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)] // 10MB
    public async Task<ActionResult<MeResponse>> UploadAvatar([FromForm] UploadAvatarRequest request)
    {
        var file = request.File;
        var publicId = GetCurrentUserPublicId();
        if (publicId == Guid.Empty) return Unauthorized();

        if (file == null || file.Length == 0) return BadRequest("No file uploaded");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == publicId);
        if (user is null) return NotFound();

        var uploadDir = Path.Combine(_env.ContentRootPath, "wwwroot", "avatars");
        Directory.CreateDirectory(uploadDir);

        var ext = Path.GetExtension(file.FileName);
        var safeFileName = $"{publicId}{ext}";
        var filePath = Path.Combine(uploadDir, safeFileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        // public URL assuming static files are served from wwwroot
        var publicUrl = $"/avatars/{safeFileName}";
        user.AvatarUrl = publicUrl;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new MeResponse(user.Email, user.UserName, user.FullName, user.AvatarUrl));
    }

    [HttpDelete("me/avatar")]
    public async Task<IActionResult> DeleteAvatar()
    {
        var publicId = GetCurrentUserPublicId();
        if (publicId == Guid.Empty) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == publicId);
        if (user is null) return NotFound();

        if (!string.IsNullOrEmpty(user.AvatarUrl))
        {
            var uploadDir = Path.Combine(_env.ContentRootPath, "wwwroot");
            var path = Path.Combine(uploadDir, user.AvatarUrl.TrimStart('/', '\\'));
            if (System.IO.File.Exists(path))
            {
                try { System.IO.File.Delete(path); } catch { /* ignore */ }
            }
        }

        user.AvatarUrl = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private Guid GetCurrentUserPublicId()
    {
        // Try standard JWT 'sub' claim first, then fallback to NameIdentifier
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(sub, out var id) ? id : Guid.Empty;
    }
}
