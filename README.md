ĐẶC TẢ NGHIỆP VỤ
Website bán hàng trực tuyến (.NET 8.0)

1. Mục tiêu và phạm vi
•	Cho phép khách hàng xem, chọn, đặt mua và thanh toán sản phẩm.
•	Cho phép quản trị viên quản lý sản phẩm, kho, đơn hàng, khuyến mãi và báo cáo.
•	MVP: danh mục sản phẩm, giỏ hàng, đặt hàng (COD + chuyển khoản/VNPay), quản lý đơn, quản lý kho cơ bản.
•	Ngoài MVP: đánh giá sản phẩm, điểm thưởng, đa kho, marketplace nhiều người bán.

3. Các tác nhân (Actor)
Khách vãng lai: Xem sản phẩm, tìm kiếm, thêm vào giỏ
Khách hàng (đã đăng ký):	Đặt hàng, theo dõi đơn, quản lý địa chỉ, hủy đơn
Nhân viên bán hàng: Xử lý đơn, xác nhận thanh toán, liên hệ khách
Nhân viên kho: Nhập/xuất kho, kiểm kê
Quản trị viên: Toàn quyền (Sản phẩm, giá, khuyến mãi, phân quyền, báo cáo)

5. Các module nghiệp vụ
3.1. Tài khoản và phân quyền
•	Đăng ký bằng email/số điện thoại, xác thực email.
•	Đăng nhập, quên mật khẩu, đổi mật khẩu.
•	Quản lý nhiều địa chỉ giao hàng, đặt một địa chỉ mặc định.
•	Phân quyền theo vai trò (Customer, Sales, Warehouse, Admin).

3.2. Danh mục và sản phẩm
•	Danh mục phân cấp (cha-con), sản phẩm thuộc một hoặc nhiều danh mục.
•	Sản phẩm có biến thể (size, màu), mỗi biến thể có SKU, giá và tồn kho riêng.
•	Tìm kiếm, lọc theo giá/danh mục/thương hiệu, sắp xếp, phân trang.
•	Trạng thái sản phẩm: Nháp, Đang bán, Ngừng bán.

3.3. Giỏ hàng
•	Khách vãng lai có giỏ hàng lưu tạm (session/cookie); khi đăng nhập thì gộp vào giỏ của tài khoản.
•	Thêm, sửa số lượng, xóa sản phẩm; hiển thị tạm tính.

3.4. Khuyến mãi và mã giảm giá
•	Loại: giảm theo %, giảm số tiền cố định, miễn phí vận chuyển.
•	Điều kiện: giá trị đơn tối thiểu, thời gian hiệu lực, số lượt dùng tối đa, mỗi khách dùng tối đa N lần.

3.5. Đặt hàng và thanh toán
•	Quy trình: Giỏ hàng → Nhập địa chỉ → Chọn phương thức giao/thanh toán → Xác nhận → Tạo đơn.
•	Phương thức thanh toán: COD, chuyển khoản, cổng thanh toán (VNPay/MoMo).
•	Phí vận chuyển tính theo khu vực và trọng lượng.

3.6. Quản lý đơn hàng
•	Khách xem lịch sử, chi tiết, trạng thái đơn.
•	Nhân viên xác nhận, đóng gói, bàn giao vận chuyển, xử lý đổi trả/hoàn tiền.

3.7. Quản lý kho
•	Nhập kho (phiếu nhập), xuất kho (tự động theo đơn), kiểm kê, điều chỉnh tồn.
•	Cảnh báo khi tồn kho dưới ngưỡng tối thiểu.

3.8. Báo cáo
•	Doanh thu theo ngày/tháng, sản phẩm bán chạy, đơn theo trạng thái, tồn kho, hiệu quả mã giảm giá.

4. Quy tắc nghiệp vụ (Business Rules)
BR-01: Không cho đặt hàng nếu số lượng vượt tồn kho khả dụng.
BR-02: Khi tạo đơn, hệ thống giữ hàng (reserve) tồn kho; nếu đơn chưa thanh toán sau 30 phút (thanh toán online) thì tự hủy và trả lại tồn.
BR-03: Giá trong đơn là giá chốt tại thời điểm đặt, thay đổi giá sau đó không ảnh hưởng đơn cũ.
BR-04: Mỗi đơn chỉ áp dụng tối đa 1 mã giảm giá; mã không được làm tổng tiền thấp hơn 0.
BR-05: Đơn COD trên 5.000.000đ cần nhân viên gọi xác nhận trước khi giao.
BR-06: Khách chỉ được hủy đơn khi trạng thái là Chờ xác nhận hoặc Đã xác nhận.
BR-07: Chỉ cho đổi trả trong 7 ngày kể từ ngày giao thành công, sản phẩm còn nguyên tình trạng.
BR-08: Đơn hủy hoặc hoàn trả phải cộng lại tồn kho và hoàn tiền nếu đã thanh toán.
BR-09: Sản phẩm Ngừng bán không hiển thị và không thêm được vào giỏ; đơn cũ vẫn giữ nguyên dữ liệu.
BR-10: Mọi thay đổi trạng thái đơn đều ghi lại lịch sử (ai, lúc nào, lý do).

5. Vòng đời đơn hàng
Trạng thái hiện tại - Hành động / điều kiện - Trạng thái tiếp theo
Chờ thanh toán      - Thanh toán xong       - Chờ xác nhận
Chờ thanh toán	Quá hạn 30 phút	Đã hủy
Chờ xác nhận	Nhân viên xác nhận	Đã xác nhận
Chờ xác nhận	Khách/nhân viên hủy	Đã hủy
Đã xác nhận	Bắt đầu đóng gói	Đang đóng gói
Đã xác nhận	Khách/nhân viên hủy	Đã hủy
Đang đóng gói	Bàn giao vận chuyển	Đang giao hàng
Đang giao hàng	Giao thành công	Giao thành công
Đang giao hàng	Giao thất bại (hoàn kho)	Giao thất bại
Giao thành công	Đổi trả trong ≤ 7 ngày	Đã hoàn trả

6. Các thực thể chính (Entity)
•	Người dùng: User, Role, Address
•	Sản phẩm: Category, Product, ProductVariant, ProductImage, Brand
•	Giỏ hàng: Cart, CartItem
•	Đơn hàng: Order, OrderItem, OrderStatusHistory, Payment, Shipment
•	Khuyến mãi: Voucher, VoucherUsage
•	Kho: InventoryItem, StockMovement, StockReservation
Quan hệ cốt lõi: Category 1-n Product 1-n ProductVariant; User 1-n Order 1-n OrderItem; Order 1-n Payment; ProductVariant 1-1 InventoryItem.

7. Use case chính
Khách hàng: RegisterUser, Login, SearchProducts, AddToCart, ApplyVoucher, PlaceOrder, PayOrder, CancelOrder, RequestReturn
Nhân viên: ConfirmOrder, PackOrder, HandOverToCarrier, MarkDelivered, ProcessReturn
Kho: CreateStockReceipt, AdjustStock, ListLowStockItems
Admin: CreateProduct, UpdatePrice, CreateVoucher, AssignRole, GetRevenueReport

8. Yêu cầu phi chức năng
•	Hiệu năng: trang danh sách phản hồi dưới 500ms với 100.000 sản phẩm (index + cache).
•	Đồng thời: chống bán vượt tồn khi nhiều người đặt cùng lúc (optimistic concurrency hoặc transaction + row version).
•	Bảo mật: mã hóa mật khẩu, JWT, chống brute force, không lưu dữ liệu thẻ.
•	Thanh toán: tích hợp phải idempotent (callback gọi lại nhiều lần không tạo trùng giao dịch).
•	Audit: ghi log cho các thao tác nhạy cảm (đổi giá, hủy đơn, điều chỉnh kho).
