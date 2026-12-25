import { API_URL } from '../config/api';
import { apiFetch } from '../utils/auth';

// Gọi API REST của các tính năng gắn kết khách hàng (sự kiện, voucher, chăm sóc định kỳ, blog, yêu thích, điểm thưởng).
// Mọi hàm trả về `data`; lỗi (mạng hoặc status != 200) được ném ra với message tiếng Việt từ server để hiện toast.

const parse = async (res, full = false) => {
  let body = null;
  try {
    body = await res.json();
  } catch {
    // body không phải JSON
  }
  if (!res.ok || (body && body.status && body.status !== 200)) {
    const err = new Error(body?.message || `Lỗi ${res.status}`);
    err.status = res.status;
    throw err;
  }
  return full ? body : body?.data;
};

const request = async (path, { method = 'GET', body, form, full = false } = {}) => {
  const options = { method, headers: {} };
  if (form) {
    options.body = form; // multipart: để trình duyệt tự đặt Content-Type
  } else if (body !== undefined) {
    options.headers['Content-Type'] = 'application/json';
    options.body = JSON.stringify(body);
  }
  let res;
  try {
    res = await apiFetch(`${API_URL}${path}`, options);
  } catch (e) {
    if (e.message === 'Session expired') throw e;
    throw new Error('Không kết nối được máy chủ, vui lòng thử lại');
  }
  return parse(res, full);
};

const qs = (params) => {
  const q = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => v !== undefined && v !== null && v !== '' && q.append(k, v));
  const s = q.toString();
  return s ? `?${s}` : '';
};

// Đường dẫn ảnh blog trả về dạng /api/blog/images/{id}
export const blogImageUrl = (path) => (path?.startsWith('http') ? path : `${API_URL}${path}`);

export const eventApi = {
  list: () => request('/api/events'),
  get: (id) => request(`/api/events/${id}`),
};

export const couponApi = {
  available: () => request('/api/coupons/available'),
  mine: () => request('/api/coupons/mine'),
  claim: (code) => request('/api/coupons/claim', { method: 'POST', body: { code } }),
};

export const recommendationApi = {
  get: (limit = 8, petType) => request(`/api/recommendations${qs({ limit, petType })}`),
};

export const wishlistApi = {
  list: () => request('/api/wishlist'),
  ids: () => request('/api/wishlist/ids'),
  add: (productId) => request('/api/wishlist', { method: 'POST', body: { productId } }),
  remove: (productId) => request(`/api/wishlist/${productId}`, { method: 'DELETE' }),
};

export const loyaltyApi = {
  get: () => request('/api/loyalty'),
  redeem: (rewardId) => request('/api/loyalty/redeem', { method: 'POST', body: { rewardId } }),
};

export const careApi = {
  mine: () => request('/api/care-followups/mine'),
};

export const blogApi = {
  posts: ({ sort = 'new', userId, page = 1, pageSize = 10 } = {}) => request(`/api/blog/posts${qs({ sort, userId, page, pageSize })}`),
  create: ({ caption, petName, files }) => {
    const form = new FormData();
    form.append('caption', caption || '');
    if (petName) form.append('petName', petName);
    files.forEach((f) => form.append('images', f));
    return request('/api/blog/posts', { method: 'POST', form });
  },
  remove: (id) => request(`/api/blog/posts/${id}`, { method: 'DELETE' }),
  like: (id) => request(`/api/blog/posts/${id}/like`, { method: 'POST' }),
  report: (id) => request(`/api/blog/posts/${id}/report`, { method: 'POST' }),
  comments: (id) => request(`/api/blog/posts/${id}/comments`),
  addComment: (id, text) => request(`/api/blog/posts/${id}/comments`, { method: 'POST', body: { text } }),
  removeComment: (id) => request(`/api/blog/comments/${id}`, { method: 'DELETE' }),
  petOfWeek: (limit = 3) => request(`/api/blog/pet-of-week${qs({ limit })}`),
};

export const adminApi = {
  customers: {
    list: ({ keyword, page = 1, pageSize = 15 } = {}) => request(`/api/admin/customers${qs({ keyword, page, pageSize })}`),
  },
  notifications: {
    audienceCount: (audience) => request(`/api/admin/notifications/audience-count${qs({ audience })}`),
    history: () => request('/api/admin/notifications/history'),
    send: (body) => request('/api/admin/notifications/send', { method: 'POST', body, full: true }),
  },
  users: {
    list: ({ keyword, role, page = 1, pageSize = 15 } = {}) => request(`/api/admin/users${qs({ keyword, role, page, pageSize })}`),
    setRole: (id, role) => request(`/api/admin/users/${id}/role`, { method: 'PUT', body: { role } }),
    remove: (id) => request(`/api/admin/users/${id}`, { method: 'DELETE' }),
  },
  events: {
    list: () => request('/api/admin/events'),
    create: (body) => request('/api/admin/events', { method: 'POST', body }),
    update: (id, body) => request(`/api/admin/events/${id}`, { method: 'PUT', body }),
    // Trả cả body để lấy message (đã gửi cho bao nhiêu khách / hẹn giờ gửi)
    publish: (id) => request(`/api/admin/events/${id}/publish`, { method: 'POST', full: true }),
    unpublish: (id) => request(`/api/admin/events/${id}/unpublish`, { method: 'POST' }),
    remove: (id) => request(`/api/admin/events/${id}`, { method: 'DELETE' }),
  },
  coupons: {
    list: () => request('/api/admin/coupons'),
    setStatus: (id, status) => request(`/api/admin/coupons/${id}/status${qs({ status })}`, { method: 'POST' }),
  },
  care: {
    list: ({ view, keyword, page, pageSize } = {}) => request(`/api/admin/care-followups${qs({ view, keyword, page, pageSize })}`),
    stats: () => request('/api/admin/care-followups/stats'),
    customers: (q) => request(`/api/admin/care-followups/customers${qs({ q })}`),
    create: (body) => request('/api/admin/care-followups', { method: 'POST', body }),
    update: (id, body) => request(`/api/admin/care-followups/${id}`, { method: 'PUT', body }),
    remind: (id) => request(`/api/admin/care-followups/${id}/remind`, { method: 'POST' }),
    complete: (id, body) => request(`/api/admin/care-followups/${id}/complete`, { method: 'POST', body }),
    skip: (id) => request(`/api/admin/care-followups/${id}/skip`, { method: 'POST' }),
    remove: (id) => request(`/api/admin/care-followups/${id}`, { method: 'DELETE' }),
  },
  blog: {
    posts: ({ reported, page, pageSize } = {}) => request(`/api/blog/admin/posts${qs({ reported: reported ? 'true' : undefined, page, pageSize })}`),
    setVisible: (id, visible) => request(`/api/blog/admin/posts/${id}/visibility${qs({ visible })}`, { method: 'POST' }),
    remove: (id) => request(`/api/blog/posts/${id}`, { method: 'DELETE' }),
  },
};
