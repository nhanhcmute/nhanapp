import React, { createContext, useCallback, useContext, useMemo, useState } from 'react';
import { Snackbar, Alert } from '@mui/material';
import { petCareApi, usePetCareQuery } from '../api/petCareApi';
import { useLanguage } from '../../../i18n/LanguageContext';

const emptyData = { pets: [], vaccines: [], weights: [], visits: [], appointments: [], reminders: [] };

// Mã lỗi từ server có thông báo riêng trong petCare.data.errors.*
const ERROR_CODES = ['slot_taken', 'pet_busy', 'doctor_unavailable', 'time_passed', 'invalid_date', 'cannot_cancel'];

// Id người dùng đã đăng nhập; rỗng = khách, được xem dữ liệu mẫu (chỉ đọc)
const getOwnerId = () => {
  try {
    return JSON.parse(localStorage.getItem('user'))?.id || '';
  } catch {
    return '';
  }
};

const PetCareContext = createContext(null);

export const PetCareProvider = ({ children }) => {
  const { t } = useLanguage();
  const [ownerId] = useState(getOwnerId);
  const { data, loading, error, reload, setData } = usePetCareQuery('get_overview', { ownerId });
  const [toast, setToast] = useState(null);

  const notify = useCallback(
    (message, severity = 'success') => setToast({ message, severity, key: Date.now() }),
    [],
  );

  // Khách chỉ được xem: báo đăng nhập ngay khi bấm nút, không đợi điền xong form
  const requireLogin = useCallback(() => {
    if (!ownerId) notify(t('petCare.data.loginRequired'), 'warning');
    return Boolean(ownerId);
  }, [ownerId, notify, t]);

  // Sau khi ghi, tải lại ngầm (không hiện spinner) để lấy cả dữ liệu server tự sinh (cân nặng, nhắc lịch)
  const refresh = useCallback(async () => {
    try {
      const fresh = await petCareApi('get_overview', { ownerId });
      setData(() => fresh);
    } catch (err) {
      console.warn('Cannot refresh pet care data', err);
    }
  }, [ownerId, setData]);

  // Ghi dữ liệu lên server rồi tải lại. Trả về true nếu thành công; lỗi được báo bằng toast.
  const write = useCallback(async (action, body) => {
    if (!requireLogin()) return false;
    try {
      await petCareApi(action, { ...body, ownerId });
      await refresh();
      return true;
    } catch (err) {
      console.error(`petcare.ctr/${action}`, err);
      notify(t(ERROR_CODES.includes(err.code) ? `petCare.data.errors.${err.code}` : 'petCare.data.saveFailed'), 'error');
      return false;
    }
  }, [ownerId, requireLogin, refresh, notify, t]);

  const actions = useMemo(() => ({
    savePet: ({ id, name, species, breed, sex, birthDate, weight }) =>
      write('save_pet', { id, name, species, breed, sex, weight, birthDate: birthDate || null }),
    addVisit: ({ petId, date, detail }) => write('add_visit', { petId, date, detail }),
    addCareItem: ({ petId, name, date, status, nextDate }) =>
      write('add_care_item', { petId, name, date, status, nextDate: nextDate || null }),
    completeCareItem: (id) => write('complete_care_item', { id }),
    addAppointment: (appointment) => write('create_appointment', appointment),
    cancelAppointment: (id) => write('cancel_appointment', { id }),
  }), [write]);

  const value = useMemo(
    () => ({ ...emptyData, ...data, ownerId, loading, error, reload, notify, requireLogin, ...actions }),
    [data, ownerId, loading, error, reload, notify, requireLogin, actions],
  );

  return (
    <PetCareContext.Provider value={value}>
      {children}
      <Snackbar
        key={toast?.key}
        open={Boolean(toast)}
        autoHideDuration={3500}
        onClose={() => setToast(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        {toast ? (
          <Alert onClose={() => setToast(null)} severity={toast.severity} variant="filled" sx={{ borderRadius: '12px' }}>
            {toast.message}
          </Alert>
        ) : undefined}
      </Snackbar>
    </PetCareContext.Provider>
  );
};

export const usePetCare = () => {
  const ctx = useContext(PetCareContext);
  if (!ctx) throw new Error('usePetCare phải được dùng bên trong PetCareProvider');
  return ctx;
};
