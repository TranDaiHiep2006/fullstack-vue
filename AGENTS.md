# AGENTS.md — Quy tắc làm việc dài hạn cho dự án Thư viện Đại học Đại Nam

> File tạm thời phục vụ AI/developer trong lúc phát triển, **sẽ bị xóa ở phase cleanup cuối** trước khi nộp bài (cùng `CONTEXT.md`, `prompt.md`, `REPORT.md`). Không xóa trong các phase trung gian.

## 1. Thứ tự đọc bắt buộc đầu mỗi phase

1. `AGENTS.md` (file này) → 2. `CONTEXT.md` (trạng thái hiện tại) → 3. `prompt.md` (yêu cầu phase hiện tại) → chỉ đọc code/docs liên quan khi cần. Không quét toàn bộ repo khi `CONTEXT.md` đã tóm tắt.

## 2. Sản phẩm & chức năng bắt buộc (đề tài 20)

Website quản lý thư viện trường đại học. Chức năng lõi: (1) tìm kiếm/duyệt sách, (2) đăng ký mượn sách, (3) xử lý mượn/trả, (4) tính phí phạt quá hạn. Các phase sau: đặt trước (reservation), import Excel, báo cáo nâng cao, quản lý người dùng mở rộng — chỉ làm khi `prompt.md` của phase đó yêu cầu; **không giả lập tính năng chưa làm** (không nút bấm chết, không dữ liệu mẫu giả dạng thật).

## 3. Kiến trúc & ranh giới

- `frontend/` — Vue 3 + Vite + Vue Router + Pinia + Axios + Vuetify 4. Chỉ gọi API qua HTTP/JSON, **không bao giờ truy cập database trực tiếp**.
- `backend/LibrarySystem.Api/` — ASP.NET Core 8 Web API, EF Core 8, SQL Server. Mọi nghiệp vụ, kiểm tra quyền và validate nằm ở server.
- API chạy cổng `5080`, front-end dev cổng `5173`. CORS chỉ cho origin front-end cấu hình trong `appsettings.Development.json`.
- JWT Bearer (8h). Response lỗi thống nhất `{code, message, details}`; `code` ổn định dạng `SCREAMING_SNAKE_CASE`, `message` tiếng Việt an toàn cho client. **Không bao giờ lộ exception message/stack nội bộ ra API** — log phía server, trả mã ổn định.
- JSON giữ nguyên PascalCase (quy ước P1) — nếu đổi camelCase phải đổi đồng bộ front-end + docs + test.

## 4. Vai trò & phân quyền

- `Student`: tìm sách, đăng ký mượn, hủy đăng ký chờ duyệt, gia hạn, xem phiếu mượn/phạt/thông báo **của chính mình**. Không được gọi endpoint nhân viên.
- `Librarian`: duyệt/từ chối đăng ký, xác nhận lấy sách, xử lý trả, ghi nhận đóng phạt, quản lý sách/bản sao, xem dashboard.
- `Admin`: toàn quyền Librarian + xóa đầu sách, **duyệt miễn phạt (waive)** (quy định P2), xem dashboard.
- Server luôn kiểm tra role **và** ownership (sinh viên chỉ thấy dữ liệu của mình).

## 5. Nghiệp vị mượn/trả (invariants — xem chi tiết trong CONTEXT.md)

- Mọi ngưỡng (số cuốn tối đa, hạn mượn, gia hạn, cửa sổ lấy sách, đơn giá phạt, chặn mượn) đọc từ `LoanRule` trong DB. Mặc định: tối đa 5 cuốn, 14 ngày, gia hạn 1 lần +7 ngày, cửa sổ lấy sách 48h, phạt 5.000đ/ngày/cuốn, chặn khi quá hạn/phạt chưa đóng.
- State machine phiếu: `PendingApproval → ApprovedWaitingPickup → Borrowed → Returned`; nhánh phụ `Rejected`, `Cancelled` (hủy/quá hạn lấy sách). Quá hạn **được suy ra** từ `Borrowed` + hạn trả trong quá khứ ở tầng hiển thị/đếm (trừ dữ liệu seed P1 lưu trữ `Overdue` — backend chuẩn hóa khi xử lý).
- Bản sao: chỉ gán bản sao cụ thể khi **duyệt** (→`Reserved`), lấy sách →`Borrowed`, trả →`Available` (trừ hư hỏng/cần sửa/mất), hủy/từ chối/hết hạn lấy → về `Available`.
- Phạt: số ngày quá hạn tính theo **ngày lịch Việt Nam** (trả trong ngày hạn trả = 0 ngày); tiền phạt = ngày × đơn giá tại thời điểm trả, lưu `DailyRate` + `Amount` trên bản ghi `Fine` để không đổi lịch sử khi đổi rule.
- Mọi chuyển trạng thái (duyệt, lấy, trả, hủy, gia hạn, đóng/miễn phạt) chạy trong **transaction**; duyệt dùng conditional update chống gán trùng bản sao cuối cùng; gọi lại thao tác không tạo trùng phiếu/phạt/thông báo (idempotent ở điểm trả sách).
- Mỗi sự kiện quan trọng ghi `AuditLog` và tạo `Notification` cho sinh viên liên quan.

## 6. Quy ước code

- Code đọc được, format rõ ràng: **không nén một file thành dòng dài**; controller tách theo resource, DTO theo khu vực, service chứa nghiệp vụ (`Services/LoanService.cs`).
- DTO cho request/response; không lộ `PasswordHash`. Validate + authorize phía server là nguồn sự thật (UI validate chỉ để trải nghiệm).
- Không dùng `prompt()`/`alert()` cho luồng chính — dùng dialog Vuetify.
- Không commit secret, `appsettings.Development.json`, build output, `node_modules`, file DB, log tạm, đường dẫn máy. Chỉ commit `appsettings.example.json` làm mẫu.
- UI tiếng Việt, ngày `dd/MM/yyyy`, tiền `15.000đ`, màu trạng thái ngữ nghĩa, bảng mật độ vừa, layout full-height. Không dashboard trang trí giả số liệu.

## 7. Kiểm chứng bắt buộc trước khi báo cáo xong

Build backend + frontend; chạy cả hai; gọi HTTP thật kiểm tra chuyển trạng thái + phân quyền + tính phạt + tính nhất quán bản sao; kiểm tra màn hình chính bằng trình duyệt thật và lưu screenshot vào `docs/screenshots/p<n>/`; báo cáo chỉ ghi điều đã chạy thật, nêu rõ phần bị chặn/chưa kiểm chứng. Dữ liệu test phải dọn sạch hoặc đặt tên rõ ràng rồi xóa.

## 8. Git workflow

- Một phase = một commit rõ ràng trên nhánh `main` (message theo mẫu trong `prompt.md` của phase), kèm `AGENTS.md`, `CONTEXT.md`, `prompt.md`, `REPORT.md` và docs/screenshots.
- Cập nhật `CONTEXT.md` + viết `REPORT.md` đầy đủ các mục theo `prompt.md` **trước** khi commit.
- Push lên GitHub. **Không amend commit đã push, không force-push.**
- Phase cleanup cuối (sau khi sản phẩm hoàn thiện và kiểm chứng): xóa `AGENTS.md`, `CONTEXT.md`, `prompt.md`, `REPORT.md` khỏi repo trước khi nộp.

## 9. Tài khoản demo & cách chạy

Xem `CONTEXT.md` (mục Demo accounts / Run commands) — nguồn duy nhất, không chép lệch ở nơi khác.

## 10. Ngôn ngữ giao tiếp với chủ repo (bổ sung ở P4)

- Mọi tin nhắn chat, tiến độ, tóm tắt background-task và câu trả lời cuối gửi chủ repo đều bằng **tiếng Anh**. Không chuyển sang tiếng Trung/Việt trong chat, kể cả khi tool output, comment code hay UI dùng ngôn ngữ khác.
- UI sản phẩm vẫn tiếng Việt; error message hướng người dùng trong app vẫn tiếng Việt. Quy tắc tiếng Anh chỉ áp cho giao tiếp agent → chủ repo.
- Không kết thúc bằng thông báo ngắn kiểu “task finished, no further action needed”. Câu trả lời cuối mỗi phase phải là bản tóm tắt hoàn thành chi tiết bằng tiếng Anh (trạng thái phase, tính năng, lỗi phase trước đã sửa, kiểm chứng đã chạy thật, screenshots kèm kích thước thật, counts dữ liệu demo, giới hạn đã biết, commit hash + kết quả push, phase tiếp theo khuyến nghị), sau đó dán toàn bộ `REPORT.md`.
