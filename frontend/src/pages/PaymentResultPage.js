import React, { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { Box, Button, CircularProgress, Container, Paper, Typography } from '@mui/material';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import ErrorIcon from '@mui/icons-material/Error';
import { FaPaw } from 'react-icons/fa';
import { paymentService } from '../services/paymentService';
import { toast } from 'react-toastify';

// Trang MoMo chuyển khách về sau khi thanh toán (redirectUrl).
// Kết quả trên URL chỉ để tham khảo: gửi toàn bộ query cho backend kiểm tra chữ ký rồi mới hiển thị.
const PaymentResultPage = () => {
  const location = useLocation();
  const navigate = useNavigate();
  const [loading, setLoading] = useState(true);
  const [result, setResult] = useState(null); // { paid, message, orderId, orderCode, totalAmount }
  const [retrying, setRetrying] = useState(false);
  // React StrictMode chạy effect 2 lần khi dev, tránh gửi xác nhận 2 lần
  const confirmedRef = useRef(false);

  useEffect(() => {
    if (confirmedRef.current) return;
    confirmedRef.current = true;

    const params = Object.fromEntries(new URLSearchParams(location.search).entries());
    if (!params.signature) {
      setResult({ paid: false, message: 'Không có thông tin kết quả thanh toán.' });
      setLoading(false);
      return;
    }

    const confirm = async () => {
      const response = await paymentService.confirmMoMoReturn(params);
      const data = response?.data || {};
      setResult({
        paid: response?.status === 200 && data.paid === true,
        message: response?.message || 'Không xác nhận được kết quả thanh toán',
        orderId: data.orderId,
        orderCode: data.orderCode,
        totalAmount: data.totalAmount,
      });
      setLoading(false);
    };
    confirm();
  }, [location.search]);

  const handleRetry = async () => {
    if (!result?.orderId) return;
    setRetrying(true);
    const error = await paymentService.redirectToMoMo(result.orderId);
    if (error) {
      toast.error(error);
      setRetrying(false);
    }
  };

  return (
    <Box
      sx={{
        minHeight: '70vh',
        display: 'flex',
        alignItems: 'center',
        background: 'linear-gradient(135deg, #ffffff 0%, #fff5f7 50%, #ffe8ec 100%)',
      }}
    >
      <Container maxWidth="sm" sx={{ py: 6 }}>
        <Paper
          elevation={0}
          sx={{
            p: { xs: 3, sm: 5 },
            textAlign: 'center',
            backgroundColor: 'rgba(255, 255, 255, 0.9)',
            borderRadius: '24px',
            border: '2px solid rgba(255, 107, 129, 0.2)',
            boxShadow: '0 8px 24px rgba(255, 107, 129, 0.15)',
          }}
        >
          {loading ? (
            <>
              <CircularProgress sx={{ color: '#ff6b81', mb: 2 }} />
              <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 600 }}>
                Đang xác nhận kết quả thanh toán...
              </Typography>
            </>
          ) : (
            <>
              {result?.paid ? (
                <CheckCircleIcon sx={{ fontSize: 72, color: '#4caf50', mb: 1 }} />
              ) : (
                <ErrorIcon sx={{ fontSize: 72, color: '#f44336', mb: 1 }} />
              )}
              <Typography variant="h5" sx={{ color: '#ff6b81', fontWeight: 700, mb: 1 }}>
                {result?.paid ? 'Thanh toán thành công!' : 'Thanh toán chưa thành công'}
              </Typography>
              {result?.orderCode && (
                <Typography variant="body1" sx={{ color: '#666', mb: 0.5 }}>
                  Đơn hàng #{result.orderCode}
                  {typeof result.totalAmount === 'number' && ` · ${result.totalAmount.toLocaleString('vi-VN')} VND`}
                </Typography>
              )}
              <Typography variant="body2" sx={{ color: '#666', mb: 3 }}>
                {result?.message}
              </Typography>

              <Box sx={{ display: 'flex', gap: 2, justifyContent: 'center', flexWrap: 'wrap' }}>
                {!result?.paid && result?.orderId && (
                  <Button
                    variant="contained"
                    onClick={handleRetry}
                    disabled={retrying}
                    sx={{
                      backgroundColor: '#ff6b81',
                      borderRadius: '12px',
                      fontWeight: 700,
                      '&:hover': { backgroundColor: '#ff4757' },
                    }}
                  >
                    {retrying ? 'Đang chuyển sang MoMo...' : 'Thanh toán lại với MoMo'}
                  </Button>
                )}
                <Button
                  variant="outlined"
                  onClick={() => navigate('/orders')}
                  startIcon={<FaPaw />}
                  sx={{
                    color: '#ff6b81',
                    borderColor: '#ff6b81',
                    borderRadius: '12px',
                    fontWeight: 700,
                    '&:hover': { borderColor: '#ff4757', backgroundColor: 'rgba(255, 107, 129, 0.08)' },
                  }}
                >
                  Xem đơn hàng
                </Button>
              </Box>
            </>
          )}
        </Paper>
      </Container>
    </Box>
  );
};

export default PaymentResultPage;
