import { useCallback, useEffect, useState } from 'react';
import { API_URL } from '../../../config/api';
import { apiFetch } from '../../../utils/auth';

// Gọi API petcare.ctr, trả về phần data; lỗi thì ném Error kèm status
export const petCareApi = async (action, body = {}) => {
  const res = await apiFetch(`${API_URL}/petcare.ctr/${action}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  const result = await res.json().catch(() => null);
  if (!res.ok || result?.status !== 200) {
    const error = new Error(result?.message || `HTTP ${res.status}`);
    error.status = res.status;
    error.code = result?.code;
    throw error;
  }
  return result.data;
};

// Tải dữ liệu khi component hiện ra; reload() để thử lại
export const usePetCareQuery = (action, body) => {
  const bodyKey = JSON.stringify(body || {});
  const [state, setState] = useState({ data: null, loading: true, error: null });
  const [version, setVersion] = useState(0);

  useEffect(() => {
    let cancelled = false;
    setState({ data: null, loading: true, error: null });
    petCareApi(action, JSON.parse(bodyKey))
      .then((data) => { if (!cancelled) setState({ data, loading: false, error: null }); })
      .catch((error) => {
        console.error(`petcare.ctr/${action}`, error);
        if (!cancelled) setState({ data: null, loading: false, error });
      });
    return () => { cancelled = true; };
  }, [action, bodyKey, version]);

  const reload = useCallback(() => setVersion((v) => v + 1), []);
  const setData = useCallback((update) => setState((s) => ({ ...s, data: update(s.data) })), []);

  return { ...state, reload, setData };
};
