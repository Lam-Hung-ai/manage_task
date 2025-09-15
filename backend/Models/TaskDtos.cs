using Microsoft.AspNetCore.Http;

namespace backend.Models;

public record TaskListItemDto(
    Guid PublicId,
    string TaskCode,
    string Title,
    long StatusId,
    string StatusName,
    int PriorityId,
    string PriorityName,
    DateTime? StartDate,
    DateTime? DueDate,
    bool IsDeleted
);

public record TaskDetailDto(
    Guid PublicId,
    string TaskCode,
    string Title,
    string? Description,
    long StatusId,
    string StatusName,
    int PriorityId,
    string PriorityName,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? StartDate,
    DateTime? DueDate,
    DateTime? CompletedAt,
    bool IsDeleted,
    IEnumerable<TaskAssigneeDto> Assignees,
    IEnumerable<TagDto> Tags
);

public record TaskAssigneeDto(Guid UserPublicId, string UserName, string FullName, int AssignmentType);
public record TagDto(long Id, string Name);

public record CreateTaskRequest(
    string Title,
    string? Description,
    int? PriorityId,
    long? StatusId,
    DateTime? StartDate,
    DateTime? DueDate
);

public record UpdateTaskRequest(
    string Title,
    string? Description,
    int PriorityId,
    long StatusId,
    DateTime? StartDate,
    DateTime? DueDate
);

public class PatchTaskRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int? PriorityId { get; set; }
    public long? StatusId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
}

public record AddAssigneeRequest(Guid UserPublicId, int AssignmentType);

public record CommentDto(long Id, string Content, Guid UserPublicId, string UserName, string FullName, DateTime CreatedAt, DateTime? UpdatedAt);
public record CreateCommentRequest(string Content);
public record UpdateCommentRequest(string Content);

public record AttachmentDto(long Id, string FileName, string? FileType, long? FileSize, DateTime UploadedAt, Guid UploadedByUserPublicId, string UploadedByUserName);

public record UploadAttachmentRequest(IFormFile File);

public record ActivityLogDto(long Id, string? EntityType, long? EntityId, string? ChangeType, string? OldValue, string? NewValue, DateTime CreatedAt, Guid? UserPublicId, string? UserName);
