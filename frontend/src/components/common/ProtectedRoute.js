import React from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { getUser } from '../../utils/auth';
import { useLanguage } from '../../i18n/LanguageContext';

// Component bảo vệ các route yêu cầu đăng nhập
const ProtectedRoute = ({ element }) => {
  const { t } = useLanguage();
  const location = useLocation();
  // Đã đăng nhập và token còn hạn
  if (getUser()) return element;
  
  // Nếu chưa đăng nhập, redirect về trang login với thông tin trang gốc
  return <Navigate to="/login" state={{ from: location.pathname, message: t('auth.redirect.loginToAccess') }} replace />;
};

export default ProtectedRoute;

