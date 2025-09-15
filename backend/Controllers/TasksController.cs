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
[Authorize]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public TasksController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // GET /api/projects/{projectPublicId}/tasks
    [HttpGet("api/projects/{projectPublicId:guid}/tasks")]
    public async Task<ActionResult<IEnumerable<TaskListItemDto>>> GetProjectTasks([FromRoute] Guid projectPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.ReadTask)) return Forbid();

        var tasks = await _db.Tasks
            .Where(t => t.ProjectId == project.Id && !t.IsDeleted)
            .Include(t => t.Status)
            .Include(t => t.Priority)
            .OrderBy(t => t.CreatedAt)
            .Select(t => new TaskListItemDto(
                t.PublicId,
                t.TaskCode,
                t.Title,
                t.StatusId,
                t.Status.Name,
                t.PriorityId,
                t.Priority.Name,
                t.StartDate,
                t.DueDate,
                t.IsDeleted
            ))
            .ToListAsync();

        return Ok(tasks);
    }

    // POST /api/projects/{projectPublicId}/tasks
    [HttpPost("api/projects/{projectPublicId:guid}/tasks")]
    public async Task<ActionResult<TaskDetailDto>> CreateTask([FromRoute] Guid projectPublicId, [FromBody] CreateTaskRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.PublicId == projectPublicId && !p.IsDeleted);
        if (project is null) return NotFound();

        if (!await HasProjectPermissionAsync(project.Id, currentUserId, Permissions.CreateTask)) return Forbid();

        var title = (request.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title)) return BadRequest("Title is required");

        // Resolve Status
        long statusId;
        if (request.StatusId.HasValue)
        {
            var status = await _db.TaskStatuses.FirstOrDefaultAsync(s => s.Id == request.StatusId.Value && s.ProjectId == project.Id);
            if (status is null) return BadRequest("Invalid status");
            statusId = status.Id;
        }
        else
        {
            var defaultStatus = await _db.TaskStatuses.OrderBy(s => s.Order).FirstOrDefaultAsync(s => s.ProjectId == project.Id && s.IsDefault);
            defaultStatus ??= await _db.TaskStatuses.OrderBy(s => s.Order).FirstOrDefaultAsync(s => s.ProjectId == project.Id);
            if (defaultStatus is null) return Conflict("Project has no statuses configured");
            statusId = defaultStatus.Id;
        }

        // Resolve Priority
        int priorityId;
        if (request.PriorityId.HasValue)
        {
            var pr = await _db.TaskPriorities.FirstOrDefaultAsync(p => p.Id == request.PriorityId.Value);
            if (pr is null) return BadRequest("Invalid priority");
            priorityId = pr.Id;
        }
        else
        {
            var pr = await _db.TaskPriorities.OrderBy(p => p.Order).FirstOrDefaultAsync();
            if (pr is null) return Conflict("No priorities configured");
            priorityId = pr.Id;
        }

        // Generate unique TaskCode within the project
        var taskCode = await GenerateNextTaskCodeAsync(project.Id, project.ProjectCode);

        var now = DateTime.UtcNow;
        var task = new TaskItem
        {
            TaskCode = taskCode,
            Title = title,
            Description = request.Description?.Trim(),
            StatusId = statusId,
            PriorityId = priorityId,
            StartDate = request.StartDate,
            DueDate = request.DueDate,
            ProjectId = project.Id,
            CreatedAt = now,
            IsDeleted = false
        };

        // If status is final, set CompletedAt
        var statusEntity = await _db.TaskStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.Id == statusId);
        if (statusEntity?.IsFinal == true)
        {
            task.CompletedAt = now;
        }

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();
        await _db.Entry(task).Reference(t => t.Status).LoadAsync();
        await _db.Entry(task).Reference(t => t.Priority).LoadAsync();

        // Activity Log
        _db.ActivityLogs.Add(new ActivityLog
        {
            UserId = currentUserId,
            EntityType = nameof(TaskItem),
            EntityId = task.Id,
            ChangeType = "Created",
            NewValue = $"{task.Title}"
        });
        await _db.SaveChangesAsync();

        var dto = new TaskDetailDto(
            task.PublicId,
            task.TaskCode,
            task.Title,
            task.Description,
            task.StatusId,
            task.Status.Name,
            task.PriorityId,
            task.Priority.Name,
            task.CreatedAt,
            task.UpdatedAt,
            task.StartDate,
            task.DueDate,
            task.CompletedAt,
            task.IsDeleted,
            Array.Empty<TaskAssigneeDto>(),
            Array.Empty<TagDto>()
        );

        return CreatedAtAction(nameof(GetTaskByPublicId), new { taskPublicId = task.PublicId }, dto);
    }

    // GET /api/tasks/{taskPublicId}
    [HttpGet("api/tasks/{taskPublicId:guid}")]
    public async Task<ActionResult<TaskDetailDto>> GetTaskByPublicId([FromRoute] Guid taskPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks
            .Include(t => t.Project)
            .Include(t => t.Status)
            .Include(t => t.Priority)
            .FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.ReadTask)) return Forbid();

        var assignees = await _db.TaskAssignees
            .Where(a => a.TaskId == task.Id)
            .Include(a => a.User)
            .Select(a => new TaskAssigneeDto(a.User.PublicId, a.User.UserName, a.User.FullName, a.AssignmentType))
            .ToListAsync();

        var tags = await _db.TaskTags
            .Where(tt => tt.TaskId == task.Id)
            .Include(tt => tt.Tag)
            .Select(tt => new TagDto(tt.Tag.Id, tt.Tag.Name))
            .ToListAsync();

        var dto = new TaskDetailDto(
            task.PublicId,
            task.TaskCode,
            task.Title,
            task.Description,
            task.StatusId,
            task.Status.Name,
            task.PriorityId,
            task.Priority.Name,
            task.CreatedAt,
            task.UpdatedAt,
            task.StartDate,
            task.DueDate,
            task.CompletedAt,
            task.IsDeleted,
            assignees,
            tags
        );
        return Ok(dto);
    }

    // PUT /api/tasks/{taskPublicId}
    [HttpPut("api/tasks/{taskPublicId:guid}")]
    public async Task<IActionResult> UpdateTask([FromRoute] Guid taskPublicId, [FromBody] UpdateTaskRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Status).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanUpdateTaskAsync(task, currentUserId)) return Forbid();

        var title = (request.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title)) return BadRequest("Title is required");

        // Validate status and priority belong/exists
        var status = await _db.TaskStatuses.FirstOrDefaultAsync(s => s.Id == request.StatusId && s.ProjectId == task.ProjectId);
        if (status is null) return BadRequest("Invalid status");
        var priority = await _db.TaskPriorities.FirstOrDefaultAsync(p => p.Id == request.PriorityId);
        if (priority is null) return BadRequest("Invalid priority");

        task.Title = title;
        task.Description = request.Description?.Trim();
        var wasFinal = task.StatusId == status.Id ? task.Status.IsFinal : task.Status.IsFinal;
        task.StatusId = status.Id;
        task.PriorityId = priority.Id;
        task.StartDate = request.StartDate;
        task.DueDate = request.DueDate;
        task.UpdatedAt = DateTime.UtcNow;

        // CompletedAt handling
        await _db.Entry(task).Reference(t => t.Status).LoadAsync();
        if (task.Status.IsFinal && task.CompletedAt == null)
        {
            task.CompletedAt = DateTime.UtcNow;
        }
        if (!task.Status.IsFinal && task.CompletedAt != null)
        {
            task.CompletedAt = null;
        }

        await _db.SaveChangesAsync();
        return NoContent();
    }

    // PATCH /api/tasks/{taskPublicId}
    [HttpPatch("api/tasks/{taskPublicId:guid}")]
    public async Task<IActionResult> PatchTask([FromRoute] Guid taskPublicId, [FromBody] PatchTaskRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Status).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanUpdateTaskAsync(task, currentUserId)) return Forbid();

        if (request.Title is not null)
        {
            var title = request.Title.Trim();
            if (string.IsNullOrWhiteSpace(title)) return BadRequest("Title is required");
            task.Title = title;
        }
        if (request.Description is not null)
        {
            task.Description = request.Description.Trim();
        }
        if (request.PriorityId.HasValue)
        {
            var priority = await _db.TaskPriorities.FirstOrDefaultAsync(p => p.Id == request.PriorityId.Value);
            if (priority is null) return BadRequest("Invalid priority");
            task.PriorityId = priority.Id;
        }
        if (request.StatusId.HasValue)
        {
            var status = await _db.TaskStatuses.FirstOrDefaultAsync(s => s.Id == request.StatusId.Value && s.ProjectId == task.ProjectId);
            if (status is null) return BadRequest("Invalid status");
            task.StatusId = status.Id;
        }
        if (request.StartDate.HasValue)
        {
            task.StartDate = request.StartDate;
        }
        if (request.DueDate.HasValue)
        {
            task.DueDate = request.DueDate;
        }
        task.UpdatedAt = DateTime.UtcNow;

        await _db.Entry(task).Reference(t => t.Status).LoadAsync();
        if (task.Status.IsFinal && task.CompletedAt == null)
        {
            task.CompletedAt = DateTime.UtcNow;
        }
        if (!task.Status.IsFinal && task.CompletedAt != null)
        {
            task.CompletedAt = null;
        }

        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/tasks/{taskPublicId}
    [HttpDelete("api/tasks/{taskPublicId:guid}")]
    public async Task<IActionResult> DeleteTask([FromRoute] Guid taskPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanDeleteTaskAsync(task, currentUserId)) return Forbid();

        task.IsDeleted = true;
        task.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // POST /api/tasks/{taskPublicId}/assignees
    [HttpPost("api/tasks/{taskPublicId:guid}/assignees")]
    public async Task<IActionResult> AddAssignee([FromRoute] Guid taskPublicId, [FromBody] AddAssigneeRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.AssignTask)) return Forbid();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == request.UserPublicId);
        if (user is null) return NotFound("User not found");

        var isProjectMember = await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == task.ProjectId && pm.UserId == user.Id);
        if (!isProjectMember) return BadRequest("User is not a project member");

        var exists = await _db.TaskAssignees.AnyAsync(a => a.TaskId == task.Id && a.UserId == user.Id);
        if (exists) return Conflict("User already assigned");

        _db.TaskAssignees.Add(new TaskAssignee { TaskId = task.Id, UserId = user.Id, AssignmentType = request.AssignmentType });
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/tasks/{taskPublicId}/assignees/{userPublicId}
    [HttpDelete("api/tasks/{taskPublicId:guid}/assignees/{userPublicId:guid}")]
    public async Task<IActionResult> RemoveAssignee([FromRoute] Guid taskPublicId, [FromRoute] Guid userPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.AssignTask)) return Forbid();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == userPublicId);
        if (user is null) return NotFound();

        var assignment = await _db.TaskAssignees.FirstOrDefaultAsync(a => a.TaskId == task.Id && a.UserId == user.Id);
        if (assignment is null) return NotFound();

        _db.TaskAssignees.Remove(assignment);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/tasks/{taskPublicId}/comments
    [HttpGet("api/tasks/{taskPublicId:guid}/comments")]
    public async Task<ActionResult<IEnumerable<CommentDto>>> GetComments([FromRoute] Guid taskPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.ReadComment)) return Forbid();

        var comments = await _db.Comments
            .Where(c => c.TaskId == task.Id && !c.IsDeleted)
            .Include(c => c.User)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(c.Id, c.Content, c.User.PublicId, c.User.UserName, c.User.FullName, c.CreatedAt, c.UpdatedAt))
            .ToListAsync();
        return Ok(comments);
    }

    // POST /api/tasks/{taskPublicId}/comments
    [HttpPost("api/tasks/{taskPublicId:guid}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment([FromRoute] Guid taskPublicId, [FromBody] CreateCommentRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.CreateComment)) return Forbid();

        var content = (request.Content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(content)) return BadRequest("Content is required");

        var comment = new Comment
        {
            Content = content,
            TaskId = task.Id,
            UserId = currentUserId,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };
        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();

        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == currentUserId);
        var dto = new CommentDto(comment.Id, comment.Content, user.PublicId, user.UserName, user.FullName, comment.CreatedAt, comment.UpdatedAt);
        return CreatedAtAction(nameof(GetComments), new { taskPublicId }, dto);
    }

    // PUT /api/comments/{commentId}
    [HttpPut("api/comments/{commentId:long}")]
    public async Task<IActionResult> UpdateComment([FromRoute] long commentId, [FromBody] UpdateCommentRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var comment = await _db.Comments.Include(c => c.Task).FirstOrDefaultAsync(c => c.Id == commentId && !c.IsDeleted);
        if (comment is null) return NotFound();

        // permission: update all OR own
        var canUpdateAll = await HasProjectPermissionAsync(comment.Task.ProjectId, currentUserId, Permissions.UpdateAllComments);
        var canUpdateOwn = await HasProjectPermissionAsync(comment.Task.ProjectId, currentUserId, Permissions.UpdateOwnComment) && comment.UserId == currentUserId;
        if (!canUpdateAll && !canUpdateOwn) return Forbid();

        var content = (request.Content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(content)) return BadRequest("Content is required");

        comment.Content = content;
        comment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/comments/{commentId}
    [HttpDelete("api/comments/{commentId:long}")]
    public async Task<IActionResult> DeleteComment([FromRoute] long commentId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var comment = await _db.Comments.Include(c => c.Task).FirstOrDefaultAsync(c => c.Id == commentId && !c.IsDeleted);
        if (comment is null) return NotFound();

        var canDeleteAll = await HasProjectPermissionAsync(comment.Task.ProjectId, currentUserId, Permissions.DeleteAllComments);
        var canDeleteOwn = await HasProjectPermissionAsync(comment.Task.ProjectId, currentUserId, Permissions.DeleteOwnComment) && comment.UserId == currentUserId;
        if (!canDeleteAll && !canDeleteOwn) return Forbid();

        comment.IsDeleted = true;
        comment.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/tasks/{taskPublicId}/attachments
    [HttpGet("api/tasks/{taskPublicId:guid}/attachments")]
    public async Task<ActionResult<IEnumerable<AttachmentDto>>> GetTaskAttachments([FromRoute] Guid taskPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.ReadTask)) return Forbid();

        var list = await _db.Attachments
            .Where(a => a.TaskId == task.Id && !a.IsDeleted)
            .Include(a => a.UploadedByUser)
            .OrderByDescending(a => a.UploadedAt)
            .Select(a => new AttachmentDto(a.Id, a.FileName, a.FileType, a.FileSize, a.UploadedAt, a.UploadedByUser.PublicId, a.UploadedByUser.UserName))
            .ToListAsync();
        return Ok(list);
    }

    // POST /api/tasks/{taskPublicId}/attachments
    [HttpPost("api/tasks/{taskPublicId:guid}/attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(50 * 1024 * 1024)] // 50MB
    public async Task<ActionResult<AttachmentDto>> UploadTaskAttachment([FromRoute] Guid taskPublicId, [FromForm] UploadAttachmentRequest request)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanUpdateTaskAsync(task, currentUserId)) return Forbid();

        var file = request.File;
        if (file == null || file.Length == 0) return BadRequest("No file uploaded");

        var baseDir = Path.Combine(_env.ContentRootPath, "wwwroot", "task-attachments", task.PublicId.ToString());
        Directory.CreateDirectory(baseDir);
        var safeFileName = Path.GetFileName(file.FileName);
        var uniqueName = $"{Guid.NewGuid()}_{safeFileName}";
        var path = Path.Combine(baseDir, uniqueName);
        using (var stream = new FileStream(path, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var publicPath = $"/task-attachments/{task.PublicId}/{uniqueName}";
        var attachment = new Attachment
        {
            TaskId = task.Id,
            ProjectId = task.ProjectId,
            FileName = safeFileName,
            FilePath = publicPath,
            FileSize = file.Length,
            FileType = file.ContentType,
            UploadedBy = currentUserId,
            UploadedAt = DateTime.UtcNow,
            IsDeleted = false
        };
        _db.Attachments.Add(attachment);
        await _db.SaveChangesAsync();

        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == currentUserId);
        var dto = new AttachmentDto(attachment.Id, attachment.FileName, attachment.FileType, attachment.FileSize, attachment.UploadedAt, user.PublicId, user.UserName);
        return CreatedAtAction(nameof(DownloadAttachment), new { attachmentId = attachment.Id }, dto);
    }

    // GET /api/attachments/{attachmentId}/download
    [HttpGet("api/attachments/{attachmentId:long}/download")]
    public async Task<IActionResult> DownloadAttachment([FromRoute] long attachmentId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var attachment = await _db.Attachments.Include(a => a.Task).FirstOrDefaultAsync(a => a.Id == attachmentId && !a.IsDeleted);
        if (attachment is null) return NotFound();

        var projectId = attachment.Task?.ProjectId ?? attachment.ProjectId;
        if (projectId == null) return NotFound();

        var authorized = attachment.Task != null
            ? await HasProjectPermissionAsync(projectId.Value, currentUserId, Permissions.ReadTask)
            : await HasProjectPermissionAsync(projectId.Value, currentUserId, Permissions.ReadProject);
        if (!authorized) return Forbid();

        var fsPath = Path.Combine(_env.ContentRootPath, "wwwroot", attachment.FilePath.TrimStart('/', '\\'));
        if (!System.IO.File.Exists(fsPath)) return NotFound();

        var contentType = attachment.FileType ?? "application/octet-stream";
        var fileBytes = await System.IO.File.ReadAllBytesAsync(fsPath);
        return File(fileBytes, contentType, attachment.FileName);
    }

    // DELETE /api/attachments/{attachmentId}
    [HttpDelete("api/attachments/{attachmentId:long}")]
    public async Task<IActionResult> DeleteAttachment([FromRoute] long attachmentId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var attachment = await _db.Attachments.Include(a => a.Task).FirstOrDefaultAsync(a => a.Id == attachmentId && !a.IsDeleted);
        if (attachment is null) return NotFound();

        long projectId = attachment.Task?.ProjectId ?? attachment.ProjectId ?? 0;
        if (projectId == 0) return NotFound();

        var canUpdate = false;
        if (attachment.Task != null)
        {
            canUpdate = await CanUpdateTaskAsync(attachment.Task, currentUserId);
        }
        else
        {
            canUpdate = await HasProjectPermissionAsync(projectId, currentUserId, Permissions.UpdateProject);
        }
        if (!canUpdate) return Forbid();

        attachment.IsDeleted = true;
        attachment.DeletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // POST /api/tasks/{taskPublicId}/tags/{tagId}
    [HttpPost("api/tasks/{taskPublicId:guid}/tags/{tagId:long}")]
    public async Task<IActionResult> AddTagToTask([FromRoute] Guid taskPublicId, [FromRoute] long tagId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanUpdateTaskAsync(task, currentUserId)) return Forbid();

        var tag = await _db.Tags.FirstOrDefaultAsync(t => t.Id == tagId && t.ProjectId == task.ProjectId);
        if (tag is null) return NotFound("Tag not found");

        var exists = await _db.TaskTags.AnyAsync(tt => tt.TaskId == task.Id && tt.TagId == tag.Id);
        if (exists) return Conflict("Tag already added");

        _db.TaskTags.Add(new TaskTag { TaskId = task.Id, TagId = tag.Id });
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/tasks/{taskPublicId}/tags/{tagId}
    [HttpDelete("api/tasks/{taskPublicId:guid}/tags/{tagId:long}")]
    public async Task<IActionResult> RemoveTagFromTask([FromRoute] Guid taskPublicId, [FromRoute] long tagId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.FirstOrDefaultAsync(t => t.PublicId == taskPublicId && !t.IsDeleted);
        if (task is null) return NotFound();

        if (!await CanUpdateTaskAsync(task, currentUserId)) return Forbid();

        var tt = await _db.TaskTags.FirstOrDefaultAsync(x => x.TaskId == task.Id && x.TagId == tagId);
        if (tt is null) return NotFound();

        _db.TaskTags.Remove(tt);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/tasks/{taskPublicId}/activity-logs
    [HttpGet("api/tasks/{taskPublicId:guid}/activity-logs")]
    public async Task<ActionResult<IEnumerable<ActivityLogDto>>> GetTaskActivityLogs([FromRoute] Guid taskPublicId)
    {
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId == 0) return Unauthorized();

        var task = await _db.Tasks.Include(t => t.Project).FirstOrDefaultAsync(t => t.PublicId == taskPublicId);
        if (task is null) return NotFound();

        if (!await HasProjectPermissionAsync(task.ProjectId, currentUserId, Permissions.ReadTask)) return Forbid();

        var logs = await _db.ActivityLogs
            .Where(l => l.EntityType == nameof(TaskItem) && l.EntityId == task.Id)
            .Include(l => l.User)
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new ActivityLogDto(l.Id, l.EntityType, l.EntityId, l.ChangeType, l.OldValue, l.NewValue, l.CreatedAt, l.User != null ? l.User.PublicId : (Guid?)null, l.User != null ? l.User.UserName : null))
            .ToListAsync();

        return Ok(logs);
    }

    // Helpers
    private async Task<long> GetCurrentUserIdAsync()
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var publicId)) return 0;
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == publicId);
        return user?.Id ?? 0;
    }

    private async Task<bool> HasProjectPermissionAsync(long projectId, long userId, string permission)
    {
        return await _db.ProjectMembers
            .Where(pm => pm.ProjectId == projectId && pm.UserId == userId)
            .Join(_db.RolePermissions, pm => pm.RoleId, rp => rp.RoleId, (pm, rp) => rp)
            .Join(_db.Permissions, rp => rp.PermissionId, p => p.Id, (rp, p) => p)
            .AnyAsync(p => p.Name == permission);
    }

    private async Task<bool> IsAssigneeAsync(long taskId, long userId)
    {
        return await _db.TaskAssignees.AnyAsync(a => a.TaskId == taskId && a.UserId == userId);
    }

    private async Task<bool> CanUpdateTaskAsync(TaskItem task, long userId)
    {
        var canUpdateAll = await HasProjectPermissionAsync(task.ProjectId, userId, Permissions.UpdateAllTasks);
        if (canUpdateAll) return true;
        var canUpdateOwn = await HasProjectPermissionAsync(task.ProjectId, userId, Permissions.UpdateOwnTasks);
        if (!canUpdateOwn) return false;
        return await IsAssigneeAsync(task.Id, userId);
    }

    private async Task<bool> CanDeleteTaskAsync(TaskItem task, long userId)
    {
        var canDeleteAll = await HasProjectPermissionAsync(task.ProjectId, userId, Permissions.DeleteAllTasks);
        if (canDeleteAll) return true;
        var canDeleteOwn = await HasProjectPermissionAsync(task.ProjectId, userId, Permissions.DeleteOwnTasks);
        if (!canDeleteOwn) return false;
        return await IsAssigneeAsync(task.Id, userId);
    }

    private async Task<string> GenerateNextTaskCodeAsync(long projectId, string projectCode)
    {
        // Simple sequence: PROJECTCODE-<n>, where n is (current max numeric suffix + 1)
        // If no numeric suffix found, base on count
        var prefix = projectCode + "-";
        var codes = await _db.Tasks.Where(t => t.ProjectId == projectId).Select(t => t.TaskCode).ToListAsync();
        int max = 0;
        foreach (var code in codes)
        {
            if (code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var suffix = code.Substring(prefix.Length);
                if (int.TryParse(suffix, out var n) && n > max) max = n;
            }
        }
        var attempt = max + 1;
        string next;
        while (true)
        {
            next = prefix + attempt.ToString();
            var exists = await _db.Tasks.AnyAsync(t => t.ProjectId == projectId && t.TaskCode == next);
            if (!exists) break;
            attempt++;
        }
        return next;
    }
}
