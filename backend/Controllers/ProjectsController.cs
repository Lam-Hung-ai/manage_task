using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using backend.Authorization;
using backend.Data;
using backend.Entities;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize]
public class ProjectsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProjectsController(AppDbContext db)
    {
        _db = db;
    }

    // GET /api/projects - list projects current user is a member of
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProjectListItemDto>>> GetMyProjects()
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var projects = await _db.ProjectMembers
            .Where(pm => pm.UserId == currentUserId && !pm.Project.IsDeleted)
            .Select(pm => new ProjectListItemDto(
                pm.Project.PublicId,
                pm.Project.ProjectCode,
                pm.Project.Name,
                pm.Project.CreatedAt,
                _db.ProjectMembers.Count(m => m.ProjectId == pm.ProjectId)
            ))
            .Distinct()
            .ToListAsync();

        return Ok(projects);
    }

    // POST /api/projects - create a new project
    [HttpPost]
    public async Task<ActionResult<ProjectDetailDto>> CreateProject([FromBody] CreateProjectRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        // permission: Users with system role "User" have Permissions.CreateProject seeded
        if (!await HasSystemPermissionAsync(currentUserId, Permissions.CreateProject))
            return Forbid();

        request.ProjectCode = request.ProjectCode.Trim();
        request.Name = request.Name.Trim();

        // unique project code
        var exists = await _db.Projects.AnyAsync(p => p.ProjectCode == request.ProjectCode);
        if (exists) return Conflict("ProjectCode already exists");

        var project = new Project
        {
            ProjectCode = request.ProjectCode,
            Name = request.Name,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };

        _db.Projects.Add(project);
        await _db.SaveChangesAsync();

        // add creator as ProjectOwner
        var ownerRoleId = await GetProjectRoleIdAsync(Roles.ProjectOwner);
        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = currentUserId, RoleId = ownerRoleId });

        // seed default statuses for the new project
        var defaultStatuses = new (string Name, int Order, bool IsDefault, bool IsFinal)[]
        {
            ("Todo", 1, true, false),
            ("InProgress", 2, false, false),
            ("Review", 3, false, false),
            ("Done", 4, false, true),
            ("Blocked", 5, false, false),
            ("Cancelled", 6, false, true)
        };
        foreach (var (name, order, isDefault, isFinal) in defaultStatuses)
        {
            _db.TaskStatuses.Add(new backend.Entities.TaskStatus
            {
                Name = name,
                Order = order,
                ProjectId = project.Id,
                IsDefault = isDefault,
                IsFinal = isFinal
            });
        }

        await _db.SaveChangesAsync();
        await _db.Entry(project).ReloadAsync();

        var dto = new ProjectDetailDto(
            project.PublicId,
            project.ProjectCode,
            project.Name,
            project.CreatedAt,
            project.IsDeleted,
            await _db.ProjectMembers.CountAsync(m => m.ProjectId == project.Id)
        );

        return CreatedAtAction(nameof(GetProjectByPublicId), new { projectPublicId = project.PublicId }, dto);
    }

    // GET /api/projects/{projectPublicId}
    [HttpGet("{projectPublicId:guid}")]
    public async Task<ActionResult<ProjectDetailDto>> GetProjectByPublicId([FromRoute] Guid projectPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        var isMember = await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == project.Id && pm.UserId == currentUserId);
        if (!isMember) return Forbid();

        var dto = new ProjectDetailDto(
            project.PublicId,
            project.ProjectCode,
            project.Name,
            project.CreatedAt,
            project.IsDeleted,
            await _db.ProjectMembers.CountAsync(m => m.ProjectId == project.Id)
        );
        return Ok(dto);
    }

    // PUT /api/projects/{projectPublicId}
    [HttpPut("{projectPublicId:guid}")]
    public async Task<IActionResult> UpdateProject([FromRoute] Guid projectPublicId, [FromBody] UpdateProjectRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        // permission: project roles Owner/Manager have Permissions.UpdateProject seeded
        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.UpdateProject)) return Forbid();

        // ensure unique code if changed
        var newCode = request.ProjectCode.Trim();
        var newName = request.Name.Trim();
        if (!string.Equals(project.ProjectCode, newCode, StringComparison.Ordinal))
        {
            var exists = await _db.Projects.AnyAsync(p => p.Id != project.Id && p.ProjectCode == newCode);
            if (exists) return Conflict("ProjectCode already exists");
            project.ProjectCode = newCode;
        }
        project.Name = newName;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/projects/{projectPublicId} (soft delete)
    [HttpDelete("{projectPublicId:guid}")]
    public async Task<IActionResult> SoftDeleteProject([FromRoute] Guid projectPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        // permission: only Owner has Permissions.DeleteProject
        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.DeleteProject)) return Forbid();

        project.IsDeleted = true;
        project.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/projects/{projectPublicId}/members
    [HttpGet("{projectPublicId:guid}/members")]
    public async Task<ActionResult<IEnumerable<ProjectMemberDto>>> GetProjectMembers([FromRoute] Guid projectPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        var canRead = await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.ReadMember);
        if (!canRead) return Forbid();

        var members = await _db.ProjectMembers
            .Where(pm => pm.ProjectId == project.Id)
            .Include(pm => pm.User)
            .Include(pm => pm.Role)
            .Select(pm => new ProjectMemberDto(
                pm.User.PublicId,
                pm.User.UserName,
                pm.User.FullName,
                pm.Role.Id,
                pm.Role.Name
            ))
            .ToListAsync();

        return Ok(members);
    }

    // POST /api/projects/{projectPublicId}/members
    [HttpPost("{projectPublicId:guid}/members")]
    public async Task<IActionResult> AddMember([FromRoute] Guid projectPublicId, [FromBody] AddProjectMemberRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.InviteMember)) return Forbid();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == request.UserPublicId);
        if (user is null) return NotFound("User not found");

        var exists = await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == project.Id && pm.UserId == user.Id);
        if (exists) return Conflict("User is already a member");

        var roleId = request.RoleId ?? await GetProjectRoleIdAsync(request.RoleName ?? Roles.ProjectMember);
        if (roleId == 0) return BadRequest("Invalid role");

        _db.ProjectMembers.Add(new ProjectMember { ProjectId = project.Id, UserId = user.Id, RoleId = roleId });
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // PUT /api/projects/{projectPublicId}/members/{userPublicId}
    [HttpPut("{projectPublicId:guid}/members/{userPublicId:guid}")]
    public async Task<IActionResult> UpdateMemberRole([FromRoute] Guid projectPublicId, [FromRoute] Guid userPublicId, [FromBody] UpdateProjectMemberRoleRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.UpdateMemberRole)) return Forbid();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == userPublicId);
        if (user is null) return NotFound();

        var membership = await _db.ProjectMembers.FirstOrDefaultAsync(pm => pm.ProjectId == project.Id && pm.UserId == user.Id);
        if (membership is null) return NotFound();

        var targetRoleId = request.RoleId ?? await GetProjectRoleIdAsync(request.RoleName ?? "");
        if (targetRoleId == 0) return BadRequest("Invalid role");

        // Prevent demoting the last owner
        var ownerRoleId = await GetProjectRoleIdAsync(Roles.ProjectOwner);
        if (membership.RoleId == ownerRoleId && targetRoleId != ownerRoleId)
        {
            var otherOwners = await _db.ProjectMembers.CountAsync(pm => pm.ProjectId == project.Id && pm.RoleId == ownerRoleId && pm.UserId != user.Id);
            if (otherOwners == 0) return Conflict("Cannot demote the last project owner");
        }

        membership.RoleId = targetRoleId;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/projects/{projectPublicId}/members/{userPublicId}
    [HttpDelete("{projectPublicId:guid}/members/{userPublicId:guid}")]
    public async Task<IActionResult> RemoveMember([FromRoute] Guid projectPublicId, [FromRoute] Guid userPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.RemoveMember)) return Forbid();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == userPublicId);
        if (user is null) return NotFound();

        var membership = await _db.ProjectMembers.FirstOrDefaultAsync(pm => pm.ProjectId == project.Id && pm.UserId == user.Id);
        if (membership is null) return NotFound();

        // Prevent removing the last owner
        var ownerRoleId = await GetProjectRoleIdAsync(Roles.ProjectOwner);
        if (membership.RoleId == ownerRoleId)
        {
            var otherOwners = await _db.ProjectMembers.CountAsync(pm => pm.ProjectId == project.Id && pm.RoleId == ownerRoleId && pm.UserId != user.Id);
            if (otherOwners == 0) return Conflict("Cannot remove the last project owner");
        }

        _db.ProjectMembers.Remove(membership);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var publicId)) return 0;
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == publicId);
        return user?.Id ?? 0;
    }

    private async Task<bool> HasSystemPermissionAsync(long userId, string permission)
    {
        // system roles are in UserRoles with Role.Scope == System
        return await _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur, r })
            .Where(x => x.r.Scope == RoleScopes.System)
            .Join(_db.RolePermissions, x => x.r.Id, rp => rp.RoleId, (x, rp) => rp)
            .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p)
            .AnyAsync(p => p.Name == permission);
    }

    private async Task<bool> HasProjectPermissionAsync(long projectId, long userId, string permission)
    {
        // project permission via ProjectMembers' Role + RolePermissions
        return await _db.ProjectMembers
            .Where(pm => pm.ProjectId == projectId && pm.UserId == userId)
            .Join(_db.RolePermissions, pm => pm.RoleId, rp => rp.RoleId, (pm, rp) => rp)
            .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p)
            .AnyAsync(p => p.Name == permission);
    }

    private async Task<bool> IsProjectOwnerAsync(long projectId, long userId)
    {
        var ownerRoleId = await GetProjectRoleIdAsync(Roles.ProjectOwner);
        return await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId && pm.RoleId == ownerRoleId);
    }

    private async Task<bool> IsProjectManagerOrOwnerAsync(long projectId, long userId)
    {
        var ownerRoleId = await GetProjectRoleIdAsync(Roles.ProjectOwner);
        var managerRoleId = await GetProjectRoleIdAsync(Roles.ProjectManager);
        return await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId && (pm.RoleId == ownerRoleId || pm.RoleId == managerRoleId));
    }

    private async Task<int> GetProjectRoleIdAsync(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName)) return 0;
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == roleName && r.Scope == RoleScopes.Project);
        return role?.Id ?? 0;
    }
}
