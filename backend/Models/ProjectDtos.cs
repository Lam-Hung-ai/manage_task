namespace backend.Models;

public record ProjectListItemDto(Guid PublicId, string ProjectCode, string Name, DateTime CreatedAt, int MemberCount);
public record ProjectDetailDto(Guid PublicId, string ProjectCode, string Name, DateTime CreatedAt, bool IsDeleted, int MemberCount);
public record CreateProjectRequest(string ProjectCode, string Name)
{
    public string ProjectCode { get; set; } = ProjectCode;
    public string Name { get; set; } = Name;
}
public record UpdateProjectRequest(string ProjectCode, string Name)
{
    public string ProjectCode { get; set; } = ProjectCode;
    public string Name { get; set; } = Name;
}

public record ProjectMemberDto(Guid UserPublicId, string UserName, string FullName, int RoleId, string RoleName);

public record AddProjectMemberRequest(Guid UserPublicId, int? RoleId, string? RoleName);
public record UpdateProjectMemberRoleRequest(int? RoleId, string? RoleName);
