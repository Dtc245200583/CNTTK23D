# Lộ trình đề tài 07 trong 6 tuần

- **Sinh viên:** Nguyễn Thị Quế — dtc245200583
- **Nền tảng:** .NET 8
- **Hiện trạng:** Tuần 1 hoàn thành bản API dùng bộ nhớ; Tuần 2 đã có bản lưu trữ SQLite + EF Core.

## Tổng quan

```text
Tuần 1        Tuần 2          Tuần 3           Tuần 4          Tuần 5          Tuần 6
REST/API  →  SQLite/EF Core → Phân công      → RabbitMQ     → SignalR      → Tích hợp
                              + Worker nền      + consumer      realtime       + bảo mật
```

Toàn bộ 6 tuần phát triển liên tục trên cùng solution tại `Tuan1`. Tên thư mục `Tuan1` là đường dẫn dự án hiện có, không phải nơi lưu riêng phiên bản tuần 1. Mỗi tuần cập nhật code, README và `requests.http` tại đây; không tạo các bản sao `Tuan2` đến `Tuan6`.

## Tuần 1 — REST API và Client

**Mục tiêu:** hiểu request-response, hợp đồng JSON và các mã HTTP cơ bản.

- ASP.NET Core Minimal API và Console Client dùng `HttpClient`.
- Tạo, liệt kê, lọc, phân trang và xem ticket; tra cứu ticket theo người gửi.
- Chuyển trạng thái theo luồng hợp lệ và lưu lịch sử trong bộ nhớ.
- Quan sát `201`, `400`, `404`, `409`, `422`.

**Bàn giao:** solution build được bằng .NET 8; API và Client chạy ở hai terminal; README và `requests.http`.

## Tuần 2 — Lưu trữ bền vững

**Mục tiêu:** thay dữ liệu trong RAM bằng cơ sở dữ liệu quan hệ chạy cục bộ.

- EF Core 8 + SQLite; bảng `Tickets` và `TicketChanges` có quan hệ khóa ngoại.
- Tự tạo schema khi chạy lần đầu; lưu lịch sử cùng lần ghi ticket.
- Đưa lọc và phân trang xuống truy vấn cơ sở dữ liệu.
- Dùng `Version` làm concurrency token để tránh ghi đè cập nhật mới hơn.
- Kiểm tra dữ liệu vẫn còn sau khi khởi động lại API.

**Bàn giao:** API tuần 2, file cơ sở dữ liệu được tạo tự động, endpoint kiểm tra DB và hướng dẫn chạy. Không cần Docker.

## Tuần 3 — Quy tắc phân công

**Mục tiêu:** tự chọn nhóm/người xử lý theo quy tắc nghiệp vụ đơn giản.

- Tạo `AssignmentService` với quy tắc dựa trên mức ưu tiên hoặc từ khóa chủ đề.
- Ticket mới được gán nhóm và nhân viên mặc định phù hợp.
- Ghi `TeamAssigned`/`AgentAssigned` vào lịch sử; cập nhật trạng thái `New → Assigned`.
- Tách interface dịch vụ để tuần 4 có thể gọi từ Worker mà không viết lại logic.
- Chuyển tạo schema sang EF Core migrations để quản lý thay đổi DB.

**Bàn giao:** bảng quy tắc phân công, test tình huống cho từng nhánh và lịch sử thể hiện người/nhóm được gán.

## Tuần 4 — RabbitMQ và Assignment Worker

**Mục tiêu:** chuyển phân công sang xử lý bất đồng bộ bằng queue.

- API ghi ticket trước rồi phát message `TicketCreated` đến RabbitMQ.
- Tạo Worker chạy độc lập để đọc queue và gọi quy tắc tuần 3.
- Cấu hình durable queue, acknowledgement, retry giới hạn và dead-letter queue.
- Xử lý trùng message an toàn để không gán/lưu lịch sử hai lần.
- Có health/log để nhận biết RabbitMQ hoặc Worker đang dừng.

**Bàn giao:** API và Worker là hai tiến trình; một ticket mới được xử lý dù Client không chờ Worker hoàn tất. RabbitMQ chạy bằng Docker Compose nếu máy có Docker.

## Tuần 5 — Thông báo realtime bằng SignalR

**Mục tiêu:** báo cho Client khi ticket được gán hoặc đổi trạng thái.

- Thêm `NotificationHub` vào API hoặc tạo Notification Service theo mức độ triển khai.
- Client đăng ký vào nhóm theo `RequesterId` và/hoặc `TicketId`.
- Phát `TicketAssigned` và `TicketStatusChanged` sau khi thay đổi đã được lưu.
- Worker gửi sự kiện qua event/queue để Notification Service phát đến đúng nhóm.
- Khi Client mất kết nối, có thể tải trạng thái mới bằng REST API.

**Bàn giao:** demo hai Client; một bên cập nhật ticket, bên liên quan nhận thông báo mà không cần polling.

## Tuần 6 — Bảo mật, tích hợp và hoàn thiện

**Mục tiêu:** ghép các thành phần thành bản demo có thể cài đặt và trình bày.

- Thêm xác thực JWT và quyền cơ bản: khách hàng chỉ xem ticket của mình; nhân viên xử lý ticket được phân công.
- Chuyển SQLite sang PostgreSQL nếu môi trường có DB/Docker; nếu không, giữ cấu hình SQLite để demo .NET 8 cục bộ.
- Hoàn thiện cấu hình qua environment variables; không commit mật khẩu/secret.
- Chạy kiểm tra luồng đầu-cuối: tạo → phân công → thông báo → đổi trạng thái → đọc lịch sử.
- Viết hướng dẫn chạy, sơ đồ kiến trúc, API mẫu, ảnh demo và các giới hạn đã biết.

**Bàn giao:** solution cuối, cấu hình mẫu, tài liệu cài đặt và kịch bản demo. Không đưa `bin`, `obj`, file DB hoặc secret lên Git.

## Tiêu chí hoàn thành chung

- Có thể build bằng .NET 8 SDK.
- Mỗi dịch vụ có trách nhiệm và cấu hình riêng; Client chỉ giao tiếp qua HTTP/SignalR, không tham chiếu assembly nội bộ của API.
- Lịch sử lưu được thay đổi trạng thái và người/nhóm xử lý.
- Lỗi kết nối DB/queue được ghi log rõ; không báo thành công giả khi thao tác chưa lưu.
- Mỗi tuần có README ghi phạm vi, cách chạy và cách kiểm tra thủ công.
