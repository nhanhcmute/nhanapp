import React, { useState, useEffect } from 'react';
import { Button, TextField, Container, Typography, Box, Alert, Modal, Fade, Backdrop } from '@mui/material';
import { FaGoogle, FaFacebook, FaGithub, FaPaw } from 'react-icons/fa';
import { useNavigate, useLocation } from 'react-router-dom';
import { API_URL } from '../config/api';
import { useLanguage } from '../i18n/LanguageContext';
import { apiFetch } from '../utils/auth';

// Chrome tự tô nền vàng/trắng cho input khi autofill hoặc khi chọn gợi ý đã lưu,
// đè lên theme nền tối trong suốt của form. Dùng "mẹo" box-shadow inset để che nền
// đó bằng màu trong suốt, và transition dài để Chrome không kịp chuyển màu nền gốc.
const autofillFixSx = {
  "& input:-webkit-autofill, & input:-webkit-autofill:hover, & input:-webkit-autofill:focus, & input:-webkit-autofill:active": {
    WebkitTextFillColor: "white",
    WebkitBoxShadow: "0 0 0px 1000px transparent inset",
    boxShadow: "0 0 0px 1000px transparent inset",
    caretColor: "white",
    transition: "background-color 5000s ease-in-out 0s",
  },
};

const LoginPage = () => {
  const { t } = useLanguage();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [success, setSuccess] = useState(false);
  const [forgotPassword, setForgotPassword] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [resetUsername, setResetUsername] = useState('');
  const [resetEmail, setResetEmail] = useState('');
  const [isSendingOTP, setIsSendingOTP] = useState(false);
  const [isLoggingIn, setIsLoggingIn] = useState(false);
  const [greeting, setGreeting] = useState('');
  const navigate = useNavigate();
  const location = useLocation();
  
  // Lấy thông tin từ location.state (khi bị redirect từ ProtectedRoute)
  const from = location.state?.from || '/';
  const redirectMessage = location.state?.message
    || (new URLSearchParams(location.search).get('expired') ? t('auth.redirect.sessionExpired') : undefined);

  const handleLogin = async () => {
    if (isLoggingIn) return; // tránh bấm đúp khi server đang phản hồi chậm
    setError('');
    setSuccess(false);

    if (!username || !password) {
      setError(t('auth.errors.needUserPass'));
      return;
    }

    setIsLoggingIn(true);
    try {
      const response = await apiFetch(`${API_URL}/user.ctr/login`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({
          username: username,
          password: password
        })
      });

      const result = await response.json();

      if (result.status === 200) {
      setSuccess(true);
        localStorage.setItem('user', JSON.stringify(result.data));

        // Navigate dựa trên role từ backend (1 = Admin, 2 = User)
        if (result.data.role === 1) {
          setTimeout(() => {
            navigate('/admin');
          }, 2000);
        } else {
          // Nếu có trang gốc muốn truy cập, redirect về đó, nếu không thì về trang chủ
          const redirectTo = from && from !== '/login' ? from : '/';
          setTimeout(() => {
            navigate(redirectTo);
          }, 2000);
        }
      } else {
        setError(result.message);
      }
    } catch (err) {
      setError(t('auth.errors.loginFailed'));
      console.error('Login error:', err);
    } finally {
      setIsLoggingIn(false);
    }
  };

  useEffect(() => {
    const hours = new Date().getHours();
    if (hours < 12) {
      setGreeting('morning');
    } else if (hours < 18) {
      setGreeting('afternoon');
    } else {
      setGreeting('evening');
    }
  }, []);

  const handleForgotPassword = async () => {
    if (isSubmitting) return; 
    setIsSubmitting(true);
    setIsSendingOTP(true);
    setError('');
    setSuccess(false);

    if (!resetUsername || !resetEmail) {
      setError(t('auth.errors.needUserEmail'));
      setIsSubmitting(false);
      setIsSendingOTP(false);
      return;
    }

    try {
      const response = await apiFetch(`${API_URL}/user.ctr/forgot_password`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({
          username: resetUsername,
          email: resetEmail
        })
      });

      const result = await response.json();

      if (result.status === 200) {
        setSuccess(true);
        // Chuyển đến màn hình verify OTP riêng
        navigate('/verify-otp', {
          state: {
            email: resetEmail,
            username: resetUsername,
            type: 'forgot_password'
          }
        });
      } else {
        setError(result.message);
      }
    } catch (err) {
      setError(t('auth.errors.resetRequestFailed'));
      console.error('Forgot password error:', err);
    } finally {
      setIsSubmitting(false);
      setIsSendingOTP(false);
    }
  };


  const handleKeyDown = (e) => {
    if (e.key === 'Enter') {
      handleLogin();
    }
  };

  // Get user information from localStorage (if logged in)
  const user = JSON.parse(localStorage.getItem('user'));

  return (
    <Box
      sx={{
        width: '100%',
        height: { xs: 'auto', md: '100vh' },
        boxSizing: 'border-box',
        minHeight: '100vh',
        display: 'flex',
        flexDirection: { xs: 'column', md: 'row' },
        justifyContent: 'center',
        alignItems: 'center',
        background: 'url(/bao.jpg) no-repeat center center',
        backgroundSize: 'cover',
        position: 'absolute',
        top: 0,
        left: 0,
        right: 0,
        bottom: 0,
        overflow: 'auto',
        py: 4,
      }}
    >
      {/* Lời chào trang trí - chỉ hiện từ md trở lên để nhường chỗ cho form đăng nhập trên mobile/tablet */}
      <Box
        sx={{
          display: { xs: 'none', md: 'block' },
          flex: 1,
          minWidth: 0, // cho phép chữ tự xuống dòng khi màn hình hẹp, không tràn sang form
          my: 'auto',
          pl: { md: 4, lg: 10 },
          pb: { md: '15vh' },
        }}
      >
        <div>
          <Typography
            variant="h3"
            sx={{
              fontFamily: "'Dancing Script', cursive",
              fontSize: { md: '32px', lg: '40px' },
              fontWeight: 'bold',
              textShadow: '2px 2px 15px rgba(0, 0, 0, 0.7)',
              background: 'linear-gradient(45deg, #ff5f6d, #ffc3a0)',
              WebkitBackgroundClip: 'text',
              color: 'transparent',
              letterSpacing: '5px',
              textTransform: 'uppercase',
              animation: 'fadeIn 2s ease-in-out',
              lineHeight: 1.2,
            }}
          >
            {greeting && t(`auth.greet.${greeting}`)},
          </Typography>
          <Typography
            variant="h3"
            sx={{
              fontFamily: "'Dancing Script', cursive",
              fontSize: { md: '32px', lg: '40px' },
              fontWeight: 'bold',
              textShadow: '2px 2px 15px rgba(0, 0, 0, 0.7)',
              background: 'linear-gradient(45deg, #ff5f6d, #ffc3a0)',
              WebkitBackgroundClip: 'text',
              color: 'transparent',
              letterSpacing: '5px',
              textTransform: 'uppercase',
              animation: 'fadeIn 2s ease-in-out',
              lineHeight: 1.2,
            }}
          >
            {t('auth.welcome')}
          </Typography>
        </div>
      </Box>
      <Container
        maxWidth="xs"
        sx={{
          display: 'flex',
          justifyContent: 'center',
          width: { xs: '100%', md: 420 },
          flexShrink: 0,
          my: 'auto', // canh giữa theo chiều dọc, màn hình thấp thì cuộn được thay vì bị cắt
          mx: { md: 0 },
          mr: { md: '40px' },
          px: 2,
        }}
      >
        <Box
          sx={{
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            padding: 4,
            borderRadius: '24px',
            boxShadow: '0 8px 32px rgba(255, 107, 129, 0.3)',
            backgroundColor: 'rgba(255, 255, 255, 0.25)',
            backdropFilter: 'blur(10px)',
            border: '2px solid rgba(255, 255, 255, 0.3)',
            color: 'white',
          }}
          onKeyDown={handleKeyDown}
          tabIndex={0}
        >
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 2 }}>
            <FaPaw size={28} color="#ff6b81" />
            <Typography variant="h5" color='white' sx={{ fontWeight: 600 }}>
              {t('auth.login')}
            </Typography>
            <FaPaw size={28} color="#ff6b81" />
          </Box>

          {/* Hiển thị thông báo khi bị redirect từ protected route */}
          {redirectMessage && (
            <Alert severity="warning" sx={{ mb: 2, width: '100%', borderRadius: '12px' }}>
              {redirectMessage}
            </Alert>
          )}

          {error && (
            <Alert severity="error" sx={{ mb: 2, width: '100%', borderRadius: '12px' }}>
              {error}
            </Alert>
          )}

          {success && (
            <Alert severity="success" sx={{ mb: 2, width: '100%', borderRadius: '12px' }}>
              {t('auth.loginSuccess')}
            </Alert>
          )}

          {/* Display user info if logged in */}
          {user && (
            <Alert severity="info" sx={{ mb: 2, width: '100%' }}>
              {t('auth.greeting', { name: user.name || user.username })}
            </Alert>
          )}
          <Box sx={{ backgroundColor: "transparent", width: "100%" }}>
            <form autoComplete="off">
              <TextField
                label={t('auth.username')}
                variant="standard"
                color="white"
                fullWidth
                margin="normal"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                sx={{
                  "& .MuiInputBase-root": {
                    color: "white",
                    backgroundColor: "transparent !important",
                  },
                  "& .MuiInputLabel-root": {
                    color: "white",
                  },

                  "& .MuiInput-underline:before": {
                    borderBottom: "1px solid white",
                  },
                  "& .MuiInput-underline.Mui-focused:before": {
                    borderBottom: "1px solid #ffffff",
                  },
                  "& .MuiInput-underline.Mui-focused": {
                    borderBottom: "1px solid #ffffff",
                  },
                  "& .MuiInput-underline:hover:not(.Mui-disabled):before": {
                        borderBottom: "2px solid #ffffff",
                      },

                  ...autofillFixSx,
                }}
              />
            </form>
          </Box>

          <TextField
            label={t('auth.password')}
            variant="standard"
            color="white"
            fullWidth
            margin="normal"
            type='password'
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            sx={{
              "& .MuiInputBase-root": {
                color: "white",
              },
              "& .MuiInputLabel-root": {
                color: "white",
              },
              "& .MuiInput-underline:before": {
                borderBottom: "1px solid white",
              },
              "& .MuiInput-underline.Mui-focused:before": {
                borderBottom: "1px solid #ffffff",
              },
              "& .MuiInput-underline.Mui-focused": {
                borderBottom: "1px solid #ffffff",
              },
              "& .MuiInput-underline:hover:not(.Mui-disabled):before": {
                        borderBottom: "2px solid #ffffff",
                      },
              ...autofillFixSx,
            }}
          />

          <Button
            variant="contained"
            fullWidth
            sx={{ 
              mt: 2,
              backgroundColor: '#ff6b81',
              color: 'white',
              borderRadius: '12px',
              padding: '12px',
              fontWeight: 600,
              fontSize: '16px',
              textTransform: 'none',
              boxShadow: '0 4px 12px rgba(255, 107, 129, 0.4)',
              '&:hover': {
                backgroundColor: '#ff4757',
                boxShadow: '0 6px 16px rgba(255, 107, 129, 0.6)',
                transform: 'translateY(-2px)',
              },
              transition: 'all 0.3s ease',
            }}
            onClick={handleLogin}
            disabled={isLoggingIn}
          >
            {isLoggingIn ? `⏳ ${t('auth.verifying')}` : `🐾 ${t('auth.login')}`}
          </Button>
          <div style={{ display: 'flex', justifyContent: 'center', marginTop: '16px' }}>
            <Button
              variant="text"
              color="white"
              sx={{ mx: 1 }}
            >
              <FaGoogle size={20} style={{ marginRight: '8px' }} />
            </Button>

            <Button
              variant="text"
              color="white"
              sx={{ mx: 1 }}
            >
              <FaFacebook size={20} style={{ marginRight: '8px' }} />
            </Button>

            <Button
              variant="text"
              color="white"
              sx={{ mx: 1 }}
            >
              <FaGithub size={20} style={{ marginRight: '8px' }} />
            </Button>
          </div>
          <Button
            variant="text"
            sx={{ 
              mt: 2,
              color: 'white',
              textTransform: 'none',
              fontWeight: 500,
              '&:hover': {
                backgroundColor: 'rgba(255, 255, 255, 0.1)',
              },
            }}
            onClick={() => {
              setForgotPassword(true);
              setResetUsername('');
              setResetEmail('');
              setError('');
              setSuccess(false);
            }}
          >
            {`🔑 ${t('auth.forgotPassword')}`}
          </Button>

          <Button
            variant="outlined"
            fullWidth
            sx={{ 
              mt: 2,
              color: 'white',
              borderColor: 'rgba(255, 255, 255, 0.5)',
              borderRadius: '12px',
              padding: '10px',
              textTransform: 'none',
              fontWeight: 600,
              '&:hover': {
                borderColor: 'white',
                backgroundColor: 'rgba(255, 255, 255, 0.1)',
              },
            }}
            onClick={() => navigate('/signup')}
          >
            {`🐶 ${t('auth.noAccount')}`}
          </Button>
        </Box>

        {/* Forgot password modal */}
        <Modal
          open={forgotPassword}
          onClose={() => setForgotPassword(false)}
          closeAfterTransition
          BackdropComponent={Backdrop}
          BackdropProps={{
            timeout: 500,
          }}
        >
          <Fade in={forgotPassword}>
            <Box
              sx={{
                position: 'absolute',
                top: '50%',
                left: '50%',
                transform: 'translate(-50%, -50%)',
                width: { xs: '90%', sm: 350 },
                bgcolor: 'background.paper',
                backgroundColor: 'rgba(255, 255, 255, 0.95)',
                backdropFilter: 'blur(10px)',
                borderRadius: '24px',
                boxShadow: '0 8px 32px rgba(255, 107, 129, 0.3)',
                padding: 4,
                display: 'flex',
                flexDirection: 'column',
                alignItems: 'center',
                border: '2px solid rgba(255, 107, 129, 0.3)',
              }}
            >
              <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 3 }}>
                <FaPaw size={24} color="#ff6b81" />
                <Typography variant="h6" color='#ff6b81' sx={{ fontWeight: 600 }}>
                  {t('auth.forgotTitle')}
                </Typography>
              </Box>
              <Box sx={{ backgroundColor: "transparent", width: "100%" }}>
  <form autoComplete="off">
    {/* Ô nhập Tên đăng nhập */}
    <TextField
      label={t('auth.username')}
      variant="standard"
      fullWidth
      margin="normal"
      value={resetUsername}
      onChange={(e) => setResetUsername(e.target.value)}
      sx={{
        "& .MuiInputBase-root": {
          color: "#ff6b81", 
        },
        "& .MuiInputLabel-root": {
          color: "#ff6b81",
        },
        "& .MuiInput-underline:before": {
          borderBottom: "2px solid #ff6b81",
        },
        "& .MuiInput-underline:after": {
          borderBottom: "2px solid #ff4757",
        },
        "& .MuiInput-underline:hover:not(.Mui-disabled):before": {
          borderBottom: "2px solid #ff6b81",
        },
      }}
    />
                  <TextField
                    label={t('auth.email')}
                    variant="standard"
                    fullWidth
                    margin="normal"
                    value={resetEmail}
                    onChange={(e) => setResetEmail(e.target.value)}
                    sx={{
                      "& .MuiInputBase-root": {
                        color: "#ff6b81",
                      },
                      "& .MuiInputLabel-root": {
                        color: "#ff6b81",
                      },
                      "& .MuiInput-underline:before": {
                        borderBottom: "2px solid #ff6b81",
                      },
                      "& .MuiInput-underline:after": {
                        borderBottom: "2px solid #ff4757",
                      },
                      "& .MuiInput-underline:hover:not(.Mui-disabled):before": {
                        borderBottom: "2px solid #ff6b81",
                      },
                    }}
                  />
                </form>
              </Box>
              <Button
                variant="contained"
                fullWidth
                sx={{
                  mt: 3,
                  backgroundColor: "#ff6b81",
                  color: "white",
                  borderRadius: "12px",
                  padding: "12px",
                  fontWeight: 600,
                  textTransform: "none",
                  boxShadow: "0 4px 12px rgba(255, 107, 129, 0.4)",
                  "&:hover": {
                    backgroundColor: "#ff4757",
                    boxShadow: "0 6px 16px rgba(255, 107, 129, 0.6)",
                  },
                  "&:disabled": {
                    backgroundColor: "#ffb3c1",
                    color: "white",
                  },
                }}
                onClick={handleForgotPassword}
                disabled={isSendingOTP}
              >
                {isSendingOTP ? `📧 ${t('auth.sending')}` : `🚀 ${t('auth.sendOtp')}`}
              </Button>
            </Box>
          </Fade>
        </Modal>
      </Container>
    </Box >
  );
};

export default LoginPage;
