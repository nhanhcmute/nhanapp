import { API_URL } from '../config/api';
import { apiFetch } from '../utils/auth';

// Trang frontend để MoMo đưa khách quay về sau khi thanh toán
const getPaymentReturnUrl = () => `${window.location.origin}/payment/result`;

export const paymentService = {
  // Tạo link thanh toán MoMo cho đơn hàng, trả về { status, message, data: { paymentUrl, ... } }
  initPayment: async (orderId, paymentMethod = 'MOMO') => {
    try {
      const response = await apiFetch(`${API_URL}/api/payments/init`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({
          orderId,
          paymentMethod,
          redirectUrl: getPaymentReturnUrl(),
        }),
      });
      return await response.json();
    } catch (error) {
      console.error('Error initializing payment:', error);
      return { status: 500, message: 'Không thể kết nối đến server', data: null };
    }
  },

  // Gửi các query MoMo trả về trên URL cho backend kiểm tra chữ ký và cập nhật đơn.
  // Không tự tin resultCode trên URL vì người dùng có thể sửa tay.
  confirmMoMoReturn: async (queryParams) => {
    try {
      const response = await apiFetch(`${API_URL}/api/payments/momo/return`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(queryParams),
      });
      return await response.json();
    } catch (error) {
      console.error('Error confirming MoMo return:', error);
      return { status: 500, message: 'Không thể kết nối đến server', data: null };
    }
  },

  // Tạo link rồi chuyển hẳn trình duyệt sang trang MoMo. Trả về message lỗi nếu không tạo được.
  redirectToMoMo: async (orderId) => {
    const result = await paymentService.initPayment(orderId, 'MOMO');
    const paymentUrl = result?.data?.paymentUrl;
    if (result?.status === 200 && paymentUrl) {
      window.location.href = paymentUrl;
      return null;
    }
    return result?.message || 'Không tạo được link thanh toán MoMo';
  },
};
