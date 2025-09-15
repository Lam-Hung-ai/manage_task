# 🏛️ Cơ Sở Dữ Liệu Quản Lý Công Việc (Phiên bản hoàn chỉnh)

### Phần 1: Quản lý Người dùng & Phân quyền

**1. Table: `Permissions`** (Định nghĩa các quyền hạn trong hệ thống)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `INT` | PRIMARY KEY |
| `Name` | `VARCHAR(100)` | NOT NULL, UNIQUE (Ví dụ: 'CreateTask', 'DeleteProject') |

---

**2. Table: `Roles`** (Định nghĩa các vai trò)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `INT` | PRIMARY KEY |
| `Name` | `NVARCHAR(50)` | NOT NULL, UNIQUE (Ví dụ: 'Admin', 'Member', 'Viewer') |

---

**3. Table: `RolePermissions`** (Bảng trung gian gán quyền cho vai trò)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `RoleId` | `INT` | COMPOSITE PK, FK -> `Roles(Id)` |
| `PermissionId` | `INT` | COMPOSITE PK, FK -> `Permissions(Id)` |

---

**3.5. Table: `UserRoles`** (Gán người dùng vào dự án với vai trò cụ thể)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `UserId` | `BIGINT` | COMPOSITE PK, FK -> `Users(Id)` |
| `RoleId` | `INT` | FK -> `Roles(Id)` |

---

**4. Table: `Users`** (Thông tin người dùng - **Đã cập nhật**)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `PublicId` | `UNIQUEIDENTIFIER` | NOT NULL, DEFAULT `NEWID()`, UNIQUE (Dùng cho API) |
| `Email` | `NVARCHAR(256)` | NOT NULL, UNIQUE |
| `UserName` | `NVARCHAR(256)` | NOT NULL, UNIQUE |
| `PasswordHash` | `NVARCHAR(MAX)` | NOT NULL |
| `FullName` | `NVARCHAR(100)` | NOT NULL |
| `AvatarUrl` | `NVARCHAR(MAX)` | NULL
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |
| `UpdatedAt` | `DATETIME2` | NULL |
| `IsDeleted` | `BIT` | NOT NULL, DEFAULT 0 |
| `DeletedAt` | `DATETIME2` | NULL |

***

### Phần 2: Quản lý Dự án & Công việc

**5. Table: `Projects`** (Thông tin dự án - **Đã cập nhật**)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `PublicId` | `UNIQUEIDENTIFIER` | NOT NULL, DEFAULT `NEWID()`, UNIQUE (Dùng cho API) |
| `ProjectCode` | `VARCHAR(20)` | NOT NULL, UNIQUE (Mã định danh ngắn, ví dụ: 'PHX') |
| `Name` | `NVARCHAR(200)` | NOT NULL |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |
| `IsDeleted` | `BIT` | NOT NULL, DEFAULT 0 |
| `DeletedAt` | `DATETIME2` | NULL |

---

**6. Table: `ProjectMembers`** (Gán người dùng vào dự án với vai trò cụ thể)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `ProjectId` | `BIGINT` | COMPOSITE PK, FK -> `Projects(Id)` |
| `UserId` | `BIGINT` | COMPOSITE PK, FK -> `Users(Id)` |
| `RoleId` | `INT` | FK -> `Roles(Id)` |

---

**7. Table: `TaskPriorities`** (Bảng tra cứu độ ưu tiên)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `INT` | PRIMARY KEY, IDENTITY(1,1) |
| `Name` | `NVARCHAR(50)` | NOT NULL (Ví dụ: 'High', 'Medium', 'Low') |
| `Order` | `INT` | NOT NULL (Dùng để sắp xếp) |

---

**8. Table: `TaskStatuses`** (Các trạng thái công việc, tùy chỉnh theo dự án)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `Name` | `NVARCHAR(50)` | NOT NULL (Ví dụ: 'To Do', 'In Progress') |
| `Order` | `INT` | NOT NULL (Dùng để sắp xếp) |
| `ProjectId` | `BIGINT` | NOT NULL, FK -> `Projects(Id)` |
| `IsDefault` | `BIT` | NOT NULL, DEFAULT 0 (Trạng thái mặc định khi tạo task mới) |
| `IsFinal` | `BIT` | NOT NULL, DEFAULT 0 (Đánh dấu trạng thái kết thúc, ví dụ: 'Done', 'Canceled') |

---

**9. Table: `Tags`** (Các nhãn dán, tùy chỉnh theo dự án)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `Name` | `NVARCHAR(50)` | NOT NULL |
| `ProjectId` | `BIGINT` | NOT NULL, FK -> `Projects(Id)` |

---

**10. Table: `Tasks`** (Bảng trung tâm chứa thông tin công việc - **Đã cập nhật**)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `PublicId` | `UNIQUEIDENTIFIER` | NOT NULL, DEFAULT `NEWID()`, UNIQUE (Dùng cho API) |
| `TaskCode` | `VARCHAR(20)` | NOT NULL, **UNIQUE (`ProjectId`, `TaskCode`)** |
| `Title` | `NVARCHAR(500)` | NOT NULL |
| `Description` | `NVARCHAR(MAX)` | NULL |
| `StatusId` | `BIGINT` | NOT NULL, FK -> `TaskStatuses(Id)` |
| `PriorityId` | `INT` | NOT NULL, FK -> `TaskPriorities(Id)` |
| `StartDate` | `DATETIME2` | NULL |
| `DueDate` | `DATETIME2` | NULL |
| `ProjectId` | `BIGINT` | NOT NULL, FK -> `Projects(Id)` |
| `ParentTaskId` | `BIGINT` | NULL, FK -> `Tasks(Id)` (Để tạo công việc con) |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |
| `UpdatedAt` | `DATETIME2` | NULL |
| `CompletedAt` | `DATETIME2` | NULL (Ghi nhận khi `StatusId` chuyển sang trạng thái `IsFinal` = 1) |
| `IsDeleted` | `BIT` | NOT NULL, DEFAULT 0 |
| `DeletedAt` | `DATETIME2` | NULL |

***

### Phần 3: Các thực thể liên quan

**11. Table: `TaskAssignees`** (Gán người thực hiện cho công việc)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `TaskId` | `BIGINT` | COMPOSITE PK, FK -> `Tasks(Id)` |
| `UserId` | `BIGINT` | COMPOSITE PK, FK -> `Users(Id)` |
| `AssignmentType` | `INT` | NOT NULL (1 = Primary, 2 = Collaborator) |

---

**12. Table: `TaskTags`** (Bảng trung gian gán nhãn cho công việc)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `TaskId` | `BIGINT` | COMPOSITE PK, FK -> `Tasks(Id)` |
| `TagId` | `BIGINT` | COMPOSITE PK, FK -> `Tags(Id)` |

---

**13. Table: `Comments`** (Lưu trữ bình luận - **Đã cập nhật**)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `Content` | `NVARCHAR(MAX)` | NOT NULL |
| `TaskId` | `BIGINT` | NOT NULL, FK -> `Tasks(Id)` |
| `UserId` | `BIGINT` | NOT NULL, FK -> `Users(Id)` |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |
| `UpdatedAt` | `DATETIME2` | NULL |
| `IsDeleted` | `BIT` | NOT NULL, DEFAULT 0 |

---

**14. Table: `Attachments`** (Lưu trữ file đính kèm)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `ProjectId` | `BIGINT` | FK -> `Projects(Id)`, NULL |
| `TaskId` | `BIGINT` | FK -> `Tasks(Id)`, NULL |
| `FileName` | `NVARCHAR(255)` | NOT NULL |
| `FilePath` | `NVARCHAR(1024)` | NOT NULL |
| `FileSize` | `BIGINT` | NULL (Lưu dưới dạng bytes) |
| `FileType` | `NVARCHAR(100)` | NULL (Lưu MIME type, ví dụ: 'image/png') |
| `UploadedBy` | `BIGINT` | FK -> `Users(Id)` |
| `UploadedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |
| `IsDeleted` | `BIT` | NOT NULL, DEFAULT 0 |
| `DeletedAt` | `DATETIME2` | NULL |
| **Constraint** | `CHECK` | **`CHECK (ProjectId IS NOT NULL OR TaskId IS NOT NULL)`** |

***

### Phần 4: Bảng cho tính năng mở rộng

**15. Table: `ActivityLogs`** (Lịch sử thay đổi)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `UserId` | `BIGINT` | FK -> `Users(Id)` (Ai đã thực hiện) |
| `EntityType` | `VARCHAR(50)` | Ví dụ: 'TASK', 'PROJECT' |
| `EntityId` | `BIGINT` | ID của đối tượng bị thay đổi |
| `ChangeType` | `VARCHAR(100)` | Ví dụ: 'CREATE', 'UPDATE_STATUS' |
| `OldValue` | `NVARCHAR(MAX)` | NULL |
| `NewValue` | `NVARCHAR(MAX)` | NULL |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |

---

**16. Table: `Notifications`** (Thông báo cho người dùng)
| Tên cột | Kiểu dữ liệu | Ràng buộc / Ghi chú |
| :--- | :--- | :--- |
| `Id` | `BIGINT` | PRIMARY KEY, IDENTITY(1,1) |
| `RecipientUserId` | `BIGINT` | FK -> `Users(Id)` (Ai nhận thông báo) |
| `ActorUserId` | `BIGINT` | FK -> `Users(Id)` (Ai gây ra sự kiện) |
| `EntityType` | `VARCHAR(50)` | Ví dụ: 'TASK', 'COMMENT' |
| `EntityId` | `BIGINT` | ID của đối tượng liên quan |
| `NotificationType` | `VARCHAR(50)` | Ví dụ: 'ASSIGNED', 'MENTIONED' |
| `IsRead` | `BIT` | NOT NULL, DEFAULT 0 |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT `GETDATE()` |