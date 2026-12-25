import { useEffect, useState, useCallback } from 'react';
import { getUser } from '../utils/auth';
import { wishlistApi } from '../services/engageService';

// Danh sách id sản phẩm yêu thích dùng chung cho mọi thẻ sản phẩm trên trang (chỉ tải 1 lần mỗi tài khoản).
let ids = new Set();
let loadedFor = null;
const listeners = new Set();
const emit = () => listeners.forEach((fn) => fn());

export const loadWishlist = async () => {
  const user = getUser();
  if (!user) {
    ids = new Set();
    loadedFor = null;
    emit();
    return;
  }
  if (loadedFor === user.id) return;
  loadedFor = user.id;
  try {
    ids = new Set((await wishlistApi.ids()).map(String));
  } catch {
    loadedFor = null; // lần sau thử lại
  }
  emit();
};

export const useWishlist = () => {
  const [, setTick] = useState(0);

  useEffect(() => {
    const listener = () => setTick((n) => n + 1);
    listeners.add(listener);
    loadWishlist();
    // Đăng nhập / đăng xuất phát sự kiện này (xem utils/auth + các trang đăng nhập)
    window.addEventListener('userUpdated', loadWishlist);
    return () => {
      listeners.delete(listener);
      window.removeEventListener('userUpdated', loadWishlist);
    };
  }, []);

  const has = useCallback((productId) => ids.has(String(productId)), []);

  // Trả về true nếu sau khi bấm sản phẩm đang được yêu thích. Cập nhật ngay (lạc quan), lỗi thì hoàn lại và ném lỗi.
  const toggle = useCallback(async (productId) => {
    const id = String(productId);
    const was = ids.has(id);
    if (was) ids.delete(id); else ids.add(id);
    ids = new Set(ids);
    emit();
    try {
      if (was) await wishlistApi.remove(id); else await wishlistApi.add(id);
      return !was;
    } catch (e) {
      if (was) ids.add(id); else ids.delete(id);
      ids = new Set(ids);
      emit();
      throw e;
    }
  }, []);

  return { has, toggle };
};
