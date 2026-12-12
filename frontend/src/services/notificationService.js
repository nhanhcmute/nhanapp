import { API_URL } from "../config/api";
import { apiFetch } from "../utils/auth";

// Người dùng được xác định bằng token, không cần gửi userId
const request = async (path, method = "GET") => {
  const response = await apiFetch(`${API_URL}/api/notifications${path}`, { method });
  const result = await response.json();
  if (!response.ok) throw new Error(result?.message || `HTTP ${response.status}`);
  return result;
};

const notificationService = {
  // Lấy danh sách thông báo
  getNotifications: (page = 1, pageSize = 10) => request(`?page=${page}&pageSize=${pageSize}`),

  // Lấy số lượng thông báo chưa đọc
  getUnreadCount: () => request("/unread-count"),

  // Đánh dấu đã đọc 1 thông báo
  markAsRead: (id) => request(`/${id}/mark-read`, "POST"),

  // Đánh dấu đã đọc tất cả
  markAllAsRead: () => request("/mark-all-read", "POST"),

  // Xóa 1 thông báo / xóa hết thông báo đã đọc
  remove: (id) => request(`/${id}`, "DELETE"),
  removeRead: () => request("/read", "DELETE"),
};

export default notificationService;
