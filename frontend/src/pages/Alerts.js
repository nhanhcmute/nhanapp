import React, { useState, useEffect } from 'react';
import { Box, Typography, Button, Checkbox, List, ListItem, ListItemText, IconButton, Paper, Divider, CircularProgress } from '@mui/material';
import DeleteIcon from '@mui/icons-material/Delete';
import NotificationsIcon from '@mui/icons-material/Notifications';
import Sidebar from '../components/layout/Sidebar';
import { toast } from 'react-toastify';
import notificationService from '../services/notificationService';
import { FaPaw } from 'react-icons/fa'; 
import { useLanguage } from '../i18n/LanguageContext';

const Alerts = () => {
  const { t } = useLanguage();
  const [alerts, setAlerts] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Cùng nguồn dữ liệu với chuông thông báo trên Header
  useEffect(() => {
    notificationService.getNotifications(1, 100)
      .then((result) => setAlerts(result.data || []))
      .catch((err) => {
        console.error('Lỗi khi lấy thông báo:', err);
        setError(t('account.alerts.loadFailed'));
      })
      .finally(() => setLoading(false));
  }, []);

  // Gọi API xong mới đổi giao diện, rồi báo cho chuông cập nhật số chưa đọc
  const runAction = async (action, update) => {
    try {
      await action();
      setAlerts(update);
      window.dispatchEvent(new Event('notifications-changed'));
    } catch (err) {
      console.error('Lỗi khi cập nhật thông báo:', err);
      toast.error(t('account.alerts.actionFailed'));
    }
  };

  const handleMarkAsRead = (id) => runAction(
    () => notificationService.markAsRead(id),
    (list) => list.map((item) => (item.id === id ? { ...item, isRead: true } : item)),
  );

  const handleMarkAllAsRead = () => runAction(
    () => notificationService.markAllAsRead(),
    (list) => list.map((item) => ({ ...item, isRead: true })),
  );

  const handleDeleteAlert = (id) => runAction(
    () => notificationService.remove(id),
    (list) => list.filter((item) => item.id !== id),
  );

  const handleDeleteReadAlerts = () => runAction(
    () => notificationService.removeRead(),
    (list) => list.filter((item) => !item.isRead),
  );

  // Cập nhật số lượng thông báo chưa đọc
  const unreadCount = alerts.filter((alert) => !alert.isRead).length;

  // Hàm xử lý hiển thị thời gian hợp lệ
  const formatTimestamp = (timestamp) => {
    const date = new Date(timestamp);
    return isNaN(date.getTime()) ? t('account.alerts.invalidDate') : date.toLocaleString();
  };

  return (
    <Box
      display="flex"
      sx={{
        flexDirection: { xs: 'column', md: 'row' },
        minHeight: '100vh',
        background: 'linear-gradient(135deg, #ffffff 0%, #fff5f7 50%, #ffe8ec 100%)',
      }}
    >
      <Sidebar />
      <Box sx={{ padding: { xs: 2, sm: 3, md: 4 }, maxWidth: '1200px', margin: '0 auto', flexGrow: 1 }}>
        <Box sx={{ width: '100%', mb: 4 }}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 2 }}>
            <FaPaw size={32} color="#ff6b81" />
            <Typography variant="h4" sx={{ color: '#ff6b81', fontWeight: 700 }}>
              {t('account.alerts.title')}
            </Typography>
            <FaPaw size={32} color="#ff6b81" />
          </Box>
          <Typography variant="body1" sx={{ color: '#666', fontWeight: 600 }}>
            {t('account.alerts.unread', { n: unreadCount })}
          </Typography>
        </Box>

        {loading ? (
          <Box sx={{ textAlign: 'center', marginTop: 4 }}>
            <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 2 }}>
              <FaPaw size={32} color="#ff6b81" />
              <CircularProgress sx={{ color: '#ff6b81' }} />
              <FaPaw size={32} color="#ff6b81" />
            </Box>
            <Typography sx={{ color: '#ff6b81', fontWeight: 600, mt: 2 }}>
              {t('account.alerts.loading')}
            </Typography>
          </Box>
        ) : error ? (
          <Paper
            elevation={0}
            sx={{
              p: 4,
              textAlign: 'center',
              backgroundColor: 'rgba(255, 71, 87, 0.1)',
              borderRadius: '20px',
              border: '2px solid rgba(255, 71, 87, 0.2)',
            }}
          >
            <Typography variant="body1" sx={{ color: '#ff4757', fontWeight: 600 }}>
              {error}
            </Typography>
          </Paper>
        ) : (
          <Paper 
            elevation={0}
            sx={{ 
              padding: 4,
              backgroundColor: 'rgba(255, 255, 255, 0.85)',
              backdropFilter: 'blur(10px)',
              borderRadius: '24px',
              border: '2px solid rgba(255, 107, 129, 0.2)',
              boxShadow: '0 8px 24px rgba(255, 107, 129, 0.15)',
            }}
          >
            {alerts.length === 0 ? (
              <Box sx={{ textAlign: 'center', py: 6 }}>
                <FaPaw size={64} color="#ff6b81" style={{ opacity: 0.3, marginBottom: 16 }} />
                <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 600, mb: 1 }}>
                  {t('account.alerts.none')}
                </Typography>
                <Typography variant="body2" sx={{ color: '#666' }}>
                  {t('account.alerts.noneHint')}
                </Typography>
              </Box>
            ) : (
              <>
                <Button
                  variant="contained"
                  onClick={handleMarkAllAsRead}
                  startIcon={<NotificationsIcon />}
                  sx={{
                    marginBottom: 3,
                    backgroundColor: '#ff6b81',
                    color: 'white',
                    borderRadius: '16px',
                    px: 3,
                    py: 1.5,
                    fontWeight: 600,
                    boxShadow: '0 4px 12px rgba(255, 107, 129, 0.3)',
                    '&:hover': {
                      backgroundColor: '#ff4757',
                      transform: 'translateY(-2px)',
                      boxShadow: '0 6px 16px rgba(255, 107, 129, 0.4)',
                    },
                    transition: 'all 0.3s ease',
                  }}
                >
                  {t('account.alerts.markAllRead')}
                </Button>

                <List>
                  {alerts.map((alert) => (
                    <ListItem
                      key={alert.id}
                      sx={{
                        display: 'flex',
                        alignItems: 'center',
                        backgroundColor: alert.isRead 
                          ? 'rgba(255, 255, 255, 0.5)' 
                          : 'rgba(255, 107, 129, 0.1)',
                        marginBottom: 2,
                        borderRadius: '16px',
                        border: '2px solid rgba(255, 107, 129, 0.2)',
                        boxShadow: alert.isRead 
                          ? '0 2px 8px rgba(255, 107, 129, 0.1)' 
                          : '0 4px 12px rgba(255, 107, 129, 0.2)',
                        transition: 'all 0.3s ease',
                        '&:hover': {
                          transform: 'translateX(4px)',
                          boxShadow: '0 6px 16px rgba(255, 107, 129, 0.3)',
                          borderColor: 'rgba(255, 107, 129, 0.4)',
                        },
                      }}
                    >
                      <Checkbox
                        checked={alert.isRead}
                        disabled={alert.isRead}
                        onChange={() => handleMarkAsRead(alert.id)}
                        sx={{
                          marginRight: 2,
                          color: '#ff6b81',
                          '&.Mui-checked, &.Mui-disabled': {
                            color: '#ff6b81',
                          },
                        }}
                      />
                      <ListItemText
                        primary={alert.title}
                        secondary={
                          <>
                            <Typography variant="body2" sx={{ color: alert.isRead ? '#666' : '#333', mb: 0.5, lineHeight: 1.6 }}>
                              {alert.message}
                            </Typography>
                            <Typography variant="caption" sx={{ color: '#888', display: 'flex', alignItems: 'center', gap: 0.5 }}>
                              <FaPaw size={12} color="#ff6b81" />
                              {formatTimestamp(alert.createdAt)}
                            </Typography>
                          </>
                        }
                        primaryTypographyProps={{
                          fontWeight: alert.isRead ? 500 : 700,
                          color: alert.isRead ? '#666' : '#ff6b81',
                        }}
                      />
                      <IconButton
                        onClick={() => handleDeleteAlert(alert.id)}
                        sx={{
                          marginLeft: 'auto',
                          color: '#ff4757',
                          '&:hover': {
                            backgroundColor: 'rgba(255, 71, 87, 0.1)',
                            transform: 'scale(1.1)',
                          },
                          transition: 'all 0.2s ease',
                        }}
                      >
                        <DeleteIcon />
                      </IconButton>
                    </ListItem>
                  ))}
                </List>

                <Divider sx={{ margin: '24px 0', borderColor: 'rgba(255, 107, 129, 0.2)' }} />

                <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
                  <Button
                    variant="outlined"
                    startIcon={<DeleteIcon />}
                    onClick={handleDeleteReadAlerts}
                    sx={{
                      borderColor: '#ff4757',
                      color: '#ff4757',
                      borderRadius: '16px',
                      px: 3,
                      py: 1,
                      fontWeight: 600,
                      '&:hover': {
                        borderColor: '#ff4757',
                        backgroundColor: 'rgba(255, 71, 87, 0.1)',
                        transform: 'translateY(-2px)',
                      },
                      transition: 'all 0.3s ease',
                    }}
                  >
                    {t('account.alerts.deleteRead')}
                  </Button>
                </Box>
              </>
            )}
          </Paper>
        )}
      </Box>
    </Box>
  );
};

export default Alerts;
