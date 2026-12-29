import React, { useState, useEffect } from 'react';
import { Container, Typography, Box, Button, Grid, Paper, Pagination, PaginationItem, TextField, InputAdornment, Chip } from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import Sidebar from '../components/layout/Sidebar'; 
import NavigateBeforeIcon from '@mui/icons-material/NavigateBefore';
import NavigateNextIcon from '@mui/icons-material/NavigateNext';
import { FaPaw } from 'react-icons/fa';
import useOrders from '../hooks/useOrder';
import { orderService } from '../services/orderService';
import { paymentService } from '../services/paymentService';
import { getProductImageSrc } from '../utils/imageUtils';
import { ORDER_STATUS_FILTERS } from '../utils/orderStatus';
import { useLanguage } from '../i18n/LanguageContext';
import { toast } from 'react-toastify';

// Import ảnh từ thư mục
const importImages = () => {
  const context = require.context("../assets/images/products", false, /\.(png|jpe?g|svg)$/);
  const images = {};
  context.keys().forEach((key) => {
    const imageName = key.replace("./", "");
    images[imageName] = context(key);
  });
  return images;
};

const images = importImages(); 

const OrderPage = () => {
  const { t } = useLanguage();
  const orderStatuses = ORDER_STATUS_FILTERS;

  const { orders, loading, refreshOrders } = useOrders(); 
  const [selectedStatus, setSelectedStatus] = useState('Tất Cả');
  const [searchTerm, setSearchTerm] = useState('');
  const [currentPage, setCurrentPage] = useState(1);
  const [orderDetails, setOrderDetails] = useState({}); // Lưu order details với items
  const [payingOrderId, setPayingOrderId] = useState(null);
  const [cancellingOrderId, setCancellingOrderId] = useState(null);

  // Khớp với quy tắc ở máy chủ: khách chỉ hủy được khi shop chưa chuẩn bị hàng
  const canCancel = (order) =>
    ['PENDING_PAYMENT', 'PENDING_CONFIRM', 'PAID'].includes(order.rawStatus);

  const handleCancel = async (order) => {
    if (!window.confirm(t('checkout.orders.cancelConfirm', { code: order.orderCode || order.id }))) return;
    setCancellingOrderId(order.id);
    try {
      const result = await orderService.cancelOrder(order.id);
      if (result.status === 200) {
        toast.success(t('checkout.orders.cancelled'));
      } else {
        toast.error(result.message || t('checkout.orders.cancelFailed'));
      }
      await refreshOrders();
    } catch (error) {
      console.error('Lỗi khi hủy đơn:', error);
      toast.error(t('checkout.orders.cancelFailed'));
    } finally {
      setCancellingOrderId(null);
    }
  };

  // Đơn online chưa thanh toán xong (khách tắt trang MoMo / thanh toán lỗi) thì cho thanh toán lại
  const canPayOnline = (order) =>
    (order.rawStatus === 'PENDING_PAYMENT' || order.rawStatus === 'PAYMENT_FAILED') &&
    order.paymentMethod !== 'COD';

  const handlePayOnline = async (orderId) => {
    setPayingOrderId(orderId);
    const error = await paymentService.redirectToMoMo(orderId);
    if (error) {
      toast.error(error);
      setPayingOrderId(null);
    }
  };
  const itemsPerPage = 4;

  // Load order details với items khi cần
  useEffect(() => {
    const loadOrderDetails = async () => {
      const ordersToLoad = orders.filter(order => !orderDetails[order.id]);
      await Promise.all(ordersToLoad.map(async (order) => {
        try {
          const result = await orderService.getOrderDetail(order.id);
          if (result.status === 200 && result.data) {
            // API trả về Items (chữ hoa) hoặc items (chữ thường)
            const items = result.data.Items || result.data.items || [];
            // Debug: log để kiểm tra image
            if (items.length > 0) {
              console.log('Order items with images:', items.map(item => ({
                productName: item.productName || item.ProductName,
                image: item.image || item.Image,
                productId: item.productId || item.ProductId
              })));
            }
            setOrderDetails(prev => ({
              ...prev,
              [order.id]: {
                ...order,
                products: items,
              }
            }));
          }
        } catch (error) {
          console.error(`Error loading order ${order.id}:`, error);
        }
      }));
    };

    if (orders.length > 0) {
      loadOrderDetails();
    }
  }, [orders]);

  const handleStatusChange = (status) => {
    setSelectedStatus(status);
    setCurrentPage(1); 
  };

  const handleSearchChange = (event) => {
    setSearchTerm(event.target.value);
    setCurrentPage(1); 
  };

  const handlePageChange = (event, page) => {
    setCurrentPage(page);
  };
  const filteredOrders = orders
  ? orders
      .filter((order) => selectedStatus === 'Tất Cả' || order.status === selectedStatus)
      .filter((order) => {
        const details = order.details ? order.details : ''; 
        const term = searchTerm ? searchTerm : ''; 
        return details.toLowerCase().includes(term.toLowerCase());
      })
      .sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt)) 
  : [];

  const totalPages = filteredOrders.length > 0 ? Math.ceil(filteredOrders.length / itemsPerPage) : 1;
  const paginatedOrders = filteredOrders.slice(
    (currentPage - 1) * itemsPerPage,
    currentPage * itemsPerPage
  );

  // Get status color
  const getStatusColor = (status) => {
    switch (status) {
      case 'Chờ xác nhận':
        return '#ff9800';
      case 'Chờ lấy hàng':
        return '#2196f3';
      case 'Chờ giao hàng':
        return '#9c27b0';
      case 'Hoàn thành':
        return '#4caf50';
      case 'Đã Hủy':
        return '#f44336';
      case 'Trả hàng/Hoàn tiền':
        return '#ff5722';
      default:
        return '#ff6b81';
    }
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
      <Container sx={{ py: 4 }}>
        <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', gap: 2, mb: 4 }}>
          <FaPaw size={32} color="#ff6b81" />
          <Typography variant="h4" sx={{ color: '#ff6b81', fontWeight: 700, textAlign: 'center' }}>
            {t('checkout.orders.title')}
          </Typography>
          <FaPaw size={32} color="#ff6b81" />
        </Box>

        <Paper
          elevation={0}
          sx={{
            p: 3,
            mb: 4,
            backgroundColor: 'rgba(255, 255, 255, 0.85)',
            backdropFilter: 'blur(10px)',
            borderRadius: '20px',
            border: '2px solid rgba(255, 107, 129, 0.2)',
            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
          }}
        >
          <TextField
            label={`🔍 ${t('checkout.orders.search')}`}
            placeholder={t('checkout.orders.searchPlaceholder')}
            variant="outlined"
            fullWidth
            value={searchTerm}
            onChange={handleSearchChange}
            sx={{
              mb: 3,
              '& .MuiOutlinedInput-root': {
                borderRadius: '16px',
                '& fieldset': {
                  borderColor: 'rgba(255, 107, 129, 0.3)',
                },
                '&:hover fieldset': {
                  borderColor: 'rgba(255, 107, 129, 0.5)',
                },
                '&.Mui-focused fieldset': {
                  borderColor: '#ff6b81',
                },
              },
              '& .MuiInputLabel-root.Mui-focused': {
                color: '#ff6b81',
              },
            }}
            InputProps={{
              startAdornment: (
                <InputAdornment position="start">
                  <SearchIcon sx={{ color: '#ff6b81' }} />
                </InputAdornment>
              ),
            }}
          />

          <Box display="flex" justifyContent="center" flexWrap="wrap" gap={2}>
            {orderStatuses.map((status) => (
              <Button
                key={status.id}
                variant={selectedStatus === status.status ? 'contained' : 'outlined'}
                onClick={() => handleStatusChange(status.status)}
                sx={{
                  borderColor: '#ff6b81',
                  color: selectedStatus === status.status ? 'white' : '#ff6b81',
                  backgroundColor: selectedStatus === status.status ? '#ff6b81' : 'transparent',
                  borderRadius: '16px',
                  px: 3,
                  py: 1,
                  fontWeight: 600,
                  '&:hover': {
                    borderColor: '#ff4757',
                    backgroundColor: selectedStatus === status.status ? '#ff4757' : 'rgba(255, 107, 129, 0.1)',
                    transform: 'translateY(-2px)',
                  },
                  transition: 'all 0.3s ease',
                }}
              >
                {t('checkout.orderStatus')[status.status] || status.status}
              </Button>
            ))}
          </Box>
        </Paper>

        <Grid container spacing={3}>
          {paginatedOrders.length > 0 ? (
            paginatedOrders.map((order) => (
              <Grid item xs={12} key={order.id}>
                <Paper
                  elevation={0}
                  sx={{
                    padding: 3,
                    backgroundColor: 'rgba(255, 255, 255, 0.85)',
                    backdropFilter: 'blur(10px)',
                    borderRadius: '24px',
                    border: '2px solid rgba(255, 107, 129, 0.2)',
                    boxShadow: '0 8px 24px rgba(255, 107, 129, 0.15)',
                    transition: 'all 0.3s ease',
                    '&:hover': {
                      transform: 'translateY(-4px)',
                      boxShadow: '0 12px 32px rgba(255, 107, 129, 0.25)',
                      borderColor: 'rgba(255, 107, 129, 0.4)',
                    },
                  }}
                >
                  <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 2 }}>
                    <FaPaw size={20} color="#ff6b81" />
                    <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                      {t('checkout.orders.code', { code: order.orderCode || order.id })}
                    </Typography>
                  </Box>
                  <Typography variant="body1" sx={{ mb: 1, color: '#666', fontWeight: 600 }}>
                    💰 {t('checkout.orders.total')} <span style={{ color: '#ff4757', fontSize: '18px' }}>
                      {order.totalAmount ? order.totalAmount.toLocaleString() : t('checkout.orders.noData')} VND
                    </span>
                  </Typography>
                  <Typography variant="body2" sx={{ color: '#666', mb: 3 }}>
                    {`📅 ${t('checkout.orders.createdAt', { date: order.createdAt ? new Date(order.createdAt).toLocaleString() : t('checkout.orders.noData') })}`}
                  </Typography>

                  {canPayOnline(order) && (
                    <Button
                      variant="contained"
                      onClick={() => handlePayOnline(order.id)}
                      disabled={payingOrderId === order.id}
                      sx={{
                        mb: 2,
                        backgroundColor: '#a50064', // màu MoMo
                        borderRadius: '12px',
                        fontWeight: 700,
                        '&:hover': { backgroundColor: '#86004f' },
                      }}
                    >
                      {payingOrderId === order.id ? 'Đang chuyển sang MoMo...' : '📱 Thanh toán bằng MoMo'}
                    </Button>
                  )}

                  {canCancel(order) && (
                    <Button
                      variant="outlined"
                      color="error"
                      onClick={() => handleCancel(order)}
                      disabled={cancellingOrderId === order.id}
                      sx={{ mb: 2, ml: canPayOnline(order) ? 1 : 0, borderRadius: '12px', fontWeight: 700 }}
                    >
                      {cancellingOrderId === order.id ? t('checkout.orders.cancelling') : t('checkout.orders.cancel')}
                    </Button>
                  )}

                  {/* Kiểm tra nếu có sản phẩm trong đơn hàng */}
                  <Box mt={2}>
                    {(orderDetails[order.id]?.products || order.products || []).length > 0 ? (
                      (orderDetails[order.id]?.products || order.products || []).map((product, idx) => (
                        <Paper
                          key={product.id || idx}
                          elevation={0}
                          sx={{
                            display: 'flex',
                            alignItems: 'center',
                            marginBottom: 2,
                            padding: 2,
                            backgroundColor: 'rgba(255, 107, 129, 0.05)',
                            borderRadius: '16px',
                            border: '1px solid rgba(255, 107, 129, 0.2)',
                            transition: 'all 0.2s ease',
                            '&:hover': {
                              backgroundColor: 'rgba(255, 107, 129, 0.1)',
                              transform: 'translateX(4px)',
                            },
                          }}
                        >
                          <Box
                            component="img"
                            src={getProductImageSrc(product, images)}
                            alt={product.productName || product.name}
                            onError={(e) => {
                              e.target.src = '/default-product.jpg';
                            }}
                            sx={{
                              width: 80,
                              height: 80,
                              objectFit: 'cover',
                              marginRight: 2,
                              borderRadius: '12px',
                              border: '2px solid rgba(255, 107, 129, 0.2)',
                            }}
                          />
                          <Box sx={{ flex: 1 }}>
                            <Typography variant="body1" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                              {product.productName || product.name}
                            </Typography>
                            <Typography variant="body2" sx={{ color: '#666', mb: 0.5 }}>
                              {t('checkout.orders.qty', { qty: product.quantity, price: product.unitPrice ? product.unitPrice.toLocaleString() : (product.price ? product.price.toLocaleString() : t('checkout.orders.noPrice')) })}
                            </Typography>
                            <Typography variant="body2" sx={{ color: '#ff4757', fontWeight: 600 }}>
                              {t('checkout.orders.lineTotal', { amount: (product.totalPrice || product.total || (product.unitPrice || product.price || 0) * product.quantity).toLocaleString() })}
                            </Typography>
                          </Box>
                        </Paper>
                      ))
                    ) : (
                      <Typography variant="body2" sx={{ color: '#666', textAlign: 'center', py: 2 }}>
                        {t('checkout.orders.noItems')}
                      </Typography>
                    )}
                  </Box>
                </Paper>
              </Grid>
            ))
          ) : (
            <Grid item xs={12}>
              <Paper
                elevation={0}
                sx={{
                  p: 4,
                  textAlign: 'center',
                  backgroundColor: 'rgba(255, 255, 255, 0.85)',
                  backdropFilter: 'blur(10px)',
                  borderRadius: '20px',
                  border: '2px solid rgba(255, 107, 129, 0.2)',
                }}
              >
                <FaPaw size={48} color="#ff6b81" style={{ opacity: 0.3, marginBottom: 16 }} />
                <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 600 }}>
                  {t('checkout.orders.none')}
                </Typography>
                <Typography variant="body2" sx={{ color: '#666', mt: 1 }}>
                  {t('checkout.orders.noneHint')}
                </Typography>
              </Paper>
            </Grid>
          )}
        </Grid>

        <Box display="flex" justifyContent="center" mt={4}>
          <Pagination
            count={totalPages}
            page={currentPage}
            onChange={handlePageChange}
            size="medium"
            sx={{
              '& .MuiPaginationItem-root': {
                color: '#ff6b81',
                borderColor: 'rgba(255, 107, 129, 0.3)',
                fontWeight: 600,
                borderRadius: '12px',
                '&:hover': {
                  backgroundColor: 'rgba(255, 107, 129, 0.1)',
                  borderColor: '#ff6b81',
                },
                '&.Mui-selected': {
                  backgroundColor: '#ff6b81',
                  color: 'white',
                  '&:hover': {
                    backgroundColor: '#ff4757',
                  },
                },
              },
            }}
            showFirstButton
            showLastButton
            renderItem={(item) => (
              <PaginationItem
                {...item}
                slots={{
                  first: NavigateBeforeIcon,
                  last: NavigateNextIcon,
                }}
              />
            )}
          />
        </Box>
      </Container>
    </Box>
  );
};

export default OrderPage;
