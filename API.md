Chắc chắn rồi. Dưới đây là danh sách cuối cùng và đầy đủ tất cả các API endpoint cho hệ thống quản lý công việc của bạn.

---
### ## Phần 1: Xác thực & Quản lý Tài khoản
*Các endpoint quản lý tài khoản, đăng nhập, đăng ký và thông tin cá nhân.*

| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Đăng ký tài khoản người dùng mới. |
| `POST` | `/api/auth/login` | Đăng nhập và nhận về JWT token. |
| `POST` | `/api/auth/forgot-password` | Yêu cầu khôi phục mật khẩu qua email. |
| `POST` | `/api/auth/reset-password` | Đặt lại mật khẩu bằng token đã nhận. |
| `GET` | `/api/users/me` | Lấy thông tin chi tiết của người dùng đang đăng nhập. |
| `PUT` | `/api/users/me` | Cập nhật thông tin cá nhân (UserName và FullName) |
| `POST` | `/api/users/me/change-password` | Đổi mật khẩu cho người dùng hiện tại. |
| `POST` | `/api/users/me/avatar` | Upload hoặc thay đổi ảnh đại diện. |
| `DELETE` | `/api/users/me/avatar` | Xóa ảnh đại diện hiện tại. |

---
### ## Phần 2: Tương tác Người dùng Chính
*Các chức năng cốt lõi mà người dùng sẽ tương tác hàng ngày.*

#### **Bảng điều khiển (Dashboard)**
| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/dashboard/my-summary` | Lấy dữ liệu tổng hợp cho người dùng (task sắp hết hạn, quá hạn...). |
| `GET` | `/api/projects/{projectPublicId}/dashboard` | Lấy dữ liệu tổng quan cho một dự án. |

#### **Dự án & Thành viên**
| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/projects` | Lấy danh sách các dự án mà người dùng là thành viên. |
| `POST` | `/api/projects` | Tạo một dự án mới. |
| `GET` | `/api/projects/{projectPublicId}` | Lấy thông tin chi tiết của một dự án. |
| `PUT` | `/api/projects/{projectPublicId}` | Cập nhật thông tin dự án. |
| `DELETE` | `/api/projects/{projectPublicId}` | Xóa mềm một dự án. |
| `GET` | `/api/projects/{projectPublicId}/members` | Lấy danh sách thành viên của một dự án. |
| `POST` | `/api/projects/{projectPublicId}/members` | Thêm một thành viên mới vào dự án. |
| `PUT` | `/api/projects/{projectPublicId}/members/{userPublicId}` | Cập nhật vai trò của một thành viên. |
| `DELETE` | `/api/projects/{projectPublicId}/members/{userPublicId}` | Xóa một thành viên khỏi dự án. |

#### **Công việc & Các tài nguyên liên quan**
| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/projects/{projectPublicId}/tasks` | Lấy danh sách công việc của một dự án. |
| `POST` | `/api/projects/{projectPublicId}/tasks` | Tạo một công việc mới trong dự án. |
| `GET` | `/api/tasks/{taskPublicId}` | Lấy thông tin chi tiết một công việc. |
| `PUT` | `/api/tasks/{taskPublicId}` | Cập nhật toàn bộ thông tin công việc. |
| `PATCH` | `/api/tasks/{taskPublicId}` | Cập nhật một phần thông tin công việc. |
| `DELETE` | `/api/tasks/{taskPublicId}` | Xóa mềm một công việc. |
| `POST` | `/api/tasks/{taskPublicId}/assignees` | Gán một người dùng vào công việc. |
| `DELETE` | `/api/tasks/{taskPublicId}/assignees/{userPublicId}` | Bỏ gán một người dùng khỏi công việc. |
| `GET` | `/api/tasks/{taskPublicId}/comments` | Lấy danh sách bình luận của một công việc. |
| `POST` | `/api/tasks/{taskPublicId}/comments` | Thêm một bình luận mới vào công việc. |
| `PUT` | `/api/comments/{commentId}` | Sửa bình luận. |
| `DELETE` | `/api/comments/{commentId}` | Xóa bình luận. |
| `GET` | `/api/tasks/{taskPublicId}/attachments` | Lấy danh sách file đính kèm của công việc. |
| `POST` | `/api/tasks/{taskPublicId}/attachments` | Upload file đính kèm cho công việc. |
| `GET` | `/api/attachments/{attachmentId}/download` | Tải về một file đính kèm. |
| `DELETE` | `/api/attachments/{attachmentId}` | Xóa một file đính kèm. |
| `POST` | `/api/tasks/{taskPublicId}/tags/{tagId}` | Gán một nhãn (tag) vào công việc. |
| `DELETE` | `/api/tasks/{taskPublicId}/tags/{tagId}` | Gỡ một nhãn khỏi công việc. |
| `GET` | `/api/tasks/{taskPublicId}/activity-logs` | Lấy lịch sử hoạt động của một công việc. |

---
### ## Phần 3: Dữ liệu Phụ & Cài đặt Dự án
*Các endpoint để quản lý cài đặt riêng và lấy dữ liệu dùng chung.*

| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/lookup/task-priorities` | Lấy danh sách các độ ưu tiên (High, Medium...). |
| `GET` | `/api/lookup/roles` | Lấy danh sách các vai trò có thể gán trong dự án. |
| `GET` | `/api/projects/{projectPublicId}/statuses` | Lấy danh sách các trạng thái của dự án. |
| `POST` | `/api/projects/{projectPublicId}/statuses` | Tạo một trạng thái mới cho dự án. |
| `PUT` | `/api/projects/{projectPublicId}/statuses/{statusId}` | Cập nhật một trạng thái. |
| `DELETE` | `/api/projects/{projectPublicId}/statuses/{statusId}` | Xóa một trạng thái. |
| `GET` | `/api/projects/{projectPublicId}/tags` | Lấy danh sách các nhãn của dự án. |
| `POST` | `/api/projects/{projectPublicId}/tags` | Tạo một nhãn mới cho dự án. |
| `PUT` | `/api/projects/{projectPublicId}/tags/{tagId}` | Cập nhật một nhãn. |
| `DELETE` | `/api/projects/{projectPublicId}/tags/{tagId}` | Xóa một nhãn. |

---
### ## Phần 4: Tính năng Mở rộng & Tiện ích
*Các endpoint cung cấp tính năng nâng cao và tiện ích.*

| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/notifications` | Lấy danh sách thông báo cho người dùng hiện tại. |
| `POST` | `/api/notifications/mark-all-as-read` | Đánh dấu tất cả thông báo là đã đọc. |
| `POST` | `/api/notifications/{notificationId}/mark-as-read` | Đánh dấu một thông báo là đã đọc. |
| `GET` | `/api/search?q={keyword}` | Tìm kiếm toàn cục (task, project, comment...). |
| `GET` | `/api/users/search?query=...` | Tìm kiếm người dùng theo email/tên để mời vào dự án. |
| `POST` | `/api/tasks/bulk-update` | Cập nhật hàng loạt công việc. |
| `POST` | `/api/tasks/bulk-delete` | Xóa hàng loạt công việc. |

---
### ## Phần 5: Quản trị Hệ thống
*Các endpoint dành riêng cho quản trị viên cấp cao nhất.*

| Phương thức | Endpoint | Mô tả |
| :--- | :--- | :--- |
| `GET` | `/api/admin/users` | Lấy danh sách tất cả người dùng trong hệ thống. |
| `PUT` | `/api/admin/users/{userPublicId}/status` | Vô hiệu hóa hoặc kích hoạt một tài khoản người dùng. |
| `GET` | `/api/admin/roles` | Lấy danh sách tất cả vai trò hệ thống. |
| `GET` | `/api/admin/permissions` | Lấy danh sách tất cả quyền hạn. |
| `POST` | `/api/admin/roles/{roleId}/permissions` | Gán một quyền cho một vai trò. |
| `DELETE` | `/api/admin/roles/{roleId}/permissions/{permissionId}` | Thu hồi một quyền khỏi vai trò. |
| `GET` | `/api/admin/activity-logs` | Xem lịch sử hoạt động toàn bộ hệ thống. |