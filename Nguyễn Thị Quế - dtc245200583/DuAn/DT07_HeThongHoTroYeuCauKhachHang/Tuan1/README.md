# DuAn tuần 2 — Đề tài 07: Hệ thống hỗ trợ yêu cầu khách hàng

- **Sinh viên:** Nguyễn Thị Quế — dtc245200583
- **Lớp:** CNTT K23D
- **Nền tảng:** .NET 8
- **Lưu trữ:** SQLite với Entity Framework Core 8

## 1. Tiến độ dự án

Tuần 1 xây API REST và Console Client; dữ liệu ban đầu được lưu trong bộ nhớ. Sang tuần 2, dự án tiếp tục ngay trên solution này: thay `TicketStore` bằng SQLite để ticket và lịch sử thay đổi vẫn còn sau khi dừng API. Hợp đồng HTTP và Client được giữ lại.

```text
Support.Client --HTTP/JSON--> Support.Api --> TicketRepository --> EF Core --> SQLite
```

SQLite không cần chạy máy chủ hoặc Docker. Cách này giúp dự án chạy được trên máy chỉ cài .NET 8. Khi học đến triển khai trên máy chủ, có thể đổi provider sang PostgreSQL mà không đổi API bên ngoài.

## 2. Phạm vi hiện tại — hoàn thành tuần 2

- Lưu ticket trong bảng `Tickets`, khóa chính `TicketNumber` tự tăng; `Id` là GUID duy nhất dùng trên API.
- Lưu từng thay đổi trong bảng `TicketChanges`, có khóa ngoại về ticket và xóa lịch sử cùng ticket nếu ticket bị xóa ở giai đoạn sau.
- Tạo ticket và bản ghi lịch sử `TicketCreated` trong cùng lần `SaveChanges`.
- Truy vấn, lọc và phân trang trực tiếp ở cơ sở dữ liệu.
- Cập nhật trạng thái kèm lịch sử trong một lần lưu. Trường `Version` là concurrency token; nếu hai yêu cầu cùng cập nhật một phiên bản thì yêu cầu đến sau nhận `409 Conflict`.
- Tự tạo file và bảng dữ liệu khi API khởi động lần đầu.
- Thêm `GET /health/database` để kiểm tra kết nối SQLite.

## 3. Cấu trúc dữ liệu

```text
Tickets
  TicketNumber (PK, tự tăng)
  Id (GUID, unique)
  RequesterId, RequesterName, Subject, Description
  Priority, Status, Team, Assignee
  CreatedAt, UpdatedAt, Version

TicketChanges
  Id (PK)
  TicketNumber (FK -> Tickets.TicketNumber)
  ActorId, Action, FieldName, OldValue, NewValue, Reason, OccurredAt
```

Các truy vấn danh sách có index theo người gửi và trạng thái. Mỗi ticket có nhiều bản ghi lịch sử. Enum `Priority` và `Status` được lưu dưới dạng số trong SQLite, nhưng API tiếp tục nhận/trả enum dạng chuỗi.

## 4. API

| Method | Path | Mô tả |
|---|---|---|
| GET | `/` | Thông tin API và provider lưu trữ. |
| GET | `/health/database` | Kiểm tra kết nối SQLite. |
| POST | `/tickets` | Tạo ticket và lịch sử ban đầu; trả `201 Created`. |
| GET | `/tickets` | Lọc theo trạng thái, ưu tiên, từ khóa; phân trang. |
| GET | `/tickets/{id}` | Chi tiết ticket và lịch sử. |
| GET | `/users/{userId}/tickets` | Danh sách ticket của người gửi. |
| GET | `/tickets/{id}/history` | Lịch sử thay đổi. |
| PATCH | `/tickets/{id}/status` | Đổi trạng thái theo luồng hợp lệ, kiểm tra `ExpectedVersion`. |

Mã lỗi chính: `400` dữ liệu sai, `404` không tìm thấy, `409` phiên bản đã cũ, `422` chuyển trạng thái không hợp lệ.

## 5. Cách chạy

Cần .NET 8 SDK. Không cần Docker, PostgreSQL hoặc cài công cụ migration.

Mở terminal tại thư mục `Tuan1` (đây là thư mục dự án liên tục qua các tuần):

```powershell
dotnet restore SupportSystem.sln
dotnet build SupportSystem.sln
```

Terminal 1 — chạy API:

```powershell
dotnet run --project src/Support.Api --urls http://localhost:5000
```

Terminal 2 — chạy Client:

```powershell
dotnet run --project src/Support.Client -- http://localhost:5000
```

File dữ liệu được tạo ở `src/Support.Api/app_data/support-week2.db`. Thư mục `app_data` bị `.gitignore` bỏ qua để không đẩy dữ liệu máy cá nhân lên GitHub. Dừng rồi chạy lại API sẽ vẫn đọc được ticket đã tạo.

Có thể gửi từng request trong `requests.http` bằng REST Client của VS Code. Gọi `GET /health/database` để kiểm tra provider trước khi tạo ticket.

## 6. Cách tự kiểm tra hành vi tuần 2

1. Khởi động API, tạo một ticket và ghi lại `id` trả về.
2. Dừng API rồi khởi động lại; gọi `GET /tickets/{id}`. Ticket vẫn còn vì đã lưu vào file SQLite.
3. Gọi `GET /tickets/{id}/history`; phải có sự kiện `TicketCreated`.
4. Đổi trạng thái với `expectedVersion: 1`; response thành công có `version: 2` và lịch sử `StatusChanged`.
5. Gửi lại cập nhật với `expectedVersion: 1`; nhận `409 Conflict`.
6. Thử chuyển trạng thái bỏ qua bước (ví dụ `New` thẳng sang `Resolved`); nhận `422 Unprocessable Entity`.

Đây là các bước kiểm tra thủ công và kết quả mong đợi, không phải log chạy thử được ghi sẵn.

## 7. Giới hạn và bước tiếp theo

- Tuần 2 chọn SQLite làm cơ sở dữ liệu quan hệ chạy cục bộ. Worker, RabbitMQ, PostgreSQL, SignalR và xác thực chưa thuộc phạm vi tuần này.
- Schema hiện được tạo bằng `EnsureCreatedAsync` để thao tác đơn giản. Khi cần thay đổi schema có quản lý phiên bản, tuần sau nên chuyển sang EF Core migrations.
- SQLite phù hợp cho demo một máy. Khi có nhiều instance API cùng ghi dữ liệu, chuyển sang PostgreSQL.

## 8. Khác biệt với tuần 1

| Tuần 1 | Tuần 2 |
|---|---|
| `TicketStore` giữ dữ liệu trong RAM | `TicketRepository` dùng EF Core và SQLite |
| Ticket mất sau khi dừng API | Ticket còn sau khi khởi động lại API |
| Lọc/phân trang trong bộ nhớ | Lọc/phân trang bằng truy vấn DB |
| Khóa đồng bộ trong một tiến trình | Concurrency token `Version` ở DB |

Tuần 1 và tuần 2 là các mốc phát triển của cùng solution trong thư mục `Tuan1`; trạng thái code hiện tại là phiên bản tuần 2. Không tạo bản sao source theo từng tuần và không chép database phát sinh vào Git.
