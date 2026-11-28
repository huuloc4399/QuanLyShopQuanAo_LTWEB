import docx
from docx.shared import Inches, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import nsdecls, qn
import os
import sys

sys.stdout.reconfigure(encoding='utf-8')

def create_report():
    doc = docx.Document()

    # 1. Căn lề trang chuẩn báo cáo học thuật (TCVN: Trên 3cm, Dưới 3cm, Trái 3cm, Phải 2cm)
    for section in doc.sections:
        section.top_margin = Inches(3.0 * 0.393701)
        section.bottom_margin = Inches(3.0 * 0.393701)
        section.left_margin = Inches(3.0 * 0.393701)
        section.right_margin = Inches(2.0 * 0.393701)

    # Định dạng Style chuẩn: Times New Roman 13pt, dãn dòng 1.5
    style = doc.styles['Normal']
    font = style.font
    font.name = 'Times New Roman'
    font.size = Pt(13)
    font.color.rgb = RGBColor(0, 0, 0)
    p_format = style.paragraph_format
    p_format.space_before = Pt(0)
    p_format.space_after = Pt(0)
    p_format.line_spacing = 1.5

    def add_heading_1(text):
        p = doc.add_paragraph()
        p.paragraph_format.space_before = Pt(16)
        p.paragraph_format.space_after = Pt(8)
        p.paragraph_format.line_spacing = 1.5
        run = p.add_run(text)
        run.font.name = 'Times New Roman'
        run.font.size = Pt(15)
        run.font.bold = True
        run.font.color.rgb = RGBColor(0, 51, 102) # Navy Blue
        return p

    def add_heading_2(text):
        p = doc.add_paragraph()
        p.paragraph_format.space_before = Pt(12)
        p.paragraph_format.space_after = Pt(6)
        p.paragraph_format.line_spacing = 1.5
        run = p.add_run(text)
        run.font.name = 'Times New Roman'
        run.font.size = Pt(13.5)
        run.font.bold = True
        run.font.color.rgb = RGBColor(0, 0, 0)
        return p

    def add_heading_3(text):
        p = doc.add_paragraph()
        p.paragraph_format.space_before = Pt(8)
        p.paragraph_format.space_after = Pt(4)
        p.paragraph_format.line_spacing = 1.5
        run = p.add_run(text)
        run.font.name = 'Times New Roman'
        run.font.size = Pt(13)
        run.font.bold = True
        run.font.italic = True
        run.font.color.rgb = RGBColor(31, 78, 121)
        return p

    def add_p(text, bold_prefix=None, italic=False):
        p = doc.add_paragraph()
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(4)
        p.paragraph_format.line_spacing = 1.5
        if bold_prefix:
            r_bold = p.add_run(bold_prefix)
            r_bold.font.name = 'Times New Roman'
            r_bold.font.size = Pt(13)
            r_bold.font.bold = True
        run = p.add_run(text)
        run.font.name = 'Times New Roman'
        run.font.size = Pt(13)
        run.font.italic = italic
        return p

    def add_table_data(headers, rows):
        table = doc.add_table(rows=1, cols=len(headers))
        table.alignment = WD_TABLE_ALIGNMENT.CENTER
        table.autofit = False

        # Header hàng
        hdr_cells = table.rows[0].cells
        for i, header in enumerate(headers):
            hdr_cells[i].text = header
            shading = parse_xml(r'<w:shd {} w:fill="1F4E79"/>'.format(nsdecls('w')))
            hdr_cells[i]._tc.get_or_add_tcPr().append(shading)
            for p in hdr_cells[i].paragraphs:
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                p.paragraph_format.space_before = Pt(2)
                p.paragraph_format.space_after = Pt(2)
                p.paragraph_format.line_spacing = 1.15
                for run in p.runs:
                    run.font.name = 'Times New Roman'
                    run.font.size = Pt(10.5)
                    run.font.bold = True
                    run.font.color.rgb = RGBColor(255, 255, 255)

        # Dữ liệu các hàng
        for r_idx, row in enumerate(rows):
            row_cells = table.add_row().cells
            bg_color = "F2F2F2" if r_idx % 2 == 1 else "FFFFFF"
            for c_idx, val in enumerate(row):
                row_cells[c_idx].text = str(val)
                shd = parse_xml(r'<w:shd {} w:fill="{}"/>'.format(nsdecls('w'), bg_color))
                row_cells[c_idx]._tc.get_or_add_tcPr().append(shd)
                for p in row_cells[c_idx].paragraphs:
                    p.paragraph_format.space_before = Pt(2)
                    p.paragraph_format.space_after = Pt(2)
                    p.paragraph_format.line_spacing = 1.15
                    if c_idx in [0, 1, 2, 3]:
                        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                    for run in p.runs:
                        run.font.name = 'Times New Roman'
                        run.font.size = Pt(10)

        # Viền bảng
        tblPr = table._tbl.tblPr
        borders = parse_xml(
            r'<w:tblBorders {} >'
            r'<w:top w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>'
            r'<w:left w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>'
            r'<w:bottom w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>'
            r'<w:right w:val="single" w:sz="4" w:space="0" w:color="CCCCCC"/>'
            r'<w:insideH w:val="single" w:sz="4" w:space="0" w:color="E0E0E0"/>'
            r'<w:insideV w:val="single" w:sz="4" w:space="0" w:color="E0E0E0"/>'
            r'</w:tblBorders>'.format(nsdecls('w'))
        )
        tblPr.append(borders)
        doc.add_paragraph().paragraph_format.space_after = Pt(6)

    # ================= NỘI DUNG CHƯƠNG 2 =================
    add_heading_1("CHƯƠNG 2: PHÂN TÍCH VÀ THIẾT KẾ HỆ THỐNG")

    add_heading_2("2.1. Sơ đồ Use Case và Quy trình Nghiệp vụ (UML Use Case)")
    add_p("Hệ thống Website Quản lý & Kinh doanh Cửa hàng Quần áo phục vụ 7 tác nhân chính trong quy trình vận hành thực tế:")
    add_p("Xem sản phẩm, tìm kiếm, lọc theo giá/danh mục/size/màu, quản lý giỏ hàng qua Session, áp dụng mã voucher khuyến mãi, tiến hành đặt hàng và thanh toán mà không bắt buộc tạo tài khoản trước.", bold_prefix="1. Khách vãng lai (Guest): ")
    add_p("Đăng ký, đăng nhập, quản lý hồ sơ cá nhân, lưu sổ địa chỉ giao hàng, theo dõi lịch sử trạng thái đơn hàng thời gian thực, đánh giá chất lượng sản phẩm đã mua và gửi yêu cầu đổi trả.", bold_prefix="2. Khách hàng thành viên (Customer): ")
    add_p("Tiếp nhận đơn hàng mới, duyệt đơn, chuyển trạng thái đóng gói (Packing), bàn giao cho đơn vị vận chuyển, xử lý hủy đơn và hỗ trợ giải quyết yêu cầu đổi trả từ khách.", bold_prefix="3. Nhân viên bán hàng (Sales): ")
    add_p("Lập phiếu nhập kho từ nhà cung cấp/xưởng may (trạng thái Nháp DRAFT), ghi sổ phiếu nhập (POSTED) để tăng tồn kho tự động, kiểm kê điều chỉnh tồn kho, kiểm tra chất lượng và nhập lại kho với hàng hoàn/đổi trả đủ điều kiện.", bold_prefix="4. Nhân viên kho (Warehouse): ")
    add_p("Toàn quyền quản trị hệ thống, quản lý tài khoản người dùng, phân quyền RBAC đa vai trò, quản lý danh mục và sản phẩm biến thể, phát hành mã giảm giá, kiểm duyệt đánh giá và xem báo cáo tài chính/doanh thu đa chiều.", bold_prefix="5. Quản trị viên (Admin): ")
    add_p("Tiếp nhận yêu cầu thanh toán trực tuyến (VNPAY, MoMo, Ngân hàng), xử lý an toàn giao dịch và phản hồi kết quả trạng thái qua Webhook/IPN có chống xử lý trùng lặp (Idempotency).", bold_prefix="6. Cổng thanh toán (Payment Gateway): ")
    add_p("Tiếp nhận gói hàng từ shop, cấp mã vận đơn (Tracking Code), cập nhật trạng thái lộ trình giao vận và thu tiền hộ (COD).", bold_prefix="7. Đơn vị vận chuyển (Carrier): ")

    add_p("[Hình 2.1: Sơ đồ Use Case tổng quát của Hệ thống Quản lý Shop Quần Áo theo quy trình vận hành thực tế]", italic=True)

    add_heading_2("2.2. Thiết kế Cơ sở dữ liệu Chuẩn hóa (ERD)")
    add_p("Cơ sở dữ liệu WebQuanLyQuanAoDb được nâng cấp hoàn thiện theo mô hình chuẩn hóa 3NF trên hệ quản trị Microsoft SQL Server. CSDL bao gồm 29 bảng dữ liệu hoàn chỉnh, được phân chia khoa học thành 7 phân hệ cốt lõi:")
    add_p("Roles, Permissions, RolePermissions, Users, UserRoles, CustomerAddresses.", bold_prefix="1. Phân hệ Người dùng & Phân quyền RBAC (6 bảng): ")
    add_p("Categories, Products, ProductImages, Sizes, Colors, ProductVariants.", bold_prefix="2. Phân hệ Danh mục, Sản phẩm, Biến thể & Thư viện ảnh (6 bảng): ")
    add_p("InventoryTransactions, InventoryReservations, Suppliers, ImportReceipts, ImportReceiptDetails.", bold_prefix="3. Phân hệ Sổ giao dịch Kho, Giữ tồn & Nhập hàng (5 bảng): ")
    add_p("Carts, CartItems, Coupons, CouponUsages.", bold_prefix="4. Phân hệ Giỏ hàng, Khuyến mãi & Quản lý lượt dùng Voucher (4 bảng): ")
    add_p("Orders, OrderDetails, OrderStatusHistory.", bold_prefix="5. Phân hệ Đơn hàng, Snapshot lịch sử & Audit trạng thái (3 bảng): ")
    add_p("Payments, Shipments.", bold_prefix="6. Phân hệ Thanh toán & Đơn vị vận chuyển (2 bảng): ")
    add_p("Returns, ReturnItems, ProductReviews.", bold_prefix="7. Phân hệ Đổi trả & Đánh giá khách hàng (3 bảng): ")

    add_p("[Hình 2.2: Sơ đồ thực thể liên kết (ERD) hoàn chỉnh 29 bảng của CSDL WebQuanLyQuanAoDb]", italic=True)

    add_heading_2("2.3. Mô tả chi tiết cấu trúc 29 bảng dữ liệu")

    # ================= 1. RBAC =================
    add_heading_3("A. Phân hệ Phân quyền & Quản lý Người dùng (RBAC)")

    add_p("Bảng 2.1. Cấu trúc bảng Roles (Vai trò hệ thống)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["RoleId", "INT IDENTITY(1,1)", "PK", "NO", "Mã vai trò (Khóa chính, tự tăng)"],
            ["RoleName", "NVARCHAR(50)", "UNIQUE", "NO", "Tên vai trò (Admin, Staff, Customer...)"],
            ["Description", "NVARCHAR(255)", "", "YES", "Mô tả trách nhiệm quyền hạn"],
            ["IsSystemRole", "BIT", "", "NO", "Cờ đánh dấu vai trò hệ thống không được xóa"]
        ]
    )

    add_p("Bảng 2.2. Cấu trúc bảng Permissions (Danh mục quyền chức năng)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["PermissionId", "INT IDENTITY(1,1)", "PK", "NO", "Mã quyền (Khóa chính, tự tăng)"],
            ["PermissionName", "NVARCHAR(100)", "", "NO", "Tên quyền hiển thị"],
            ["PermissionCode", "VARCHAR(50)", "UNIQUE", "NO", "Mã code định danh chuẩn (VD: PRODUCT_UPDATE)"],
            ["Module", "NVARCHAR(50)", "", "NO", "Phân hệ trực thuộc (Sản phẩm, Đơn hàng, Kho...)"],
            ["Description", "NVARCHAR(255)", "", "YES", "Mô tả chi tiết quyền hạn"],
            ["IsActive", "BIT", "", "NO", "Trạng thái sử dụng quyền"]
        ]
    )

    add_p("Bảng 2.3. Cấu trúc bảng RolePermissions (Gán quyền cho vai trò)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["RolePermissionId", "INT IDENTITY(1,1)", "PK", "NO", "Mã gán quyền (Khóa chính, tự tăng)"],
            ["RoleId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Roles(RoleId)"],
            ["PermissionId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Permissions(PermissionId)"]
        ]
    )

    add_p("Bảng 2.4. Cấu trúc bảng Users (Tài khoản người dùng)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["UserId", "INT IDENTITY(1,1)", "PK", "NO", "Mã người dùng (Khóa chính, tự tăng)"],
            ["Username", "VARCHAR(50)", "UNIQUE", "NO", "Tên đăng nhập hệ thống"],
            ["PasswordHash", "VARCHAR(255)", "", "NO", "Chuỗi băm mật khẩu bảo mật (Salted Hash)"],
            ["FullName", "NVARCHAR(100)", "", "NO", "Họ và tên người dùng"],
            ["Email", "VARCHAR(100)", "FILTERED UQ", "YES", "Địa chỉ Email (Unique khi khác NULL)"],
            ["PhoneNumber", "VARCHAR(20)", "", "YES", "Số điện thoại liên lạc"],
            ["Address", "NVARCHAR(255)", "", "YES", "Địa chỉ liên hệ"],
            ["Avatar", "VARCHAR(255)", "", "YES", "Đường dẫn ảnh đại diện"],
            ["RoleId", "INT", "FK", "NO", "Vai trò chính mặc định tham chiếu Roles"],
            ["IsActive", "BIT", "", "NO", "Trạng thái tài khoản (1: Hoạt động, 0: Khóa)"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm đăng ký tài khoản"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm cập nhật hồ sơ gần nhất"],
            ["LastLoginAt", "DATETIME2", "", "YES", "Thời điểm đăng nhập gần nhất"]
        ]
    )

    add_p("Bảng 2.5. Cấu trúc bảng UserRoles (Phân quyền đa vai trò - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["UserId", "INT", "PK, FK", "NO", "Khóa ngoại tham chiếu Users(UserId)"],
            ["RoleId", "INT", "PK, FK", "NO", "Khóa ngoại tham chiếu Roles(RoleId)"],
            ["AssignedAt", "DATETIME2", "", "NO", "Thời điểm gán vai trò"],
            ["AssignedByUserId", "INT", "FK", "YES", "Người thực hiện gán vai trò tham chiếu Users"]
        ]
    )

    add_p("Bảng 2.6. Cấu trúc bảng CustomerAddresses (Sổ địa chỉ nhận hàng)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["AddressId", "INT IDENTITY(1,1)", "PK", "NO", "Mã địa chỉ (Khóa chính, tự tăng)"],
            ["UserId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Users(UserId)"],
            ["ReceiverName", "NVARCHAR(100)", "", "NO", "Họ tên người nhận hàng"],
            ["PhoneNumber", "VARCHAR(20)", "", "NO", "Số điện thoại người nhận"],
            ["SpecificAddress", "NVARCHAR(255)", "", "NO", "Địa chỉ chi tiết (Số nhà, tên đường)"],
            ["Ward", "NVARCHAR(100)", "", "YES", "Phường / Xã"],
            ["District", "NVARCHAR(100)", "", "YES", "Quận / Huyện"],
            ["City", "NVARCHAR(100)", "", "YES", "Tỉnh / Thành phố"],
            ["IsDefault", "BIT", "FILTERED UQ", "NO", "Địa chỉ mặc định (Chỉ 1 địa chỉ mặc định/User)"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm thêm địa chỉ"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm chỉnh sửa gần nhất"],
            ["IsActive", "BIT", "", "NO", "Trạng thái sử dụng (1: Dùng, 0: Ẩn)"]
        ]
    )

    # ================= 2. PRODUCTS =================
    add_heading_3("B. Phân hệ Danh mục, Sản phẩm, Biến thể & Thư viện Ảnh")

    add_p("Bảng 2.7. Cấu trúc bảng Categories (Danh mục sản phẩm)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["CategoryId", "INT IDENTITY(1,1)", "PK", "NO", "Mã danh mục (Khóa chính, tự tăng)"],
            ["CategoryName", "NVARCHAR(100)", "", "NO", "Tên phân loại trang phục"],
            ["Slug", "VARCHAR(100)", "FILTERED UQ", "YES", "Đường dẫn URL thân thiện"],
            ["Description", "NVARCHAR(500)", "", "YES", "Mô tả nhóm sản phẩm"],
            ["ImageUrl", "VARCHAR(255)", "", "YES", "Hình ảnh đại diện danh mục"],
            ["DisplayOrder", "INT", "", "NO", "Thứ tự sắp xếp trên Menu"],
            ["IsActive", "BIT", "", "NO", "Trạng thái hiển thị (1: Hiện, 0: Ẩn)"]
        ]
    )

    add_p("Bảng 2.8. Cấu trúc bảng Products (Mặt hàng quần áo)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ProductId", "INT IDENTITY(1,1)", "PK", "NO", "Mã sản phẩm (Khóa chính, tự tăng)"],
            ["CategoryId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Categories(CategoryId)"],
            ["ProductName", "NVARCHAR(200)", "", "NO", "Tên mặt hàng quần áo"],
            ["ProductCode", "VARCHAR(50)", "FILTERED UQ", "YES", "Mã kiểu dáng sản phẩm (VD: AT-001)"],
            ["Description", "NVARCHAR(MAX)", "", "YES", "Mô tả chất liệu, kiểu dáng, bảo quản"],
            ["OriginalPrice", "DECIMAL(18,2)", "", "NO", "Giá vốn tiêu chuẩn"],
            ["Price", "DECIMAL(18,2)", "", "NO", "Giá bán niêm yết chính thức (>= 0)"],
            ["DiscountPercent", "INT", "", "YES", "% Giảm giá khuyến mãi (0 - 100)"],
            ["MainImage", "VARCHAR(255)", "", "YES", "Ảnh đại diện chính hiển thị danh mục"],
            ["IsFeatured", "BIT", "", "NO", "Sản phẩm nổi bật trang chủ (1: Có)"],
            ["IsActive", "BIT", "", "NO", "Trạng thái kinh doanh (1: Đang bán, 0: Ngừng)"],
            ["CreatedAt", "DATETIME2", "", "NO", "Ngày tạo sản phẩm"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Ngày cập nhật thông tin sản phẩm"]
        ]
    )

    add_p("Bảng 2.9. Cấu trúc bảng ProductImages (Thư viện hình ảnh sản phẩm & biến thể - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ProductImageId", "INT IDENTITY(1,1)", "PK", "NO", "Mã ảnh (Khóa chính, tự tăng)"],
            ["ProductId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Products(ProductId)"],
            ["VariantId", "INT", "FK", "YES", "Biến thể cụ thể nếu ảnh theo màu (Nullable)"],
            ["ImageUrl", "VARCHAR(500)", "", "NO", "Đường dẫn URL ảnh sản phẩm"],
            ["AltText", "NVARCHAR(200)", "", "YES", "Văn bản thay thế hỗ trợ SEO/Accessibility"],
            ["DisplayOrder", "INT", "", "NO", "Thứ tự sắp xếp hiển thị ảnh trong Gallery"],
            ["IsPrimary", "BIT", "", "NO", "Đánh dấu ảnh chính của sản phẩm/biến thể"],
            ["IsActive", "BIT", "", "NO", "Trạng thái sử dụng (1: Dùng, 0: Ẩn)"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm tải ảnh lên"]
        ]
    )

    add_p("Bảng 2.10. Cấu trúc bảng Sizes (Kích cỡ quần áo)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["SizeId", "INT IDENTITY(1,1)", "PK", "NO", "Mã kích cỡ (Khóa chính, tự tăng)"],
            ["SizeName", "VARCHAR(20)", "UNIQUE", "NO", "Tên size (S, M, L, XL, XXL, 29, 30...)"],
            ["Description", "NVARCHAR(100)", "", "YES", "Gợi ý thông số cân nặng/chiều cao"]
        ]
    )

    add_p("Bảng 2.11. Cấu trúc bảng Colors (Màu sắc sản phẩm)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ColorId", "INT IDENTITY(1,1)", "PK", "NO", "Mã màu (Khóa chính, tự tăng)"],
            ["ColorName", "NVARCHAR(50)", "UNIQUE", "NO", "Tên màu sắc (Đen Classic, Trắng, Navy...)"],
            ["ColorHex", "VARCHAR(10)", "", "YES", "Mã màu HEX phục vụ giao diện (#000000)"]
        ]
    )

    add_p("Bảng 2.12. Cấu trúc bảng ProductVariants (Biến thể sản phẩm: Size + Màu sắc)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["VariantId", "INT IDENTITY(1,1)", "PK", "NO", "Mã biến thể (Khóa chính, tự tăng)"],
            ["ProductId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Products(ProductId)"],
            ["SizeId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Sizes(SizeId)"],
            ["ColorId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Colors(ColorId)"],
            ["SKU", "VARCHAR(50)", "FILTERED UQ", "YES", "Mã lưu kho duy nhất (VD: AT001-S-BLK)"],
            ["StockQuantity", "INT", "", "NO", "Số lượng tồn kho thực tế (CHECK >= 0)"],
            ["VariantImage", "VARCHAR(255)", "", "YES", "Ảnh riêng cho biến thể màu sắc"],
            ["IsActive", "BIT", "", "NO", "Trạng thái kinh doanh biến thể"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm tạo biến thể"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm cập nhật biến thể"]
        ]
    )

    # ================= 3. INVENTORY & IMPORTS =================
    add_heading_3("C. Phân hệ Sổ Giao Dịch Kho, Giữ Tồn & Quản lý Nhập Hàng")

    add_p("Bảng 2.13. Cấu trúc bảng InventoryTransactions (Sổ cái giao dịch kho - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["InventoryTransactionId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã giao dịch kho (Khóa chính, tự tăng)"],
            ["VariantId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ProductVariants(VariantId)"],
            ["QuantityDelta", "INT", "", "NO", "Lượng thay đổi tồn (>0: Nhập, <0: Xuất, <> 0)"],
            ["TransactionType", "VARCHAR(30)", "", "NO", "Loại giao dịch (PURCHASE_IN, SALE_OUT, RETURN_IN...)"],
            ["SourceType", "VARCHAR(30)", "", "NO", "Loại chứng từ nguồn (IMPORT_DETAIL, ORDER_DETAIL...)"],
            ["SourceId", "BIGINT", "", "NO", "Mã ID của dòng chứng từ nguồn"],
            ["IdempotencyKey", "VARCHAR(100)", "UNIQUE", "NO", "Mã chống ghi trùng lặp sổ kho"],
            ["CreatedByUserId", "INT", "FK", "YES", "Nhân viên thực hiện ghi sổ tham chiếu Users"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm phát sinh giao dịch"],
            ["Note", "NVARCHAR(500)", "", "YES", "Lý do biến động kho hoặc ghi chú"]
        ]
    )

    add_p("Bảng 2.14. Cấu trúc bảng InventoryReservations (Giữ tồn nguyên tử đơn hàng - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ReservationId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã giữ tồn (Khóa chính, tự tăng)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["VariantId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ProductVariants(VariantId)"],
            ["Quantity", "INT", "", "NO", "Số lượng hàng được giữ tạm (CHECK > 0)"],
            ["Status", "VARCHAR(20)", "", "NO", "Trạng thái (ACTIVE, CONSUMED, RELEASED, EXPIRED)"],
            ["ExpiresAt", "DATETIME2", "", "YES", "Thời điểm hết hạn giữ tồn nếu không thanh toán"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm tạo giữ tồn"],
            ["ReleasedAt", "DATETIME2", "", "YES", "Thời điểm giải phóng hoặc hoàn tất xuất bán"]
        ]
    )

    add_p("Bảng 2.15. Cấu trúc bảng Suppliers (Nhà cung cấp / Xưởng may)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["SupplierId", "INT IDENTITY(1,1)", "PK", "NO", "Mã nhà cung cấp (Khóa chính, tự tăng)"],
            ["SupplierCode", "VARCHAR(50)", "FILTERED UQ", "YES", "Mã định danh nhà cung cấp (VD: NCC-001)"],
            ["SupplierName", "NVARCHAR(150)", "", "NO", "Tên xưởng may / công ty cung cấp"],
            ["Phone", "VARCHAR(20)", "", "YES", "Số điện thoại liên hệ"],
            ["Email", "VARCHAR(100)", "", "YES", "Email liên hệ"],
            ["Address", "NVARCHAR(255)", "", "YES", "Địa chỉ trụ sở / xưởng may"],
            ["IsActive", "BIT", "", "NO", "Trạng thái hợp tác (1: Đang giao dịch)"]
        ]
    )

    add_p("Bảng 2.16. Cấu trúc bảng ImportReceipts (Phiếu nhập kho hàng)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ImportId", "INT IDENTITY(1,1)", "PK", "NO", "Mã phiếu nhập (Khóa chính, tự tăng)"],
            ["ImportCode", "VARCHAR(50)", "FILTERED UQ", "YES", "Số chứng từ nhập kho (VD: PNK-2026-001)"],
            ["SupplierId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Suppliers(SupplierId)"],
            ["UserId", "INT", "FK", "NO", "Nhân viên tạo phiếu tham chiếu Users"],
            ["ImportDate", "DATETIME2", "", "NO", "Thời điểm lập phiếu nhập"],
            ["TotalAmount", "DECIMAL(18,2)", "", "NO", "Tổng giá trị tiền hàng nhập kho"],
            ["Status", "VARCHAR(20)", "", "NO", "Trạng thái phiếu (DRAFT, POSTED, CANCELLED)"],
            ["PostedAt", "DATETIME2", "", "YES", "Thời điểm ghi sổ tăng kho thực tế"],
            ["PostedByUserId", "INT", "FK", "YES", "Thủ kho duyệt ghi sổ tham chiếu Users"],
            ["CancelledAt", "DATETIME2", "", "YES", "Thời điểm hủy phiếu"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm tạo bản ghi"],
            ["Notes", "NVARCHAR(500)", "", "YES", "Ghi chú kiểm đếm hàng hóa"]
        ]
    )

    add_p("Bảng 2.17. Cấu trúc bảng ImportReceiptDetails (Chi tiết các mặt hàng nhập kho)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ImportDetailId", "INT IDENTITY(1,1)", "PK", "NO", "Mã chi tiết phiếu nhập (Khóa chính, tự tăng)"],
            ["ImportId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ImportReceipts(ImportId)"],
            ["VariantId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ProductVariants(VariantId)"],
            ["Quantity", "INT", "", "NO", "Số lượng mặt hàng nhập về kho (CHECK > 0)"],
            ["ImportPrice", "DECIMAL(18,2)", "", "NO", "Đơn giá nhập hàng từ xưởng"],
            ["TotalPrice", "DECIMAL(18,2)", "COMPUTED", "NO", "Thành tiền tự động tính [Quantity] * [ImportPrice]"]
        ]
    )

    # ================= 4. CARTS & COUPONS =================
    add_heading_3("D. Phân hệ Giỏ Hàng & Mã Giảm Giá Voucher")

    add_p("Bảng 2.18. Cấu trúc bảng Carts (Giỏ hàng trực tuyến)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["CartId", "INT IDENTITY(1,1)", "PK", "NO", "Mã giỏ hàng (Khóa chính, tự tăng)"],
            ["UserId", "INT", "FK", "YES", "Khóa ngoại tham chiếu Users(UserId)"],
            ["SessionId", "VARCHAR(100)", "", "YES", "Mã Session nhận diện khách vãng lai"],
            ["Status", "VARCHAR(20)", "", "NO", "Trạng thái giỏ (ACTIVE, CONVERTED, ABANDONED)"],
            ["ExpiresAt", "DATETIME2", "", "YES", "Thời hạn hết hạn của giỏ khách vãng lai"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm khởi tạo giỏ"],
            ["UpdatedAt", "DATETIME2", "", "NO", "Thời điểm cập nhật giỏ gần nhất"]
        ]
    )

    add_p("Bảng 2.19. Cấu trúc bảng CartItems (Chi tiết sản phẩm trong giỏ)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["CartItemId", "INT IDENTITY(1,1)", "PK", "NO", "Mã dòng giỏ hàng (Khóa chính, tự tăng)"],
            ["CartId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Carts(CartId)"],
            ["VariantId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ProductVariants(VariantId)"],
            ["Quantity", "INT", "", "NO", "Số lượng sản phẩm chọn mua (CHECK > 0)"],
            ["AddedAt", "DATETIME2", "", "NO", "Thời điểm thêm vào giỏ"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm chỉnh sửa số lượng"]
        ]
    )

    add_p("Bảng 2.20. Cấu trúc bảng Coupons (Mã voucher khuyến mãi)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["CouponId", "INT IDENTITY(1,1)", "PK", "NO", "Mã voucher (Khóa chính, tự tăng)"],
            ["CouponCode", "VARCHAR(50)", "UNIQUE", "NO", "Mã giảm giá (VD: HUIT2026, FREESHIP)"],
            ["DiscountPercent", "INT", "", "YES", "% Giảm giá đơn hàng (1 - 100)"],
            ["DiscountAmount", "DECIMAL(18,2)", "", "YES", "Số tiền giảm cố định (VNĐ)"],
            ["MaxDiscountAmount", "DECIMAL(18,2)", "", "YES", "Số tiền giảm tối đa với voucher %"],
            ["MinOrderAmount", "DECIMAL(18,2)", "", "NO", "Giá trị đơn hàng tối thiểu để áp dụng"],
            ["StartDate", "DATETIME2", "", "NO", "Ngày bắt đầu có hiệu lực"],
            ["EndDate", "DATETIME2", "", "NO", "Ngày hết hạn (CHECK EndDate > StartDate)"],
            ["UsageLimit", "INT", "", "NO", "Tổng số lượt áp dụng tối đa"],
            ["UsedCount", "INT", "", "NO", "Số lượt đã sử dụng (CHECK <= UsageLimit)"],
            ["UsageLimitPerUser", "INT", "", "YES", "Giới hạn số lần áp dụng cho mỗi khách"],
            ["IsActive", "BIT", "", "NO", "Trạng thái phát hành (1: Hoạt động)"]
        ]
    )

    add_p("Bảng 2.21. Cấu trúc bảng CouponUsages (Kiểm soát lượt dùng Voucher - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["CouponUsageId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã lượt dùng (Khóa chính, tự tăng)"],
            ["CouponId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Coupons(CouponId)"],
            ["OrderId", "INT", "FK, UNIQUE", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["UserId", "INT", "FK", "YES", "Khách hàng sử dụng tham chiếu Users"],
            ["SessionId", "VARCHAR(100)", "", "YES", "Mã phiên đối với khách vãng lai"],
            ["DiscountAmount", "DECIMAL(18,2)", "", "NO", "Số tiền thực tế được giảm trên đơn"],
            ["Status", "VARCHAR(20)", "", "NO", "Trạng thái (RESERVED, USED, RELEASED)"],
            ["ReservedAt", "DATETIME2", "", "NO", "Thời điểm giữ lượt dùng khi Checkout"],
            ["UsedAt", "DATETIME2", "", "YES", "Thời điểm xác nhận đơn thành công"],
            ["ReleasedAt", "DATETIME2", "", "YES", "Thời điểm hoàn lại lượt khi hủy đơn"]
        ]
    )

    # ================= 5. ORDERS & AUDIT =================
    add_heading_3("E. Phân hệ Đơn Hàng, Snapshot Hóa Đơn & Nhật Ký Trạng Thái")

    add_p("Bảng 2.22. Cấu trúc bảng Orders (Đơn đặt hàng)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["OrderId", "INT IDENTITY(1,1)", "PK", "NO", "Mã đơn hàng nội bộ (Khóa chính, tự tăng)"],
            ["OrderCode", "VARCHAR(30)", "UNIQUE", "NO", "Mã đơn hiển thị ngoài (VD: ORD-20260927-4A4A83)"],
            ["UserId", "INT", "FK", "YES", "Tài khoản đặt hàng (Nullable với khách vãng lai)"],
            ["CouponId", "INT", "FK", "YES", "Mã voucher áp dụng tham chiếu Coupons"],
            ["OrderDate", "DATETIME2", "", "NO", "Thời điểm khởi tạo đơn hàng"],
            ["ReceiverName", "NVARCHAR(100)", "", "NO", "Họ tên người nhận (Bản ghi chốt Snapshot)"],
            ["ReceiverPhone", "VARCHAR(20)", "", "NO", "Số điện thoại người nhận Snapshot"],
            ["ShippingAddress", "NVARCHAR(255)", "", "NO", "Địa chỉ giao hàng tận nơi Snapshot"],
            ["OrderNotes", "NVARCHAR(500)", "", "YES", "Ghi chú giao hàng từ khách"],
            ["Subtotal", "DECIMAL(18,2)", "", "NO", "Tổng tiền hàng trước giảm giá và phí giao"],
            ["DiscountAmount", "DECIMAL(18,2)", "", "NO", "Số tiền được giảm từ voucher"],
            ["ShippingFee", "DECIMAL(18,2)", "", "NO", "Cước phí vận chuyển bưu kiện"],
            ["TaxAmount", "DECIMAL(18,2)", "", "NO", "Tiền thuế GTGT (VAT nếu có)"],
            ["TotalAmount", "DECIMAL(18,2)", "", "NO", "Tổng thanh toán = Subtotal + Ship + Tax - Discount"],
            ["CurrencyCode", "VARCHAR(10)", "", "NO", "Đơn vị tiền tệ (Mặc định: VND)"],
            ["CustomerEmail", "VARCHAR(100)", "", "YES", "Email nhận thông báo hóa đơn điện tử"],
            ["PaymentMethod", "VARCHAR(50)", "", "NO", "Hình thức thanh toán (COD, BANK, VNPAY, MOMO)"],
            ["PaymentStatus", "VARCHAR(50)", "", "NO", "Trạng thái thanh toán cache"],
            ["OrderStatus", "VARCHAR(50)", "", "NO", "Trạng thái xử lý đơn (Chờ xác nhận, Đang giao...)"],
            ["ApprovedByUserId", "INT", "FK", "YES", "Nhân viên duyệt đơn tham chiếu Users"],
            ["ApprovedAt", "DATETIME2", "", "YES", "Thời điểm duyệt đơn"],
            ["CancelledByUserId", "INT", "FK", "YES", "Người hủy đơn tham chiếu Users"],
            ["CancelledAt", "DATETIME2", "", "YES", "Thời điểm hủy đơn"],
            ["CancelReason", "NVARCHAR(500)", "", "YES", "Lý do hủy đơn hàng"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm cập nhật đơn hàng gần nhất"]
        ]
    )

    add_p("Bảng 2.23. Cấu trúc bảng OrderDetails (Chi tiết đơn hàng & 5 Snapshot lịch sử vĩnh viễn)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["OrderDetailId", "INT IDENTITY(1,1)", "PK", "NO", "Mã dòng đơn hàng (Khóa chính, tự tăng)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["VariantId", "INT", "FK", "NO", "Khóa ngoại tham chiếu ProductVariants(VariantId)"],
            ["Quantity", "INT", "", "NO", "Số lượng mặt hàng mua (CHECK > 0)"],
            ["UnitPrice", "DECIMAL(18,2)", "", "NO", "Đơn giá bán chốt tại thời điểm mua"],
            ["TotalPrice", "DECIMAL(18,2)", "COMPUTED", "NO", "Thành tiền tự động tính [Quantity] * [UnitPrice]"],
            ["ProductCodeSnapshot", "VARCHAR(50)", "", "NO", "Mã sản phẩm chụp lại tại thời điểm mua"],
            ["ProductNameSnapshot", "NVARCHAR(200)", "", "NO", "Tên sản phẩm chụp lại (chống bị đổi tên)"],
            ["SKUSnapshot", "VARCHAR(50)", "", "NO", "Mã SKU chụp lại tại thời điểm mua"],
            ["SizeNameSnapshot", "VARCHAR(20)", "", "NO", "Tên Size chụp lại (S, M, L, XL...)"],
            ["ColorNameSnapshot", "NVARCHAR(50)", "", "NO", "Tên màu sắc chụp lại tại thời điểm mua"]
        ]
    )

    add_p("Bảng 2.24. Cấu trúc bảng OrderStatusHistory (Nhật ký kiểm toán trạng thái đơn - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["OrderStatusHistoryId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã lịch sử trạng thái (Khóa chính, tự tăng)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["FromStatus", "VARCHAR(30)", "", "YES", "Trạng thái trước khi đổi (NULL khi tạo đơn)"],
            ["ToStatus", "VARCHAR(30)", "", "NO", "Trạng thái mới chuyển tiếp"],
            ["ChangedByUserId", "INT", "FK", "YES", "Người thực hiện đổi trạng thái tham chiếu Users"],
            ["ChangedAt", "DATETIME2", "", "NO", "Thời điểm chuyển trạng thái"],
            ["Note", "NVARCHAR(500)", "", "YES", "Ghi chú kiểm toán chuyển trạng thái"]
        ]
    )

    # ================= 6. PAYMENTS & SHIPMENTS =================
    add_heading_3("F. Phân hệ Thanh Toán Trực Tuyến & Vận Đơn Giao Hàng")

    add_p("Bảng 2.25. Cấu trúc bảng Payments (Quản lý giao dịch thanh toán - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["PaymentId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã thanh toán (Khóa chính, tự tăng)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["PaymentMethod", "VARCHAR(30)", "", "NO", "Phương thức (COD, BANK_TRANSFER, VNPAY, MOMO)"],
            ["Amount", "DECIMAL(18,2)", "", "NO", "Số tiền của giao dịch thanh toán"],
            ["Status", "VARCHAR(20)", "", "NO", "Trạng thái (PENDING, PAID, FAILED, REFUNDED...)"],
            ["GatewayTransactionId", "VARCHAR(100)", "", "YES", "Mã giao dịch trả về từ đối tác thanh toán"],
            ["IdempotencyKey", "VARCHAR(100)", "UNIQUE", "NO", "Khóa duy nhất chống lặp giao dịch Webhook"],
            ["RefundedAmount", "DECIMAL(18,2)", "", "NO", "Tổng số tiền đã hoàn trả cho khách"],
            ["PaidAt", "DATETIME2", "", "YES", "Thời điểm ghi nhận thanh toán thành công"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm tạo giao dịch"],
            ["UpdatedAt", "DATETIME2", "", "NO", "Thời điểm cập nhật giao dịch"]
        ]
    )

    add_p("Bảng 2.26. Cấu trúc bảng Shipments (Vận đơn & Giao nhận hàng hóa - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ShipmentId", "BIGINT IDENTITY(1,1)", "PK", "NO", "Mã vận đơn (Khóa chính, tự tăng)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Orders(OrderId)"],
            ["ProviderCode", "VARCHAR(30)", "", "YES", "Đơn vị vận chuyển (GHN, GHTK, ViettelPost)"],
            ["TrackingCode", "VARCHAR(100)", "", "YES", "Mã tra cứu lộ trình vận đơn"],
            ["ShippingFee", "DECIMAL(18,2)", "", "NO", "Cước phí vận chuyển thực tế"],
            ["Status", "VARCHAR(30)", "", "NO", "Trạng thái vận đơn (PICKING, SHIPPED, DELIVERED...)"],
            ["ShippedAt", "DATETIME2", "", "YES", "Thời điểm bàn giao kiện hàng cho bưu tá"],
            ["DeliveredAt", "DATETIME2", "", "YES", "Thời điểm bưu tá phát hàng thành công"],
            ["UpdatedAt", "DATETIME2", "", "NO", "Thời điểm đồng bộ trạng thái gần nhất"]
        ]
    )

    # ================= 7. RETURNS & REVIEWS =================
    add_heading_3("G. Phân hệ Đổi Trả Sản Phẩm & Đánh Giá Khách Hàng")

    add_p("Bảng 2.27. Cấu trúc bảng Returns (Yêu cầu đổi/trả hàng - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ReturnId", "INT IDENTITY(1,1)", "PK", "NO", "Mã yêu cầu đổi trả (Khóa chính, tự tăng)"],
            ["ReturnCode", "VARCHAR(30)", "UNIQUE", "NO", "Mã hiển thị cho khách (VD: RET-2026-001)"],
            ["OrderId", "INT", "FK", "NO", "Khóa ngoại tham chiếu đơn hàng gốc Orders"],
            ["UserId", "INT", "FK", "YES", "Khách hàng yêu cầu tham chiếu Users"],
            ["Reason", "NVARCHAR(500)", "", "NO", "Lý do đổi trả (Lỗi size, lỗi đường may, sai màu)"],
            ["Status", "VARCHAR(30)", "", "NO", "Trạng thái (REQUESTED, APPROVED, RECEIVED, COMPLETED)"],
            ["RequestedAt", "DATETIME2", "", "NO", "Thời điểm gửi yêu cầu đổi trả"],
            ["ApprovedByUserId", "INT", "FK", "YES", "Nhân viên tiếp nhận duyệt đổi trả tham chiếu Users"],
            ["ApprovedAt", "DATETIME2", "", "YES", "Thời điểm duyệt yêu cầu"],
            ["ReceivedAt", "DATETIME2", "", "YES", "Thời điểm shop nhận lại kiện hàng đổi trả"],
            ["CompletedAt", "DATETIME2", "", "YES", "Thời điểm hoàn tất quy trình đổi trả"],
            ["RefundAmount", "DECIMAL(18,2)", "", "NO", "Tổng số tiền hoàn lại nếu chọn hình thức Trả hàng"]
        ]
    )

    add_p("Bảng 2.28. Cấu trúc bảng ReturnItems (Chi tiết từng món đổi trả & Kiểm định tồn - Mới bổ sung)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ReturnItemId", "INT IDENTITY(1,1)", "PK", "NO", "Mã dòng đổi trả (Khóa chính, tự tăng)"],
            ["ReturnId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Returns(ReturnId)"],
            ["OrderDetailId", "INT", "FK", "NO", "Dòng hàng gốc tham chiếu OrderDetails"],
            ["Quantity", "INT", "", "NO", "Số lượng đổi trả (CHECK > 0, <= Quantity mua)"],
            ["Resolution", "VARCHAR(20)", "", "NO", "Giải pháp xử lý (REFUND: Hoàn tiền, EXCHANGE: Đổi size)"],
            ["ExchangeVariantId", "INT", "FK", "YES", "Biến thể Size/Màu nhận thay thế nếu chọn EXCHANGE"],
            ["ItemCondition", "VARCHAR(30)", "", "YES", "Tình trạng hàng nhận (RESELLABLE, DEFECTIVE, DAMAGED)"],
            ["RestockQuantity", "INT", "", "NO", "Số lượng đủ chuẩn nhập lại kho hàng bán"],
            ["RefundAmount", "DECIMAL(18,2)", "", "NO", "Số tiền hoàn của riêng dòng này"],
            ["Note", "NVARCHAR(500)", "", "YES", "Ghi chú kiểm định tình trạng sản phẩm"]
        ]
    )

    add_p("Bảng 2.29. Cấu trúc bảng ProductReviews (Đánh giá & Bình luận sản phẩm đã mua)")
    add_table_data(
        ["Tên trường", "Kiểu dữ liệu", "Khóa", "Null", "Mô tả"],
        [
            ["ReviewId", "INT IDENTITY(1,1)", "PK", "NO", "Mã đánh giá (Khóa chính, tự tăng)"],
            ["ProductId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Products(ProductId)"],
            ["UserId", "INT", "FK", "NO", "Khóa ngoại tham chiếu Users(UserId)"],
            ["OrderDetailId", "INT", "FK", "YES", "Khóa ngoại tham chiếu OrderDetails (Xác thực đã mua hàng)"],
            ["Rating", "INT", "", "NO", "Điểm số sao đánh giá (CHECK Rating BETWEEN 1 AND 5)"],
            ["Comment", "NVARCHAR(1000)", "", "YES", "Nội dung nhận xét chất liệu, form dáng"],
            ["CreatedAt", "DATETIME2", "", "NO", "Thời điểm gửi đánh giá"],
            ["UpdatedAt", "DATETIME2", "", "YES", "Thời điểm chỉnh sửa đánh giá"],
            ["IsApproved", "BIT", "", "NO", "Trạng thái kiểm duyệt hiển thị (1: Đã duyệt)"],
            ["ApprovedByUserId", "INT", "FK", "YES", "Người duyệt bình luận tham chiếu Users"],
            ["ApprovedAt", "DATETIME2", "", "YES", "Thời điểm duyệt bình luận"]
        ]
    )

    # ================= 2.4 RÀNG BUỘC TOÀN VẸN & NGHIỆP VỤ =================
    add_heading_2("2.4. Các Ràng buộc Toàn vẹn và Quy tắc Nghiệp vụ Cốt lõi")
    add_p("Nhằm bảo đảm CSDL hoạt động an toàn tuyệt đối, tránh thất thoát doanh thu và sai lệch số liệu tồn kho trong môi trường đa người dùng đồng thời, hệ thống triển khai các ràng buộc kỹ thuật sau trên SQL Server:")

    add_p("Không thể tạo 2 biến thể trùng ProductId + SizeId + ColorId trong ProductVariants; mỗi biến thể trong giỏ CartItems hoặc chi tiết phiếu nhập ImportReceiptDetails chỉ xuất hiện đúng 1 dòng; phân quyền RolePermissions và UserRoles có khóa chống gán trùng.", bold_prefix="1. Ràng buộc Khóa Chính & Khóa Duy Nhất (UNIQUE): ")

    add_p("Sử dụng cơ chế Filtered Index của Microsoft SQL Server để vừa cho phép giá trị NULL nhưng khi có dữ liệu thì bắt buộc duy nhất:", bold_prefix="2. Chỉ mục lọc duy nhất (Filtered Unique Index): ")
    add_p("- Users(Email) WHERE Email IS NOT NULL: Cho phép tài khoản không có email, nhưng nếu có thì không được trùng.")
    add_p("- CustomerAddresses(UserId) WHERE IsDefault = 1: Đảm bảo mỗi người dùng chỉ có duy nhất 1 địa chỉ nhận hàng mặc định.")
    add_p("- Products(ProductCode) WHERE ProductCode IS NOT NULL & ProductVariants(SKU) WHERE SKU IS NOT NULL: Quản lý mã vạch SKU chuẩn xác.")
    add_p("- ImportReceipts(ImportCode) WHERE ImportCode IS NOT NULL & Suppliers(SupplierCode) WHERE SupplierCode IS NOT NULL.")

    add_p("ProductVariants.StockQuantity >= 0 (chống tồn kho âm); CartItems.Quantity > 0; OrderDetails.Quantity > 0; ProductReviews.Rating BETWEEN 1 AND 5; Coupons.EndDate > Coupons.StartDate; InventoryTransactions.QuantityDelta <> 0; Coupons bắt buộc chọn đúng 1 trong 2 hình thức giảm giá (% hoặc số tiền cố định qua ràng buộc XOR).", bold_prefix="3. Ràng buộc Miền Giá Trị (CHECK Constraints): ")

    add_p("Cột OrderDetails.TotalPrice tự động tính [Quantity] * [UnitPrice]; ImportReceiptDetails.TotalPrice tự động tính [Quantity] * [ImportPrice], bảo đảm thành tiền luôn khớp chuẩn số học và không tốn công tính toán lại ở tầng ứng dụng.", bold_prefix="4. Cột Dẫn Xuất Tự Động (Computed Columns): ")

    add_p("Mọi đơn hàng khi tạo lập đều chụp lại (Snapshot) đầy đủ 5 thông số tại thời điểm mua: ProductCodeSnapshot, ProductNameSnapshot, SKUSnapshot, SizeNameSnapshot, ColorNameSnapshot. Sau này, dù quản trị viên có sửa đổi tên sản phẩm, đổi bảng size hay tăng giá bán thì dữ liệu lịch sử hóa đơn cũ vẫn được bảo lưu vẹn nguyên 100%.", bold_prefix="5. Nguyên tắc Snapshot Lịch Sử Hóa Đơn: ")

    add_p("Khi khách bấm Đặt hàng (Checkout), hệ thống không trừ thẳng vào StockOnHand mà tạo bản ghi InventoryReservations (Status = 'ACTIVE') trong cùng Transaction. Số lượng có thể bán được tính bằng: AvailableQuantity = StockOnHand - ReservedActive. Khi đơn được xác nhận đóng gói, phần giữ tồn mới chuyển sang CONSUMED và tạo giao dịch xuất kho SALE_OUT vào InventoryTransactions. Nếu đơn bị hủy, chuyển giữ tồn sang RELEASED, hoàn trả tồn kho khả dụng ngay lập tức.", bold_prefix="6. Nguyên tắc Giữ Tồn Nguyên Tử (Atomic Inventory Reservation): ")

    # Lưu cả các vị trí để người dùng tiện tra cứu
    outputPath1 = "BaoCao_Chuong2_ThietKeCSDL.docx"
    outputPath2 = os.path.join("Report", "BaoCao_Chuong2_ThietKeCSDL.docx")
    outputPathBackup = os.path.join("Report", "BaoCao_Chuong2_ThietKeCSDL_29Bang.docx")

    doc.save(outputPath1)
    print(f"[OK] Đã xuất file thành công: {outputPath1}")

    try:
        doc.save(outputPath2)
        print(f"[OK] Đã xuất file thành công: {outputPath2}")
    except PermissionError:
        doc.save(outputPathBackup)
        print(f"[NOTE] File {outputPath2} đang được mở trong Microsoft Word. Đã lưu bản cập nhật 29 bảng mới vào: {outputPathBackup}")

if __name__ == "__main__":
    create_report()
