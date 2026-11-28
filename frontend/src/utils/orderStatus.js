// Danh sách trạng thái dùng cho các bộ lọc/dropdown hiển thị đơn hàng
export const ORDER_STATUS_FILTERS = [
  { id: 1, status: 'Tất Cả' },
  { id: 2, status: 'Chờ xác nhận' },
  { id: 3, status: 'Chờ lấy hàng' },
  { id: 4, status: 'Chờ giao hàng' },
  { id: 5, status: 'Hoàn thành' },
  { id: 6, status: 'Đã Hủy' },
  { id: 7, status: 'Trả hàng/Hoàn tiền' },
];

// Trạng thái admin được chọn khi đổi trạng thái đơn (value là enum backend).
// Không dùng ORDER_STATUS_FILTERS vì danh sách đó có "Tất Cả" và nhiều nhãn trùng enum,
// gửi lên backend sẽ không parse được. Backend tự chọn đúng nghiệp vụ theo trạng thái đích
// (xác nhận + trừ kho, giao, hoàn tất + thu tiền COD, hủy / hoàn trả + hoàn kho).
export const ADMIN_STATUS_OPTIONS = [
  { value: 'PROCESSING', label: 'Chờ lấy hàng' }, // = xác nhận đơn
  { value: 'PAID', label: 'Đã thanh toán' }, // ghi nhận đã nhận tiền cho đơn online
  { value: 'SHIPPING', label: 'Chờ giao hàng' },
  { value: 'COMPLETED', label: 'Hoàn thành' },
  { value: 'CANCELLED', label: 'Đã Hủy' }, // đơn đang giao / đã giao sẽ thành hoàn trả
];

// Chuẩn hóa status (số hoặc string) về tên enum, VD: 3 -> 'PROCESSING'
export const toOrderStatusEnum = (status) => {
  const enumNames = ['PENDING_PAYMENT', 'PENDING_CONFIRM', 'PAID', 'PROCESSING', 'SHIPPING', 'COMPLETED', 'CANCELLED', 'PAYMENT_FAILED'];
  if (typeof status === 'number' || (typeof status === 'string' && /^\d+$/.test(status))) {
    return enumNames[parseInt(status, 10)] || String(status);
  }
  return status;
};

// Map order status từ enum (số hoặc string) sang tiếng Việt
export const mapOrderStatus = (status) => {
  // Nếu là số (enum value), map từ số sang enum string trước
  let statusKey = status;
  if (typeof status === 'number' || (typeof status === 'string' && /^\d+$/.test(status))) {
    const enumMap = {
      0: 'PENDING_PAYMENT',
      1: 'PENDING_CONFIRM',
      2: 'PAID',
      3: 'PROCESSING',
      4: 'SHIPPING',
      5: 'COMPLETED',
      6: 'CANCELLED',
      7: 'PAYMENT_FAILED',
    };
    statusKey = enumMap[parseInt(status)] || status;
  }

  const statusMap = {
    'PENDING_PAYMENT': 'Chờ thanh toán',
    'PENDING_CONFIRM': 'Chờ xác nhận',
    'PAID': 'Chờ lấy hàng',
    'PROCESSING': 'Chờ lấy hàng',
    'SHIPPING': 'Chờ giao hàng',
    'COMPLETED': 'Hoàn thành',
    'CANCELLED': 'Đã Hủy',
    'PAYMENT_FAILED': 'Thanh toán thất bại',
  };
  return statusMap[statusKey] || status;
};
