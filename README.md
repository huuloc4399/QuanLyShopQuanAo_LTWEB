# Website Quản Lý & Kinh Doanh Quần Áo (HUIT Uniform & Workwear)

Đồ án môn học **Lập Trình Web** — Trường Đại học Công Thương TP.HCM (HUIT).

---

## 1. Công nghệ sử dụng
- **Backend:** ASP.NET Core 8.0 MVC (C#)
- **ORM & Cơ sở dữ liệu:** Entity Framework Core 8.0, Microsoft SQL Server (LocalDB / SQL Server 2019+) với thiết kế **29 bảng** chuẩn hóa.
- **Frontend:** Razor Views, Bootstrap 5, Bootstrap Icons.
- **Bảo mật:** Cookie Authentication, phân quyền vai trò (`Admin`, `Staff`, `Customer`) + ma trận RBAC (`Roles` - `Permissions`), băm mật khẩu **PBKDF2-SHA256** kèm salt, chống CSRF (`ValidateAntiForgeryToken`) và chống IDOR.
- **Thanh toán:** COD, VNPay Sandbox, MoMo Sandbox.

---

## 2. Cấu trúc thư mục
```text
QuanLyShopQuanAo_LTWEB/
├── QuanLyQuanAoWeb/              # Mã nguồn chính ASP.NET Core MVC
│   ├── Areas/Admin/              # Phân hệ Quản trị (9 chức năng hoàn chỉnh)
│   ├── Controllers/              # Controllers phía Khách hàng (Home, Cart, Account, Payment)
│   ├── Data/                     # ApplicationDbContext (ánh xạ 29 bảng)
│   ├── Models/                   # Entities & ViewModels
│   ├── Services/                 # Security (PasswordHelper) & Payment (VNPay, MoMo)
│   ├── Views/                    # Giao diện khách hàng
│   ├── wwwroot/                  # Static files (CSS, JS, ảnh upload)
│   ├── appsettings.json          # Chuỗi kết nối CSDL & cấu hình Sandbox
│   └── Program.cs                # Cấu hình pipeline ứng dụng
├── Report/                       # Tài liệu thiết kế CSDL 29 bảng
│   ├── BaoCao_Chuong2_ThietKeCSDL.docx
│   └── BAOCAO_CHUONG2_THIETKE_CSDL.md
├── QuanLyQuanAoDb.sql            # Script khởi tạo toàn bộ 29 bảng & dữ liệu mẫu
└── README.md                     # Tài liệu hướng dẫn cài đặt & sử dụng
```

---

## 3. Hướng dẫn cài đặt & chạy dự án

### Bước 1: Khởi tạo Cơ sở dữ liệu SQL Server
1. Mở **SQL Server Management Studio (SSMS)** hoặc dùng `sqlcmd` kết nối tới `(localdb)\mssqllocaldb` (hoặc SQL Server Express của máy).
2. Mở và chạy toàn bộ file **`QuanLyQuanAoDb.sql`** để tạo database `WebQuanLyQuanAoDb` gồm 29 bảng và dữ liệu mẫu tiếng Việt chuẩn UTF-8.

### Bước 2: Kiểm tra chuỗi kết nối
Mở file `QuanLyQuanAoWeb/appsettings.json` và kiểm tra `DefaultConnection`:
```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=WebQuanLyQuanAoDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
}
```
*(Nếu dùng SQL Server Express, đổi `Server=(localdb)\\mssqllocaldb` thành tên instance của máy, ví dụ `Server=.\\SQLEXPRESS`.)*

### Bước 3: Chạy ứng dụng
Mở terminal tại thư mục `QuanLyQuanAoWeb` và chạy:
```bash
dotnet restore
dotnet run --urls http://localhost:5000
```
Hoặc mở file `QuanLyQuanAoWeb/QuanLyQuanAoWeb.csproj` bằng **Visual Studio 2022** và nhấn **F5**.

Truy cập trên trình duyệt:
- **Trang chủ khách hàng:** `http://localhost:5000`
- **Trang quản trị Admin:** `http://localhost:5000/Admin/Dashboard`

---

## 4. Tài khoản đăng nhập mẫu

| Vai trò | Tên đăng nhập | Mật khẩu | Ghi chú |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin` | `123456` | Toàn quyền hệ thống, RBAC, Quản lý tài khoản |
| **Staff** | `nhanvien` | `123456` | Quản lý sản phẩm, danh mục, kho, đơn hàng |
| **Customer** | `khachhang` | `123456` | Tài khoản khách hàng mua sắm |

---

## 5. Các chức năng chính đã hoàn thiện

### Phía Khách hàng
- **Trang chủ, Danh mục & Chi tiết sản phẩm:** Lọc theo danh mục, tìm kiếm, sắp xếp giá, chọn biến thể Size/Màu, xem đánh giá & bảng size.
- **Giỏ hàng & Đặt hàng nguyên tử (Atomic Checkout):** Kiểm tra tồn kho khả dụng (`StockQuantity - ActiveReserved`), áp dụng Voucher, tạo bản ghi giữ tồn kho (`InventoryReservations`), lưu lịch sử snapshot hóa đơn (`OrderDetails`) và nhật ký đơn hàng (`OrderStatusHistory`).
- **Thanh toán:** Hỗ trợ COD, VNPay Sandbox và MoMo Sandbox.
- **Cẩm nang & Liên hệ báo giá:** Trang tin tức và form gửi yêu cầu tư vấn/báo giá.

### Phía Quản trị (`/Admin`) — Yêu cầu đăng nhập quyền `Admin` hoặc `Staff`
1. **Dashboard Tổng quan:** Thống kê doanh thu, đơn hàng, sản phẩm, tài khoản và cảnh báo biến thể sắp hết hàng.
2. **Quản lý Sản phẩm:** Thêm/sửa/xóa mềm sản phẩm, upload ảnh an toàn, tự tạo biến thể mặc định và quản lý danh sách biến thể Size/Màu.
3. **Quản lý Danh mục:** Thêm/sửa/xóa danh mục, tự sinh `Slug` tiếng Việt không dấu.
4. **Quản lý Kho & Tồn kho:** Theo dõi tồn vật lý, số lượng đang giữ đơn (`ACTIVE`), tồn khả dụng, kiểm kê và tự động ghi bút toán `ADJUSTMENT` vào sổ kho `InventoryTransactions`.
5. **Quản lý Đơn hàng:** Duyệt đơn COD (tự động trừ kho & ghi `SALE_OUT`), cập nhật giao hàng, hoặc hủy đơn (tự động hoàn tồn kho `RETURN_IN` & hoàn lượt Voucher).
6. **Quản lý Tài khoản & Khách hàng:** Tra cứu, khóa/mở khóa tài khoản và gán vai trò đồng bộ bảng `UserRoles`.
7. **Phân quyền RBAC (riêng `Admin`):** Cấu hình ma trận quyền hạn `RolePermissions` trực tiếp trên giao diện.
8. **Quản lý Mã giảm giá (Voucher):** Tạo/sửa/bật/tắt mã giảm giá theo phần trăm hoặc số tiền cố định.
9. **Quản lý Đánh giá:** Duyệt hiển thị hoặc xóa đánh giá sản phẩm.
