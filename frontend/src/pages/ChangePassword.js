import React, { useState } from 'react';
import { Button, TextField, Container, Typography, Box, Alert } from '@mui/material';
import { useNavigate } from 'react-router-dom';
import Sidebar from '../components/layout/Sidebar';
import { API_URL } from '../config/api';
import { apiFetch, getUser } from '../utils/auth';
import { useLanguage } from '../i18n/LanguageContext';
import { toast } from 'react-toastify';

const ChangePassword = () => {
  const { t } = useLanguage();
  const [oldPassword, setOldPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [error, setError] = useState('');
  const [success, setSuccess] = useState(false);
  const navigate = useNavigate();

  const validatePassword = (password) => {
    const regex = /^(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]{8,}$/;
    return regex.test(password);
  };

  const handleChangePassword = async () => {
    setError('');
    setSuccess(false);

    if (!getUser()) {
      setError(t('auth.errors.notLoggedIn'));
      return;
    }

    if (!oldPassword) {
      setError(t('auth.errors.wrongOldPassword'));
      return;
    }

    if (!newPassword || !validatePassword(newPassword)) {
      setError(t('auth.errors.weakPassword'));
      return;
    }

    if (newPassword !== confirmPassword) {
      setError(t('auth.errors.confirmMismatch'));
      return;
    }

    try {
      const response = await apiFetch(`${API_URL}/user.ctr/change_password`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ old_password: oldPassword, new_password: newPassword }),
      });
      const result = await response.json().catch(() => null);

      if (!response.ok) {
        const key = result?.code === 'wrong_password' ? 'wrongOldPassword' : 'updatePasswordFailed';
        setError(t(`auth.errors.${key}`));
        return;
      }

      setSuccess(true);

      setTimeout(() => {
        toast.success(t('auth.passwordChanged'));
        navigate('/'); // Điều hướng về trang chính sau khi đổi mật khẩu
      }, 2000);
    } catch (err) {
      console.error(err);
      setError(t('auth.errors.updatePasswordFailed'));
    }
  };

  return (
    <Box sx={{ display: 'flex', flexDirection: { xs: 'column', md: 'row' }, minHeight: '100vh', backgroundColor: '#fafafa' }}>
      <Sidebar />
      <Container maxWidth="xs" sx={{ mt: 8 }}>
        <Box
          sx={{
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            padding: 4,
            boxShadow: 3,
            backgroundColor: 'white',
          }}
        >
          <Typography variant="h5" mb={2}>
            {t('auth.changeTitle')}
          </Typography>

          {error && (
            <Alert severity="error" sx={{ mb: 2, width: '100%' }}>
              {error}
            </Alert>
          )}
          {success && (
            <Alert severity="success" sx={{ mb: 2, width: '100%' }}>
              {t('auth.passwordChanged')}
            </Alert>
          )}

          <TextField
            label={t('auth.oldPassword')}
            variant="standard"
            fullWidth
            margin="normal"
            type="password"
            value={oldPassword}
            onChange={(e) => setOldPassword(e.target.value)}
          />
          <TextField
            label={t('auth.newPassword')}
            variant="standard"
            fullWidth
            margin="normal"
            type="password"
            value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)}
          />
          <TextField
            label={t('auth.confirmPassword')}
            variant="standard"
            fullWidth
            margin="normal"
            type="password"
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
          />

          <Button
            variant="outlined"
            fullWidth
            sx={{ mt: 3 , color: 'black' , borderColor: 'black' }}
            onClick={handleChangePassword}
          >
            {t('auth.updatePassword')}
          </Button>
        </Box>
      </Container>
    </Box>
  );
};

export default ChangePassword;
