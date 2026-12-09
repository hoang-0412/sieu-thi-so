ĐẶC TẢ NGHIỆP VỤ<br>
Website bán hàng trực tuyến (.NET 8.0)<br><br>

1. Mục tiêu và phạm vi<br>
•	Cho phép khách hàng xem, chọn, đặt mua và thanh toán sản phẩm.<br>
•	Cho phép quản trị viên quản lý sản phẩm, kho, đơn hàng, khuyến mãi và báo cáo.<br>
•	MVP: danh mục sản phẩm, giỏ hàng, đặt hàng (COD + chuyển khoản/VNPay), quản lý đơn, quản lý kho cơ bản.<br>
•	Ngoài MVP: đánh giá sản phẩm, điểm thưởng, đa kho, marketplace nhiều người bán.<br><br>

3. Các tác nhân (Actor)<br>
| Actor | Mô tả |
| --- | --- |
| Khách vãng lai | Xem sản phẩm, tìm kiếm, thêm vào giỏ |
| Khách hàng (đã đăng ký) | Đặt hàng, theo dõi đơn, quản lý địa chỉ, hủy đơn<br> |
Khách vãng lai: Xem sản phẩm, tìm kiếm, thêm vào giỏ<br>
Khách hàng (đã đăng ký):	Đặt hàng, theo dõi đơn, quản lý địa chỉ, hủy đơn<br>
Nhân viên bán hàng: Xử lý đơn, xác nhận thanh toán, liên hệ khách<br>
Nhân viên kho: Nhập/xuất kho, kiểm kê<br>
Quản trị viên: Toàn quyền (Sản phẩm, giá, khuyến mãi, phân quyền, báo cáo)<br><br>

5. Các module nghiệp vụ<br>
3.1. Tài khoản và phân quyền<br>
•	Đăng ký bằng email/số điện thoại, xác thực email.<br>
•	Đăng nhập, quên mật khẩu, đổi mật khẩu.<br>
•	Quản lý nhiều địa chỉ giao hàng, đặt một địa chỉ mặc định.<br>
•	Phân quyền theo vai trò (Customer, Sales, Warehouse, Admin).<br><br>

3.2. Danh mục và sản phẩm<br>
•	Danh mục phân cấp (cha-con), sản phẩm thuộc một hoặc nhiều danh mục.<br>
•	Sản phẩm có biến thể (size, màu), mỗi biến thể có SKU, giá và tồn kho riêng.<br>
•	Tìm kiếm, lọc theo giá/danh mục/thương hiệu, sắp xếp, phân trang.<br>
•	Trạng thái sản phẩm: Nháp, Đang bán, Ngừng bán.<br><br>

3.3. Giỏ hàng<br>
•	Khách vãng lai có giỏ hàng lưu tạm (session/cookie); khi đăng nhập thì gộp vào giỏ của tài khoản.<br>
•	Thêm, sửa số lượng, xóa sản phẩm; hiển thị tạm tính.<br><br>

3.4. Khuyến mãi và mã giảm giá<br>
•	Loại: giảm theo %, giảm số tiền cố định, miễn phí vận chuyển.<br>
•	Điều kiện: giá trị đơn tối thiểu, thời gian hiệu lực, số lượt dùng tối đa, mỗi khách dùng tối đa N lần.<br><br>

3.5. Đặt hàng và thanh toán<br>
•	Quy trình: Giỏ hàng → Nhập địa chỉ → Chọn phương thức giao/thanh toán → Xác nhận → Tạo đơn.<br>
•	Phương thức thanh toán: COD, chuyển khoản, cổng thanh toán (VNPay/MoMo).<br>
•	Phí vận chuyển tính theo khu vực và trọng lượng.<br><br>

3.6. Quản lý đơn hàng<br>
•	Khách xem lịch sử, chi tiết, trạng thái đơn.<br>
•	Nhân viên xác nhận, đóng gói, bàn giao vận chuyển, xử lý đổi trả/hoàn tiền.<br><br>

3.7. Quản lý kho<br>
•	Nhập kho (phiếu nhập), xuất kho (tự động theo đơn), kiểm kê, điều chỉnh tồn.<br>
•	Cảnh báo khi tồn kho dưới ngưỡng tối thiểu.<br><br>

3.8. Báo cáo<br>
•	Doanh thu theo ngày/tháng, sản phẩm bán chạy, đơn theo trạng thái, tồn kho, hiệu quả mã giảm giá.<br><br>

4. Quy tắc nghiệp vụ (Business Rules)<br>
BR-01: Không cho đặt hàng nếu số lượng vượt tồn kho khả dụng.<br>
BR-02: Khi tạo đơn, hệ thống giữ hàng (reserve) tồn kho; nếu đơn chưa thanh toán sau 30 phút (thanh toán online) thì tự hủy và trả lại tồn.<br>
BR-03: Giá trong đơn là giá chốt tại thời điểm đặt, thay đổi giá sau đó không ảnh hưởng đơn cũ.<br>
BR-04: Mỗi đơn chỉ áp dụng tối đa 1 mã giảm giá; mã không được làm tổng tiền thấp hơn 0.<br>
BR-05: Đơn COD trên 5.000.000đ cần nhân viên gọi xác nhận trước khi giao.<br>
BR-06: Khách chỉ được hủy đơn khi trạng thái là Chờ xác nhận hoặc Đã xác nhận.<br>
BR-07: Chỉ cho đổi trả trong 7 ngày kể từ ngày giao thành công, sản phẩm còn nguyên tình trạng.<br>
BR-08: Đơn hủy hoặc hoàn trả phải cộng lại tồn kho và hoàn tiền nếu đã thanh toán.<br>
BR-09: Sản phẩm Ngừng bán không hiển thị và không thêm được vào giỏ; đơn cũ vẫn giữ nguyên dữ liệu.<br>
BR-10: Mọi thay đổi trạng thái đơn đều ghi lại lịch sử (ai, lúc nào, lý do).<br><br>

5. Vòng đời đơn hàng<br>
Trạng thái hiện tại - Hành động / điều kiện - Trạng thái tiếp theo<br>
Chờ thanh toán      - Thanh toán xong       - Chờ xác nhận<br>
Chờ thanh toán	Quá hạn 30 phút	Đã hủy<br>
Chờ xác nhận	Nhân viên xác nhận	Đã xác nhận<br>
Chờ xác nhận	Khách/nhân viên hủy	Đã hủy<br>
Đã xác nhận	Bắt đầu đóng gói	Đang đóng gói<br>
Đã xác nhận	Khách/nhân viên hủy	Đã hủy<br>
Đang đóng gói	Bàn giao vận chuyển	Đang giao hàng<br>
Đang giao hàng	Giao thành công	Giao thành công<br>
Đang giao hàng	Giao thất bại (hoàn kho)	Giao thất bại<br>
Giao thành công	Đổi trả trong ≤ 7 ngày	Đã hoàn trả<br><br>

6. Các thực thể chính (Entity)<br>
•	Người dùng: User, Role, Address<br>
•	Sản phẩm: Category, Product, ProductVariant, ProductImage, Brand<br>
•	Giỏ hàng: Cart, CartItem<br>
•	Đơn hàng: Order, OrderItem, OrderStatusHistory, Payment, Shipment<br>
•	Khuyến mãi: Voucher, VoucherUsage<br>
•	Kho: InventoryItem, StockMovement, StockReservation<br>
Quan hệ cốt lõi: Category 1-n Product 1-n ProductVariant; User 1-n Order 1-n OrderItem; Order 1-n Payment; ProductVariant 1-1 InventoryItem.<br><br>

7. Use case chính<br>
Khách hàng: RegisterUser, Login, SearchProducts, AddToCart, ApplyVoucher, PlaceOrder, PayOrder, CancelOrder, RequestReturn<br>
Nhân viên: ConfirmOrder, PackOrder, HandOverToCarrier, MarkDelivered, ProcessReturn<br>
Kho: CreateStockReceipt, AdjustStock, ListLowStockItems<br>
Admin: CreateProduct, UpdatePrice, CreateVoucher, AssignRole, GetRevenueReport<br><br>

8. Yêu cầu phi chức năng<br>
•	Hiệu năng: trang danh sách phản hồi dưới 500ms với 100.000 sản phẩm (index + cache).<br>
•	Đồng thời: chống bán vượt tồn khi nhiều người đặt cùng lúc (optimistic concurrency hoặc transaction + row version).<br>
•	Bảo mật: mã hóa mật khẩu, JWT, chống brute force, không lưu dữ liệu thẻ.<br>
•	Thanh toán: tích hợp phải idempotent (callback gọi lại nhiều lần không tạo trùng giao dịch).<br>
•	Audit: ghi log cho các thao tác nhạy cảm (đổi giá, hủy đơn, điều chỉnh kho).<br>
