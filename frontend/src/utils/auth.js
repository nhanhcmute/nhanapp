import { API_URL } from '../config/api';

// Phiên đăng nhập: thông tin user kèm JWT, lưu trong localStorage.user (các trang khác đọc cùng key này)
const KEY = 'user';

// API đăng nhập / đăng ký / quên mật khẩu không gửi token (token cũ không được làm hỏng việc đăng nhập lại)
const ANONYMOUS = /\/user\.ctr\/(login|signup|send_otp|verify_otp|forgot_password|reset_password|check_username|check_email)$/;

// Thời điểm hết hạn (ms) ghi trong token; 0 nếu token hỏng
const tokenExpiry = (token) => {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    return JSON.parse(atob(payload)).exp * 1000;
  } catch {
    return 0;
  }
};

export const clearSession = () => localStorage.removeItem(KEY);

// User đang đăng nhập với token còn hạn. Phiên hỏng/hết hạn (kể cả phiên cũ chưa có token) bị xóa.
export const getUser = () => {
  const raw = localStorage.getItem(KEY);
  if (!raw) return null;
  try {
    const user = JSON.parse(raw);
    if (user?.token && tokenExpiry(user.token) > Date.now()) return user;
  } catch {
    // dữ liệu hỏng: xóa bên dưới
  }
  clearSession();
  return null;
};

const expireSession = () => {
  clearSession();
  if (window.location.pathname !== '/login') window.location.assign('/login?expired=1');
};

// fetch cho API của backend: tự gắn token, hết phiên thì đưa về trang đăng nhập
export const apiFetch = async (url, options = {}) => {
  const isOurApi = url.startsWith(API_URL) && !ANONYMOUS.test(url.split('?')[0]);
  const hadSession = Boolean(localStorage.getItem(KEY));
  const user = isOurApi ? getUser() : null;

  if (isOurApi && hadSession && !user) {
    expireSession();
    throw new Error('Session expired');
  }
  if (!user) return fetch(url, options);

  const headers = new Headers(options.headers);
  headers.set('Authorization', `Bearer ${user.token}`);
  const response = await fetch(url, { ...options, headers });
  if (response.status === 401) expireSession();
  return response;
};

// Dọn phiên hết hạn ngay khi mở trang, trước khi các component đọc localStorage
getUser();
