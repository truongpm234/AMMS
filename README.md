# AMMS — Backend (MES cho xưởng in & hộp giấy)

Hệ thống MES (Manufacturing Execution System) cho Công ty TNHH Dịch vụ Thương mại In và Bao bì Đại Phúc Hải.

> 🌐 Live: https://daiphuchai.vercel.app
> 🔌 **Swagger (chạy thật): `http://localhost:5233/swagger`** — nguồn sự thật về endpoint.
> 📘 Hướng dẫn tích hợp FE / Mobile: xem **mục 5** bên dưới (luồng cọc, `reason`, SignalR).

---

## 1. Tech stack

| Thành phần | Công nghệ |
|---|---|
| Runtime | .NET 8, ASP.NET Core Web API |
| Database | PostgreSQL (Supabase), schema `AMMS_DB`, 31 bảng |
| ORM | EF Core 8 + Npgsql |
| Auth | JWT Bearer |
| Realtime | SignalR (`/hubs/realtime`) |
| Background jobs | Hangfire (PostgreSQL storage) |
| Email | **Resend** |
| File storage | Cloudinary |
| Thanh toán | PayOS |
| Google Login | Google OAuth 2.0 |
| Test | xUnit + Moq (22 test) |

### Kiến trúc layer

```
AMMS.API            Controllers · Jobs · Middleware · Program.cs
AMMS.Application    Services · Helpers
AMMS.Infrastructure Repositories · Entities · DBContext
AMMS.Shared         DTOs · Enums · Constants
AMMS.Tests          Unit tests
```

> Không viết LINQ/EF trong Service hay Controller. `AppDbContext` chỉ dùng trong `Infrastructure/Repositories`.

---

## 2. Tính năng chính

### 1. Báo giá tự động
- Tính giá theo thông số thiết kế và loại sản phẩm
- Kiểm tra tồn kho, bóc tách vật tư, gợi ý mua hàng

### 2. Duyệt đơn nhiều cấp
- Tư vấn → Trưởng phòng kế hoạch → Ban giám đốc

### 3. Lập lịch & ghép nhóm sản xuất
- **Lập lịch**: tính theo năng lực máy, giờ hành chính, nghỉ trưa, ngày lễ
- **Ghép nhóm**: thuật toán tham lam tối thiểu chi phí setup, đọc cấu hình từ DB

### 4. Thực thi sản xuất
- Mobile app + QR code cho tổ trưởng
- Quản lý tiến độ từng công đoạn: Ralo → Cắt → In → Phủ → Cán → Bồi → Bế → Dứt → Dán
- Xử lý sản phẩm dư nhập kho

### 5. Thông báo & realtime
- SignalR đẩy trạng thái đơn/máy/cảnh báo
- Email giao dịch qua **Resend**
- OTP qua **email** (không dùng SMS)
- 6 background job tự động (auto-start SX, auto-huỷ đơn, dọn audit log...)

### 6. Audit log
- Tự ghi mọi thao tác ghi dữ liệu (POST/PUT/DELETE)
- Mask password/token/otp
- Lưu 365 ngày

---

## 3. Chạy local

### Yêu cầu
- .NET 8 SDK
- (Tuỳ chọn) Docker

### Các bước

```bash
git clone https://github.com/truongpm234/AMMS.git
cd AMMS
```

Cấu hình `AMMS.API/appsettings.json`:
- `ConnectionStrings:DefaultConnection` — PostgreSQL
- `Jwt:Key` — chuỗi ngẫu nhiên ≥ 32 ký tự
- `Resend:ApiKey`, `Resend:FromEmail`
- `Cloudinary:*`, `PayOS:*`

Chạy:
```bash
dotnet run --project AMMS.API
```

- API: http://localhost:5233
- Swagger: http://localhost:5233/swagger
- Health: http://localhost:5233/health
- Hangfire (admin): http://localhost:5233/hangfire

### Khởi tạo database
Dự án **không dùng EF Migrations**. Schema `AMMS_DB` được tạo sẵn. Script bổ sung nằm trong `sql/`:

| File | Mục đích |
|---|---|
| `sql/audit_log.sql` | Tạo bảng `audit_log` (chạy 1 lần) |
| `sql/audit_log_cleanup.sql` | Xoá bản ghi audit chứa dữ liệu nhạy cảm |

---

## 4. Bảng điểm demo

### Website
| Role | Username | Password |
|---|---|---|
| Admin | `admin` | `1` |
| Production Manager | `production manager` | `1` |
| General Manager | `general manager` | `1` |
| Consultant | `consultant` | `1` |
| Manager | `manager` | `1` |
| Customer | `mtrg234` | `1` |

### Mobile app (tổ trưởng)
| Role | Username | Password |
|---|---|---|
| Staff Ralo | `staff ralo` | `1` |
| Staff Cat | `staff cat` | `1` |
| Staff In | `staff in` | `1` |
| Staff Phu | `staff phu` | `1` |
| Staff Can | `staff can` | `1` |
| Staff Boi | `staff boi` | `1` |
| Staff Be | `staff be` | `1` |
| Staff Dut | `staff dut` | `1` |
| Staff Dan | `staff dan` | `1` |

APK: [Download](https://drive.google.com/file/d/1PmFxWP1O4I2V0M8fo4nqTqgOnuhA1JmN/view?usp=sharing)

> Mobile phải đi đúng thứ tự: Ralo → Cắt → In → Phủ → Cán → Bồi → Bế → Dứt → Dán

---

## 5. Dành cho FE / Mobile

**Nguồn sự thật là code trong repo này** (`AMMS.API/Controllers`, `AMMS.Shared/DTOs`) và
swagger chạy thật ở `http://localhost:5233/swagger`. Tài liệu `.md` riêng đã được gộp vào README
này để tránh lệch pha với code.

### Luồng đặt cọc (PayOS) — quan trọng

1. BE gửi email báo giá, link là **`{FE_BASE}/checkout/{orderRequestId}`** — chỉ path segment,
   **không có** query string, **không có** `token` (`DealService.cs:152`).
2. FE gọi `GET /api/Requests/{request_id}/active-deposit-info` → nhận `can_deposit`, `reason`,
   `estimate_id`, `deposit_amount`, `quote_expires_at`, `active_estimate_count`.
3. Nếu `can_deposit === true`, gọi
   **`GET /api/Requests/payos-deposit/{request_id}?estimate_id={estimate_id}`**
   (`estimate_id` **bắt buộc**) → nhận `checkoutUrl` → redirect sang PayOS.
4. PayOS redirect về `/api/Requests/payos/return` hoặc `/api/Requests/payos/cancel`.
5. FE polling `GET /api/Requests/payos/status-by-request-id?orderRequestId=&orderCode=`.

> ⛔ `GET /api/Requests/accept-pay` vẫn tồn tại (302 → PayOS) nhưng tham số `token` là
> **deprecated — BE không đọc giá trị này, không có định dạng nào được định nghĩa.**

#### Ý nghĩa `reason` của `active-deposit-info`

Thứ tự xét: dòng nào khớp trước thì dừng. Dùng `reason` để i18n, đừng dùng `message` raw.

| `reason` | Điều kiện | `can_deposit` |
|---|---|---|
| `not_active_estimate` | không có `cost_estimate` nào `is_active = true` | `false` |
| `request_rejected` | `process_status = Rejected` | `false` |
| `request_cancelled` | `process_status = Cancel` / `Cancelled` | `false` |
| `wrong_status` | mọi trạng thái **không thuộc** `{Verified, Waiting, Accepted}` (gồm `Pending`, `PendingPaid`, `Paid`, `Processing`, `InProcessing`, `Importing`, `Scheduled`, `Delivery`, `Completed`, `Finished`) | `false` |
| `quote_not_initialized` | `quote_expires_at == null` | `false` |
| `quote_expired` | `now > quote_expires_at` | `false` |
| `null` | `Verified`/`Waiting`/`Accepted` + còn hạn | **`true`** |

Bất biến cần nhớ:
- `quote_expires_at == null` ⟹ `can_deposit == false` **luôn luôn**.
- `quote_expires_at = verified_at + 7 ngày`.
- JSON trả về **giờ VN không kèm offset** (`"2026-12-02T10:30:00"`) — `NullableDateTimeConverter`
  gọi `Utf8JsonWriter.WriteStringValue(DateTime)`, hàm này không phát `Z` hay `+07:00`.
  Khi parse ở client, nếu chuỗi không có `Z`/offset thì phải coi là UTC+7.
- `active_estimate_count > 1` ⇒ dữ liệu lệch (DB không có unique constraint). BE đã chọn bản
  `estimate_id` lớn nhất; dùng biến đếm này để cảnh báo.
- `active-deposit-info` **không bị rate limit** (chỉ policy `otp` và `auth` tồn tại). Nhưng nên
  gọi lại ngay trước `payos-deposit` để tránh khách bấm nút khi báo giá vừa hết hạn.

### SignalR

Hub: `/hubs/realtime?access_token=<jwt>`. Method đúng là **`JoinByRole(string role)`** —
**không có** `JoinRole`. Gọi sai tên sẽ ném "Method does not exist" và mất toàn bộ notification
theo role.

### Các điểm quan trọng


```
BASE URL : http://localhost:5233
AUTH     : Bearer JWT, claim roleid 1..6
           1=admin  2=consultant  3=manager
           4=warehouse  5=customer  6=staff
PUBLIC   : /login, /register, /forgot-password, /reset-password,
           /api/Otps/*, /api/Lookups/send-otp,
           /api/Payments/receipt/*, /api/payos/webhook, /health
ERROR    : ProblemDetails { status, title, detail, error_code, trace_id }
OTP      : Email OTP qua Resend (dùng { email }, không dùng SĐT)
REALTIME : SignalR /hubs/realtime?access_token=<jwt>
```

---

## 6. Cấu trúc thư mục

```
AMMS/
├── AMMS.API/
│   ├── Controllers/        23 controller
│   ├── Jobs/               6 recurring + 2 hosted service
│   ├── Infrastructure/     Exception handler, Audit middleware, Hangfire filter
│   ├── appsettings.json    Config (không commit — chứa secret)
│   └── Program.cs          DI + middleware pipeline
├── AMMS.Application/
│   ├── Services/           Nghiệp vụ
│   ├── Helpers/            WorkCalendar, GreedyGroupFormation...
│   └── Interfaces/
├── AMMS.Infrastructure/
│   ├── Repositories/       Toàn bộ LINQ/EF
│   ├── Entities/           31 entity
│   └── DBContext/
├── AMMS.Shared/
│   └── DTOs/
├── AMMS.Tests/             23 unit test
├── sql/                    Script bổ sung DB
└── flow.png                Sơ đồ luồng nghiệp vụ
```

---

## 7. Kiểm thử

```bash
dotnet test AMMS.Tests/AMMS.Tests.csproj
```

Phạm vi hiện tại: `GreedyGroupFormationHelper`, `WorkCalendar`, `GroupingConfig`,
`PayOsReturnDecision`.

---

## 8. Ghi chú vận hành

- **Không chạy `dotnet ef migrations add`** — dự án không dùng migration, EF sẽ sinh script tạo lại 31 bảng.
- `appsettings.json` nằm trong `.gitignore` (chứa secret). Khi deploy phải set **biến môi trường** với dấu `__` thay `:`.
- Hangfire dashboard chỉ admin truy cập được.
- Audit log tự xoá sau 365 ngày (`AuditLog:RetentionDays`).

---

*Đồ án SEP490 — FPT University.*
