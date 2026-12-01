# Tài khoản mẫu của hệ thống BusBooking

Các tài khoản này được tạo tự động (`BusBooking.Server/Data/DbSeeder.cs`) khi server khởi động lần đầu với database trống.

**Mật khẩu chung cho tất cả tài khoản:** `Matkhau@123`

## Admin (quản trị toàn hệ thống)

| Họ tên | Email | Số điện thoại |
|---|---|---|
| Quản Trị Viên Hệ Thống | `admin@nhaxe.vn` | 0901000001 |
| Đỗ Minh Quản Lý | `quanly@nhaxe.vn` | 0901000005 |

Dùng để: tổng quan, quản lý chuyến, tuyến, xe & bảo trì, vé, phân quyền, báo cáo doanh thu.

## Staff (nhân viên điều hành: tài xế / phụ xe)

| Họ tên | Email | Số điện thoại | Chuyến mẫu |
|---|---|---|---|
| Trần Văn B | `staff@nhaxe.vn` | 0901000002 | Tài xế CH0101, CH0301 |
| Lê Văn C | `driver2@nhaxe.vn` | 0901000004 | Tài xế CH0201 |
| Hoàng Văn Dũng | `driver3@nhaxe.vn` | 0901000006 | Tài xế CH0102 |
| Võ Thanh Tùng | `driver4@nhaxe.vn` | 0901000007 | Chưa phân công (dùng để thêm chuyến) |
| Ngô Văn Phúc | `phuxe1@nhaxe.vn` | 0901000008 | Phụ xe CH0101, CH0301 |
| Bùi Quốc Huy | `phuxe2@nhaxe.vn` | 0901000009 | Phụ xe CH0102 |

Dùng để: quản lý xe & lịch bảo trì (chỉ thấy menu Tổng quan và Xe & Bảo trì).

## Support (hỗ trợ khách hàng / trực quầy)

| Họ tên | Email | Số điện thoại |
|---|---|---|
| Phạm Thị Hỗ Trợ | `support@nhaxe.vn` | 0901000003 |
| Trịnh Thu Hà | `support2@nhaxe.vn` | 0901000010 |

Dùng để: trực quầy (sơ đồ ghế, bán vé tại quầy, hủy vé), tra cứu khách hàng, tiếp nhận yêu cầu & chat hỗ trợ khách hàng realtime.

## Khách hàng

| Họ tên | Email | Số điện thoại | Ghi chú |
|---|---|---|---|
| Nguyễn Văn A | `nguyenvana@gmail.com` | 0901234567 | Có sẵn 1 vé đã thanh toán, thông báo và 1 yêu cầu hỗ trợ |
| Trần Thị Bình | `tranthibinh@gmail.com` | 0912345678 | Tài khoản trống |
| Lê Hoàng Cường | `lehoangcuong@gmail.com` | 0923456789 | Tài khoản trống |
| Phạm Ngọc Dung | `phamngocdung@gmail.com` | 0934567890 | Tài khoản trống |
| Đặng Quốc Em | `dangquocem@gmail.com` | 0945678901 | Tài khoản trống |

Dùng để: tìm chuyến, chọn ghế, thanh toán, xem vé, chat hỗ trợ. Nhiều khách hàng giúp demo nhiều người đặt cùng một chuyến hoặc chat với Support cùng lúc.

## Lưu ý

- Các email trên là email mẫu, **không nhận được thư thật**. Muốn thử chức năng gửi mail (OTP đăng ký, quên mật khẩu, hóa đơn) thì hãy **đăng ký tài khoản khách hàng mới bằng email thật** của bạn.
- Cách bật gửi mail thật: xem mục *Cấu hình gửi email thật* trong `README.md`.
- Tài khoản mẫu chỉ được tạo khi database **trống**. Database đã có dữ liệu từ trước thì phải xóa `BusBookingDb` rồi chạy lại server mới có các tài khoản mới.
- Đây là mật khẩu cho môi trường học tập/demo. Nếu triển khai thật, hãy đổi mật khẩu các tài khoản này.
