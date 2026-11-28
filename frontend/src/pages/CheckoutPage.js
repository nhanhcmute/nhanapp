import React, { useState, useEffect } from 'react';
import {
    Box,
    RadioGroup,
    Radio,
    FormControlLabel,
    Grid,
    Typography,
    Button,
    FormControl,
    InputLabel,
    Select,
    MenuItem,
    TextField,
    Paper,
    Card,
    CardContent,
    Alert,
    Dialog,
    DialogActions,
    DialogContent,
    DialogTitle,
    Container,
    Chip,
    Divider,
} from '@mui/material';
import { useLocation, useNavigate } from 'react-router-dom';
import { database, ref, get, set, update } from '../firebaseConfig';
import SelectVoucher from '../components/common/SelectVoucher';
import axios from 'axios';
import { orderService } from '../services/orderService';
import { checkoutService } from '../services/checkoutService';
import { useCart } from '../store/CartContext';
import { paymentService } from '../services/paymentService';
import { calculateShippingFee, calculateShippingFeeWithAddress } from '../utils/shippingUtils';
import { FaPaw } from 'react-icons/fa';
import HomeIcon from '@mui/icons-material/Home';
import EditIcon from '@mui/icons-material/Edit';
import LocalShippingIcon from '@mui/icons-material/LocalShipping';
import PaymentIcon from '@mui/icons-material/Payment';
import ShoppingCartCheckoutIcon from '@mui/icons-material/ShoppingCartCheckout';
import { useLanguage } from '../i18n/LanguageContext';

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


const CheckoutPage = () => {
  const { t } = useLanguage();
    const location = useLocation(); 
    const navigate = useNavigate();
    const product = location.state?.product || null; 

    const [cart, setCart] = useState([]);  
    // Giỏ hàng lấy từ CartContext (luôn là bản mới nhất trên server, có cartItemId),
    // không dùng bản sao truyền qua location.state vì có thể đã cũ (VD: bấm "Mua ngay")
    const { cart: contextCart, refreshCart } = useCart();
    const [submitting, setSubmitting] = useState(false);
    const [selectedItems, setSelectedItems] = useState({});
    const [voucher, setVoucher] = useState('');  
    const [vouchers, setVouchers] = useState([]);  
    const [discount, setDiscount] = useState(0);
    const [shippingFee, setShippingFee] = useState(20000); 
    const [paymentMethod, setPaymentMethod] = useState('cash'); 
    const [defaultAddress, setDefaultAddress] = useState(null); 
    const [shippingMethod, setShippingMethod] = useState('standard'); 
    const [note, setNote] = useState(''); 
    const [addresses, setAddresses] = useState([]); 
    const [finalAmount, setFinalAmount] = useState(0);
    const [voucherType, setVoucherType] = useState('');

    const [openDialog, setOpenDialog] = useState(false); 
    const [newAddress, setNewAddress] = useState({
        fullName: '',
        phone: '',
        province: '',
        district: '',
        ward: '',
        details: '',
        addressType: '',
    });

    const [provinces, setProvinces] = useState([]);
    const [districts, setDistricts] = useState([]);
    const [wards, setWards] = useState([]);
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState('');

    useEffect(() => {
        const fetchData = async () => {
            const voucherList = await fetchVouchersFromDatabase();
            setVouchers(voucherList);
        };
        fetchData();
    }, []);


    // Tính tổng số tiền (không bao gồm giảm giá)
    const calculateTotalAmount = () => {
        return cart.reduce((total, product) => {
            if (selectedItems[product.id]) {
                return total + product.price * product.quantity;
            }
            return total;
        }, 0);
    };

    // Lọc và áp dụng voucher hợp lệ
    const applyVoucherDiscount = (voucher) => {
        const totalAmount = calculateTotalAmount(); // Tổng số tiền giỏ hàng trước giảm giá
        let discountAmount = 0;

        // Kiểm tra điều kiện sử dụng voucher
        const isValidDate = new Date(voucher.expirationDate) >= new Date(); // Kiểm tra ngày hết hạn
        const isValidAmount = totalAmount >= parseInt(voucher.minOrderAmount); // Kiểm tra điều kiện minOrderAmount
        const isNotUsedUp = voucher.usedCount < voucher.quantity; // Kiểm tra số lần sử dụng chưa hết

        if (isValidDate && isValidAmount && isNotUsedUp) {
            if (voucher.discountType === 'percentage') {
                // Nếu discountType là "percentage", tính discount theo phần trăm
                discountAmount = (totalAmount * parseFloat(voucher.discountValue)) / 100;
            } else if (voucher.discountType === 'amount') {
                // Nếu discountType là "amount", discount là một giá trị cố định
                discountAmount = parseFloat(voucher.discountValue);
            }

            // Nếu discount lớn hơn tổng số tiền giỏ hàng, đặt discount bằng totalAmount
            if (discountAmount > totalAmount) {
                discountAmount = totalAmount;
            }

            setDiscount(discountAmount); // Cập nhật discount
        } else {
            // Nếu không hợp lệ, đặt discount = 0
            setDiscount(0);
        }
    };

    // Khi voucher thay đổi
    const handleVoucherChange = (voucherCode) => {
        const voucher = vouchers.find((voucher) => voucher.code === voucherCode);
        if (voucher) {
            applyVoucherDiscount(voucher); // Áp dụng giảm giá nếu voucher hợp lệ
        } else {
            setDiscount(0); // Nếu không tìm thấy voucher, đặt discount về 0
        }
    };

    // Tính phí vận chuyển khi có thay đổi về phương thức vận chuyển hoặc địa chỉ
    useEffect(() => {
        const updateShippingFee = async () => {
            const totalAmount = calculateTotalAmount();
            
            if (defaultAddress) {
                // Tính phí ship với địa chỉ đầy đủ
                const addressString = `${defaultAddress.street || ''}, ${defaultAddress.wardName || ''}, ${defaultAddress.districtName || ''}, ${defaultAddress.provinceName || ''}`;
                
                // Tính tổng trọng lượng (giả sử mỗi sản phẩm có weight, nếu không thì dùng giá trị mặc định)
                const totalWeight = cart.reduce((sum, product) => {
                    if (selectedItems[product.id]) {
                        const weight = product.weight || 0.5; // Mặc định 0.5kg/sản phẩm nếu không có
                        return sum + (weight * product.quantity);
                    }
                    return sum;
                }, 0);

                const fee = await calculateShippingFeeWithAddress(
                    shippingMethod,
                    addressString,
                    {
                        weight: totalWeight,
                        totalAmount: totalAmount,
                        freeShippingThreshold: 500000, // Miễn phí ship nếu đơn >= 500,000 VND
                    }
                );
                
                setShippingFee(fee);
            } else {
                // Nếu chưa có địa chỉ, dùng phí cơ bản
                const totalWeight = cart.reduce((sum, product) => {
                    if (selectedItems[product.id]) {
                        const weight = product.weight || 0.5;
                        return sum + (weight * product.quantity);
                    }
                    return sum;
                }, 0);

                const fee = calculateShippingFee(shippingMethod, {
                    weight: totalWeight,
                    totalAmount: totalAmount,
                    freeShippingThreshold: 500000,
                });
                
                setShippingFee(fee);
            }
        };

        updateShippingFee();
    }, [cart, shippingMethod, defaultAddress, selectedItems]);

    // Cập nhật finalAmount mỗi khi có sự thay đổi trong giỏ hàng, giảm giá, phí vận chuyển
    useEffect(() => {
        const totalAmount = calculateTotalAmount() + shippingFee - discount;
        setFinalAmount(totalAmount < 0 ? 0 : totalAmount); // Đảm bảo finalAmount không âm
    }, [cart, discount, shippingFee, selectedItems]);

    // Lấy dữ liệu voucher từ Firebase
    const fetchVouchersFromDatabase = async () => {
        try {
            const promotionsRef = ref(database, 'promotions');
            const snapshot = await get(promotionsRef);
            if (snapshot.exists()) {
                return Object.values(snapshot.val());
            }
            return [];
        } catch (error) {
            console.error('Error fetching vouchers: ', error);
            return [];
        }
    };



    // Lấy danh sách tỉnh/thành phố
    useEffect(() => {
        const fetchProvinces = async () => {
            try {
                setLoading(true);
                const response = await axios.get('https://provinces.open-api.vn/api/?depth=1');
                if (response.status === 200 && Array.isArray(response.data)) {
                    setProvinces(response.data);
                } else {
                    setError(t('checkout.address.errors.noProvinces'));
                }
            } catch (error) {
                console.error('Lỗi khi lấy danh sách tỉnh/thành phố:', error);
                setError(t('checkout.address.errors.provincesFailed'));
            } finally {
                setLoading(false);
            }
        };
        fetchProvinces();
    }, []);

    // Lấy danh sách quận/huyện dựa trên tỉnh/thành phố
    useEffect(() => {
        if (newAddress.province) {
            const fetchDistricts = async () => {
                try {
                    setLoading(true);
                    const response = await axios.get(`https://provinces.open-api.vn/api/p/${newAddress.province}?depth=2`);
                    if (response.status === 200 && response.data.districts) {
                        setDistricts(response.data.districts);
                    } else {
                        setDistricts([]);
                        setError(t('checkout.address.errors.noDistricts'));
                    }
                } catch (error) {
                    console.error('Lỗi khi lấy danh sách quận/huyện:', error);
                    setDistricts([]);
                    setError(t('checkout.address.errors.districtsFailed'));
                } finally {
                    setLoading(false);
                }
            };
            fetchDistricts();
        } else {
            setDistricts([]);
        }
    }, [newAddress.province]);

    // Lấy danh sách phường/xã dựa trên quận/huyện
    useEffect(() => {
        if (newAddress.district) {
            const fetchWards = async () => {
                try {
                    setLoading(true);
                    const response = await axios.get(`https://provinces.open-api.vn/api/d/${newAddress.district}?depth=2`);
                    if (response.status === 200 && response.data.wards) {
                        setWards(response.data.wards);
                    } else {
                        setWards([]);
                        setError(t('checkout.address.errors.noWards'));
                    }
                } catch (error) {
                    console.error('Lỗi khi lấy danh sách phường/xã:', error);
                    setWards([]);
                    setError(t('checkout.address.errors.wardsFailed'));
                } finally {
                    setLoading(false);
                }
            };
            fetchWards();
        } else {
            setWards([]);
        }
    }, [newAddress.district]);
    // Đóng dialog
    const handleDialogClose = () => {
        setOpenDialog(false);
        setNewAddress({
            id: '',
            fullName: '',
            phone: '',
            province: '',
            provinceName: '',
            district: '',
            districtName: '',
            ward: '',
            wardName: '',
            street: '',
            details: '',
            addressType: '',
        });
    };

    // Cập nhật địa chỉ
    const handleEditAddress = () => {
        // Kiểm tra dữ liệu địa chỉ có đầy đủ thông tin không
        if (!newAddress.fullName || !newAddress.phone || !newAddress.province || !newAddress.district || !newAddress.ward || !newAddress.addressType || !newAddress.street) {
            alert(t('checkout.address.errors.fillAll'));
            return;
        }
        const updatedAddress = { ...newAddress };
        const addresses = JSON.parse(localStorage.getItem('addresses')) || [];
        const updatedAddresses = addresses.map(address =>
            address.id === newAddress.id ? updatedAddress : address
        );
        localStorage.setItem('addresses', JSON.stringify(updatedAddresses));
        setDefaultAddress(updatedAddress);
        setOpenDialog(false);
    };


    useEffect(() => {
        setCart(contextCart || []);
    }, [contextCart]);

    useEffect(() => {
        if (location.state?.selectedItems) {
            setSelectedItems(location.state.selectedItems);
        }

        // Lấy địa chỉ mặc định từ localStorage
        const addresses = JSON.parse(localStorage.getItem('addresses')) || [];
        const defaultAddr = addresses.find(address => address.isDefault);
        setDefaultAddress(defaultAddr);
    }, [location.state]);

    const handleVoucherTypeChange = (e) => {
        setVoucherType(e.target.value);
        setVoucher('');
        setDiscount(0);
    };

    const handleConfirmPayment = async () => {
        // Chặn bấm 2 lần liên tiếp tạo ra 2 đơn trùng
        if (submitting) return;

        if (!cart || cart.length === 0) {
            alert(t('checkout.pay.emptyCartAlert'));
            navigate('/cart');
            return;
        }

        if (!defaultAddress) {
            alert(t('checkout.pay.needAddress'));
            return;
        }

        const selectedProducts = cart.filter((product) => selectedItems[product.id]);
        if (selectedProducts.length === 0) {
            alert(t('checkout.pay.needItem'));
            return;
        }

        const shippingFeeValue = Number(shippingFee) || 0;
        const discountValue = Number(discount) || 0;

        setSubmitting(true);
        try {
            // Map payment method từ frontend sang backend
            // Hiện chỉ tích hợp MoMo (môi trường test). Trang MoMo "payWithMethod" cho chọn ví,
            // thẻ ATM hoặc thẻ quốc tế nên cả 3 lựa chọn online đều đi qua MoMo. Có VNPAY thì đổi lại.
            const paymentMethodMap = {
                'cash': 'COD',
                'wallet': 'MOMO',
                'bank': 'MOMO',
                'credit-card': 'MOMO',
            };
            const backendPaymentMethod = paymentMethodMap[paymentMethod] || 'COD';

            // Map shipping method
            const shippingMethodMap = {
                'standard': 'standard',
                'express': 'express',
            };
            const backendShippingMethod = shippingMethodMap[shippingMethod] || 'standard';

            // Tạo đơn hàng qua API
            const orderData = {
                paymentMethod: backendPaymentMethod,
                shippingMethodId: backendShippingMethod, // TODO: Cần lấy shipping method ID thực tế
                couponCode: voucher || null,
                // Backend chỉ đặt đúng các món được tick (trước đây đặt cả giỏ)
                selectedProductIds: selectedProducts.map((p) => p.id),
                // Phí ship tính theo khoảng cách và giảm giá voucher (Firebase) được tính ở frontend,
                // gửi lên để tổng tiền đơn khớp với số khách nhìn thấy
                shippingFee: shippingFeeValue,
                discountAmount: discountValue,
                shippingAddress: {
                    fullName: defaultAddress.fullName,
                    phone: defaultAddress.phone,
                    addressLine: defaultAddress.street || '',
                    ward: defaultAddress.wardName || '',
                    district: defaultAddress.districtName || '',
                    city: defaultAddress.provinceName || '',
                    country: 'Vietnam',
                },
                note: note || null,
            };

            const result = await orderService.createOrder(orderData);

            if (result.status === 200) {
                // Backend đã xóa các món vừa đặt khỏi giỏ, chỉ cần tải lại giỏ (cập nhật cả badge ở Header)
                await refreshCart();

                // Thanh toán online: tạo link MoMo rồi chuyển sang trang MoMo, kết quả xem ở /payment/result
                const orderId = result.data?.orderId;
                if (backendPaymentMethod !== 'COD' && orderId) {
                    const paymentError = await paymentService.redirectToMoMo(orderId);
                    if (!paymentError) return; // trình duyệt đang chuyển sang MoMo
                    alert(`Đã tạo đơn hàng nhưng chưa mở được trang thanh toán: ${paymentError}. Bạn có thể thanh toán lại trong mục Đơn hàng.`);
                    navigate('/orders');
                    return;
                }

                alert(t('checkout.pay.success'));
                navigate('/orders');
            } else {
                alert(result.message || t('checkout.pay.createFailed'));
            }
        } catch (error) {
            console.error('Lỗi khi xử lý thanh toán:', error);
            alert(t('checkout.pay.retry'));
        } finally {
            setSubmitting(false);
        }
    };

    // Mở và đóng dialog chỉnh sửa địa chỉ
    const handleOpenDialog = () => {
        if (defaultAddress) {
            setNewAddress({
                fullName: defaultAddress.fullName,
                phone: defaultAddress.phone,
                province: defaultAddress.province,
                district: defaultAddress.district,
                ward: defaultAddress.ward,
                details: defaultAddress.details || '',
                addressType: defaultAddress.addressType,
            });
        }
        setOpenDialog(true);
    };


    const handleSaveAddress = () => {
        const addresses = JSON.parse(localStorage.getItem('addresses')) || [];

        const updatedAddresses = addresses.map(address =>
            address.isDefault ? { ...address, ...newAddress } : address
        );

        localStorage.setItem('addresses', JSON.stringify(updatedAddresses));

        setDefaultAddress(newAddress);

        setOpenDialog(false);
    };

    const handleNoProducts = () => {
        navigate('/cart'); // Điều hướng người dùng về trang giỏ hàng
    };

    return (
        <Container sx={{ 
            py: 4,
            background: 'linear-gradient(135deg, #ffffff 0%, #fff5f7 50%, #ffe8ec 100%)',
            minHeight: '100vh',
        }}>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, mb: 4 }}>
                <FaPaw size={32} color="#ff6b81" />
                <Typography variant="h4" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                    {`🛒 ${t('checkout.pay.title')}`}
                </Typography>
                <FaPaw size={32} color="#ff6b81" />
            </Box>

            {/* Kiểm tra giỏ hàng có sản phẩm không */}
            {cart.length === 0 ? (
                <Paper
                    elevation={0}
                    sx={{
                        p: 6,
                        textAlign: 'center',
                        backgroundColor: 'rgba(255, 255, 255, 0.85)',
                        backdropFilter: 'blur(10px)',
                        borderRadius: '24px',
                        border: '2px solid rgba(255, 107, 129, 0.2)',
                        boxShadow: '0 8px 24px rgba(255, 107, 129, 0.15)',
                    }}
                >
                    <FaPaw size={64} color="#ff6b81" style={{ opacity: 0.3, marginBottom: 16 }} />
                    <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 600, mb: 2 }}>
                        {t('checkout.pay.emptyCart')}
                    </Typography>
                    <Typography variant="body1" sx={{ color: '#666', mb: 4 }}>
                        {t('checkout.pay.emptyCartHint')}
                    </Typography>
                    <Button
                        variant="contained"
                        onClick={handleNoProducts}
                        sx={{
                            backgroundColor: '#ff6b81',
                            color: 'white',
                            borderRadius: '16px',
                            px: 4,
                            py: 1.5,
                            fontWeight: 600,
                            fontSize: '16px',
                            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.3)',
                            '&:hover': {
                                backgroundColor: '#ff4757',
                                transform: 'translateY(-2px)',
                                boxShadow: '0 6px 16px rgba(255, 107, 129, 0.4)',
                            },
                            transition: 'all 0.3s ease',
                        }}
                    >
                        {`🛍️ ${t('home.shopNow')}`}
                    </Button>
                </Paper>
            ) : (
                <>
                    {/* Địa chỉ giao hàng */}
                    {defaultAddress ? (
                        <Paper
                            elevation={0}
                            sx={{
                                marginBottom: 3,
                                p: 3,
                                backgroundColor: 'rgba(255, 255, 255, 0.85)',
                                backdropFilter: 'blur(10px)',
                                borderRadius: '20px',
                                border: '2px solid rgba(255, 107, 129, 0.2)',
                                boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
                                transition: 'all 0.3s ease',
                                '&:hover': {
                                    boxShadow: '0 8px 20px rgba(255, 107, 129, 0.25)',
                                    borderColor: 'rgba(255, 107, 129, 0.4)',
                                },
                            }}
                        >
                            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 2 }}>
                                <HomeIcon sx={{ color: '#ff6b81' }} />
                                <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                                    {`📍 ${t('checkout.pay.shippingAddress')}`}
                                </Typography>
                            </Box>
                            <Divider sx={{ mb: 2, borderColor: 'rgba(255, 107, 129, 0.2)' }} />
                            {/* Hiển thị địa chỉ đầy đủ */}
                            <Box sx={{ mb: 2 }}>
                                <Typography variant="body1" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                                    👤 {defaultAddress.fullName} - 📞 {defaultAddress.phone}
                                </Typography>
                                <Typography variant="body1" sx={{ color: '#666', lineHeight: 1.8 }}>
                                    🏠 {defaultAddress.street}, {defaultAddress.wardName}, {defaultAddress.districtName}, {defaultAddress.provinceName}
                                </Typography>
                                {/* Hiển thị chi tiết địa chỉ nếu có */}
                                {defaultAddress.details && (
                                    <Typography variant="body2" sx={{ color: '#999', mt: 1 }}>
                                        📝 {defaultAddress.details}
                                    </Typography>
                                )}
                                {/* Loại địa chỉ */}
                                <Chip
                                    label={defaultAddress.addressType === 'home' ? `🏠 ${t('checkout.address.home')}` : `🏢 ${t('checkout.address.office')}`}
                                    sx={{
                                        mt: 1,
                                        backgroundColor: '#ff6b81',
                                        color: 'white',
                                        fontWeight: 600,
                                    }}
                                />
                            </Box>
                            {/* Nút thay đổi địa chỉ */}
                            <Button
                                variant="outlined"
                                onClick={handleOpenDialog}
                                startIcon={<EditIcon />}
                                sx={{
                                    borderColor: '#ff6b81',
                                    color: '#ff6b81',
                                    borderRadius: '12px',
                                    px: 3,
                                    py: 1,
                                    fontWeight: 600,
                                    '&:hover': {
                                        borderColor: '#ff4757',
                                        backgroundColor: 'rgba(255, 107, 129, 0.1)',
                                        transform: 'translateY(-2px)',
                                    },
                                    transition: 'all 0.3s ease',
                                }}
                            >
                                {t('checkout.pay.changeAddress')}
                            </Button>
                        </Paper>
                    ) : (
                        <Paper
                            elevation={0}
                            sx={{
                                p: 3,
                                mb: 3,
                                backgroundColor: 'rgba(255, 71, 87, 0.1)',
                                borderRadius: '16px',
                                border: '2px solid rgba(255, 71, 87, 0.3)',
                            }}
                        >
                            <Typography variant="body1" sx={{ color: '#ff4757', fontWeight: 600 }}>
                                {`⚠️ ${t('checkout.pay.noDefaultAddress')}`}
                            </Typography>
                            <Button
                                variant="contained"
                                onClick={handleOpenDialog}
                                sx={{
                                    mt: 2,
                                    backgroundColor: '#ff6b81',
                                    color: 'white',
                                    borderRadius: '12px',
                                    '&:hover': {
                                        backgroundColor: '#ff4757',
                                    },
                                }}
                            >
                                {`➕ ${t('checkout.address.add')}`}
                            </Button>
                        </Paper>
                    )}
                    {/* Hiển thị sản phẩm */}
                    <Paper
                        elevation={0}
                        sx={{
                            p: 3,
                            mb: 3,
                            backgroundColor: 'rgba(255, 255, 255, 0.85)',
                            backdropFilter: 'blur(10px)',
                            borderRadius: '20px',
                            border: '2px solid rgba(255, 107, 129, 0.2)',
                            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
                        }}
                    >
                        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 3 }}>
                            <FaPaw size={20} color="#ff6b81" />
                            <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                                {`🛍️ ${t('checkout.pay.selectedItems')}`}
                            </Typography>
                        </Box>
                        <Divider sx={{ mb: 3, borderColor: 'rgba(255, 107, 129, 0.2)' }} />
                        {cart.map((product) => (
                            selectedItems[product.id] && (
                                <Paper
                                    key={product.id}
                                    elevation={0}
                                    sx={{
                                        padding: 3,
                                        marginBottom: 2,
                                        borderRadius: '16px',
                                        backgroundColor: 'rgba(255, 107, 129, 0.05)',
                                        border: '1px solid rgba(255, 107, 129, 0.2)',
                                        transition: 'all 0.3s ease',
                                        '&:hover': {
                                            backgroundColor: 'rgba(255, 107, 129, 0.1)',
                                            transform: 'translateX(4px)',
                                        },
                                    }}
                                >
                                    <Grid container spacing={3} alignItems="center">
                                        {/* Tên sản phẩm */}
                                        <Grid item xs={12} md={5}>
                                            <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }}>
                                                <Box
                                                    component="img"
                                                    src={product.image ? (images[product.image] || product.image) : '/default-product.jpg'}
                                                    alt={product.name}
                                                    onError={(e) => {
                                                        e.target.src = '/default-product.jpg';
                                                    }}
                                                    sx={{
                                                        width: 80,
                                                        height: 80,
                                                        objectFit: 'cover',
                                                        borderRadius: '12px',
                                                        border: '2px solid rgba(255, 107, 129, 0.2)',
                                                    }}
                                                />
                                                <Box>
                                                    <Typography variant="body2" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                                                        {t('checkout.pay.product')}
                                                    </Typography>
                                                    <Typography variant="body1" sx={{ fontWeight: 700, color: '#666' }}>
                                                        {product.name}
                                                    </Typography>
                                                </Box>
                                            </Box>
                                        </Grid>

                                        {/* Đơn giá */}
                                        <Grid item xs={6} md={2}>
                                            <Typography variant="body2" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                                                {t('checkout.pay.unitPrice')}
                                            </Typography>
                                            <Typography variant="body1" sx={{ fontWeight: 600, color: '#666' }}>
                                                💰 {typeof product.price === 'string' 
                                                    ? parseFloat(product.price.replace(/[^\d.]/g, '') || 0).toLocaleString() 
                                                    : (product.price || 0).toLocaleString()} VND
                                            </Typography>
                                        </Grid>

                                        {/* Số lượng */}
                                        <Grid item xs={6} md={2}>
                                            <Typography variant="body2" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                                                {t('checkout.pay.quantity')}
                                            </Typography>
                                            <Typography variant="body1" sx={{ fontWeight: 700, color: '#ff6b81', fontSize: '18px' }}>
                                                {product.quantity}
                                            </Typography>
                                        </Grid>

                                        {/* Thành tiền */}
                                        <Grid item xs={12} md={3}>
                                            <Typography variant="body2" sx={{ fontWeight: 600, color: '#ff6b81', mb: 0.5 }}>
                                                {t('checkout.pay.lineTotal')}
                                            </Typography>
                                            <Typography variant="h6" sx={{ fontWeight: 700, color: '#ff4757' }}>
                                                💵 {((typeof product.price === 'string' 
                                                    ? parseFloat(product.price.replace(/[^\d.]/g, '') || 0) 
                                                    : (product.price || 0)) * product.quantity).toLocaleString()} VND
                                            </Typography>
                                        </Grid>
                                    </Grid>
                                </Paper>
                            )
                        ))}
                    </Paper>

                    {/* Chọn Voucher */}
                    <Paper
                        elevation={0}
                        sx={{
                            p: 3,
                            mb: 3,
                            backgroundColor: 'rgba(255, 255, 255, 0.85)',
                            backdropFilter: 'blur(10px)',
                            borderRadius: '20px',
                            border: '2px solid rgba(255, 107, 129, 0.2)',
                            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
                        }}
                    >
                        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 2 }}>
                            <FaPaw size={20} color="#ff6b81" />
                            <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                                {`🎟️ ${t('checkout.pay.chooseVoucher')}`}
                            </Typography>
                        </Box>
                        <SelectVoucher
                            onVoucherChange={(discount, code) => {
                                setDiscount(discount);
                                setVoucher(code || '');
                            }}
                            calculateTotalAmount={calculateTotalAmount}
                        />
                    </Paper>

                    {/* Phương thức vận chuyển & thanh toán */}
                    <Paper
                        elevation={0}
                        sx={{
                            p: 3,
                            mb: 3,
                            backgroundColor: 'rgba(255, 255, 255, 0.85)',
                            backdropFilter: 'blur(10px)',
                            borderRadius: '20px',
                            border: '2px solid rgba(255, 107, 129, 0.2)',
                            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
                        }}
                    >
                        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 3 }}>
                            <LocalShippingIcon sx={{ color: '#ff6b81' }} />
                            <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                                {`🚚 ${t('checkout.pay.shippingMethod')}`}
                            </Typography>
                        </Box>
                        <FormControl fullWidth sx={{ mb: 3 }}>
                            <InputLabel sx={{ color: '#ff6b81' }}>{t('checkout.pay.shippingMethod')}</InputLabel>
                            <Select
                                value={shippingMethod}
                                onChange={(e) => {
                                    setShippingMethod(e.target.value);
                                    // Phí ship sẽ được tính tự động trong useEffect
                                }}
                                label={t('checkout.pay.shippingMethod')}
                                sx={{
                                    borderRadius: '12px',
                                    '& .MuiOutlinedInput-notchedOutline': {
                                        borderColor: 'rgba(255, 107, 129, 0.3)',
                                    },
                                    '&:hover .MuiOutlinedInput-notchedOutline': {
                                        borderColor: 'rgba(255, 107, 129, 0.5)',
                                    },
                                    '&.Mui-focused .MuiOutlinedInput-notchedOutline': {
                                        borderColor: '#ff6b81',
                                    },
                                }}
                            >
                                <MenuItem value="standard">🚚 {t('checkout.pay.standard')}</MenuItem>
                                <MenuItem value="express">⚡ {t('checkout.pay.express')}</MenuItem>
                            </Select>
                        </FormControl>

                        <Divider sx={{ my: 3, borderColor: 'rgba(255, 107, 129, 0.2)' }} />

                        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 3 }}>
                            <PaymentIcon sx={{ color: '#ff6b81' }} />
                            <Typography variant="h6" sx={{ color: '#ff6b81', fontWeight: 700 }}>
                                {`💳 ${t('checkout.pay.paymentMethod')}`}
                            </Typography>
                        </Box>
                        <FormControl fullWidth sx={{ mb: 3 }}>
                            <InputLabel sx={{ color: '#ff6b81' }}>{t('checkout.pay.paymentMethod')}</InputLabel>
                            <Select
                                value={paymentMethod}
                                onChange={(e) => setPaymentMethod(e.target.value)}
                                label={t('checkout.pay.paymentMethod')}
                                sx={{
                                    borderRadius: '12px',
                                    '& .MuiOutlinedInput-notchedOutline': {
                                        borderColor: 'rgba(255, 107, 129, 0.3)',
                                    },
                                    '&:hover .MuiOutlinedInput-notchedOutline': {
                                        borderColor: 'rgba(255, 107, 129, 0.5)',
                                    },
                                    '&.Mui-focused .MuiOutlinedInput-notchedOutline': {
                                        borderColor: '#ff6b81',
                                    },
                                }}
                            >
                                <MenuItem value="cash">💰 {t('checkout.pay.cash')}</MenuItem>
                                <MenuItem value="wallet">📱 {t('checkout.pay.wallet')}</MenuItem>
                                <MenuItem value="bank">🏦 {t('checkout.pay.bank')}</MenuItem>
                                <MenuItem value="credit-card">💳 {t('checkout.pay.card')}</MenuItem>
                            </Select>
                        </FormControl>

                        {/* Ghi chú cho người bán */}
                        <TextField
                            fullWidth
                            label={`📝 ${t('checkout.pay.sellerNote')}`}
                            multiline
                            rows={3}
                            value={note}
                            onChange={(e) => setNote(e.target.value)}
                            placeholder={t('checkout.pay.notePlaceholder')}
                            sx={{
                                '& .MuiOutlinedInput-root': {
                                    borderRadius: '12px',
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
                        />
                    </Paper>

                    {/* Tổng tiền thanh toán */}
                    <Paper
                        elevation={0}
                        sx={{
                            p: 4,
                            mb: 3,
                            backgroundColor: 'rgba(255, 255, 255, 0.85)',
                            backdropFilter: 'blur(10px)',
                            borderRadius: '20px',
                            border: '2px solid rgba(255, 107, 129, 0.2)',
                            boxShadow: '0 4px 12px rgba(255, 107, 129, 0.15)',
                        }}
                    >
                        <Box sx={{ mb: 2 }}>
                            <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 1 }}>
                                <Typography variant="body1" sx={{ color: '#666' }}>
                                    {t('checkout.pay.shippingFee')}
                                </Typography>
                                <Typography 
                                    variant="body1" 
                                    sx={{ 
                                        fontWeight: 600, 
                                        color: shippingFee === 0 ? '#4caf50' : '#666' 
                                    }}
                                >
                                    {shippingFee === 0 ? (
                                        <span style={{ color: '#4caf50' }}>✅ {t('checkout.pay.free')}</span>
                                    ) : (
                                        `💰 ${shippingFee.toLocaleString()} VND`
                                    )}
                                </Typography>
                            </Box>
                            {calculateTotalAmount() < 500000 && (
                                <Typography variant="caption" sx={{ color: '#999', fontStyle: 'italic' }}>
                                    {`💡 ${t('checkout.pay.freeShipHint', { amount: (500000 - calculateTotalAmount()).toLocaleString() })}`}
                                </Typography>
                            )}
                            {discount > 0 && (
                                <Box sx={{ display: 'flex', justifyContent: 'space-between', mb: 1 }}>
                                    <Typography variant="body1" sx={{ color: '#4caf50' }}>
                                        {t('checkout.pay.discount')}
                                    </Typography>
                                    <Typography variant="body1" sx={{ fontWeight: 600, color: '#4caf50' }}>
                                        - 💵 {discount.toLocaleString()} VND
                                    </Typography>
                                </Box>
                            )}
                            <Divider sx={{ my: 2, borderColor: 'rgba(255, 107, 129, 0.2)' }} />
                            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                                <Typography variant="h6" sx={{ fontWeight: 700, color: '#ff6b81' }}>
                                    {t('checkout.pay.grandTotal')}
                                </Typography>
                                <Typography variant="h4" sx={{ fontWeight: 700, color: '#ff4757' }}>
                                    💵 {finalAmount.toLocaleString()} VND
                                </Typography>
                            </Box>
                        </Box>

                        {/* Xác nhận thanh toán */}
                        <Button
                            variant="contained"
                            fullWidth
                            onClick={handleConfirmPayment}
                            disabled={submitting}
                            startIcon={<ShoppingCartCheckoutIcon />}
                            sx={{
                                backgroundColor: '#ff6b81',
                                color: 'white',
                                borderRadius: '16px',
                                py: 2,
                                fontWeight: 700,
                                fontSize: '18px',
                                boxShadow: '0 4px 12px rgba(255, 107, 129, 0.3)',
                                '&:hover': {
                                    backgroundColor: '#ff4757',
                                    transform: 'translateY(-2px)',
                                    boxShadow: '0 6px 16px rgba(255, 107, 129, 0.4)',
                                },
                                transition: 'all 0.3s ease',
                            }}
                        >
                            {`🐾 ${t('checkout.pay.confirm')}`}
                        </Button>
                    </Paper>
                </>
            )}


            {/* Dialog chỉnh sửa địa chỉ */}
            <Dialog 
                open={openDialog} 
                onClose={handleDialogClose}
                PaperProps={{
                    sx: {
                        borderRadius: '24px',
                        backgroundColor: 'rgba(255, 255, 255, 0.95)',
                        backdropFilter: 'blur(10px)',
                        border: '2px solid rgba(255, 107, 129, 0.2)',
                    }
                }}
            >
                <DialogTitle sx={{ color: '#ff6b81', fontWeight: 700 }}>
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                        <HomeIcon sx={{ color: '#ff6b81' }} />
                        {newAddress.id ? `✏️ ${t('checkout.address.editTitle')}` : `➕ ${t('checkout.address.addTitle')}`}
                    </Box>
                </DialogTitle>
                <DialogContent>
                    <TextField
                        label={`👤 ${t('checkout.address.fullName')}`}
                        variant="outlined"
                        fullWidth
                        margin="normal"
                        value={newAddress.fullName}
                        onChange={(e) =>
                            setNewAddress({ ...newAddress, fullName: e.target.value })
                        }
                        sx={{
                            '& .MuiOutlinedInput-root': {
                                borderRadius: '12px',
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
                    />
                    <TextField
                        label={`📞 ${t('checkout.address.phone')}`}
                        variant="outlined"
                        fullWidth
                        margin="normal"
                        value={newAddress.phone}
                        onChange={(e) =>
                            setNewAddress({ ...newAddress, phone: e.target.value })
                        }
                        sx={{
                            '& .MuiOutlinedInput-root': {
                                borderRadius: '12px',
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
                    />
                    <FormControl fullWidth margin="normal">
                        <InputLabel sx={{ color: '#ff6b81' }}>🏙️ {t('checkout.address.province')}</InputLabel>
                        <Select
                            value={newAddress.province}
                            onChange={(e) => {
                                const selectedProvince = provinces.find(
                                    (p) => p.code === e.target.value
                                );
                                setNewAddress({
                                    ...newAddress,
                                    province: e.target.value,
                                    provinceName: selectedProvince ? selectedProvince.name : '',
                                    district: '',
                                    districtName: '',
                                    ward: '',
                                    wardName: '',
                                });
                                setDistricts([]);
                            }}
                        >
                            {provinces.map((province) => (
                                <MenuItem key={province.code} value={province.code}>
                                    {province.name}
                                </MenuItem>
                            ))}
                        </Select>
                    </FormControl>
                    <FormControl fullWidth margin="normal" disabled={!newAddress.province}>
                        <InputLabel sx={{ color: '#ff6b81' }}>🏘️ {t('checkout.address.district')}</InputLabel>
                        <Select
                            value={newAddress.district}
                            onChange={(e) => {
                                const selectedDistrict = districts.find(
                                    (d) => d.code === e.target.value
                                );
                                setNewAddress({
                                    ...newAddress,
                                    district: e.target.value,
                                    districtName: selectedDistrict ? selectedDistrict.name : '',
                                    ward: '',
                                    wardName: '',
                                });
                                setWards([]);
                            }}
                        >
                            {districts.map((district) => (
                                <MenuItem key={district.code} value={district.code}>
                                    {district.name}
                                </MenuItem>
                            ))}
                        </Select>
                    </FormControl>
                    <FormControl fullWidth margin="normal" disabled={!newAddress.district}>
                        <InputLabel sx={{ color: '#ff6b81' }}>🏠 {t('checkout.address.ward')}</InputLabel>
                        <Select
                            value={newAddress.ward}
                            onChange={(e) => {
                                const selectedWard = wards.find((w) => w.code === e.target.value);
                                setNewAddress({
                                    ...newAddress,
                                    ward: e.target.value,
                                    wardName: selectedWard ? selectedWard.name : '',
                                });
                            }}
                        >
                            {wards.map((ward) => (
                                <MenuItem key={ward.code} value={ward.code}>
                                    {ward.name}
                                </MenuItem>
                            ))}
                        </Select>
                    </FormControl>
                    <TextField
                        label={`🛣️ ${t('checkout.address.street')}`}
                        variant="outlined"
                        fullWidth
                        margin="normal"
                        value={newAddress.street}
                        onChange={(e) =>
                            setNewAddress({ ...newAddress, street: e.target.value })
                        }
                        sx={{
                            '& .MuiOutlinedInput-root': {
                                borderRadius: '12px',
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
                    />
                    <TextField
                        label={`📝 ${t('checkout.address.note')}`}
                        variant="outlined"
                        fullWidth
                        margin="normal"
                        multiline
                        rows={2}
                        value={newAddress.details}
                        onChange={(e) =>
                            setNewAddress({ ...newAddress, details: e.target.value })
                        }
                        sx={{
                            '& .MuiOutlinedInput-root': {
                                borderRadius: '12px',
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
                    />
                    <FormControl component="fieldset" margin="normal">
                        <Typography variant="body1" sx={{ marginBottom: 2, fontWeight: 600, color: '#ff6b81' }}>
                            {`🏡 ${t('checkout.address.type')}`}
                        </Typography>
                        <RadioGroup
                            value={newAddress.addressType}
                            onChange={(e) =>
                                setNewAddress({ ...newAddress, addressType: e.target.value })
                            }
                            sx={{
                                '& .MuiRadio-root': {
                                    color: '#ff6b81',
                                    '&.Mui-checked': {
                                        color: '#ff6b81',
                                    },
                                },
                            }}
                        >
                            <FormControlLabel
                                value="home"
                                control={<Radio />}
                                label={`🏠 ${t('checkout.address.home')}`}
                                sx={{
                                    '& .MuiFormControlLabel-label': {
                                        fontWeight: 600,
                                        color: '#666',
                                    },
                                }}
                            />
                            <FormControlLabel
                                value="office"
                                control={<Radio />}
                                label={`🏢 ${t('checkout.address.office')}`}
                                sx={{
                                    '& .MuiFormControlLabel-label': {
                                        fontWeight: 600,
                                        color: '#666',
                                    },
                                }}
                            />
                        </RadioGroup>
                    </FormControl>
                </DialogContent>
                <DialogActions sx={{ p: 3 }}>
                    <Button 
                        onClick={handleDialogClose}
                        variant="outlined"
                        sx={{
                            borderColor: '#ff4757',
                            color: '#ff4757',
                            borderRadius: '12px',
                            px: 3,
                            fontWeight: 600,
                            '&:hover': {
                                borderColor: '#ff4757',
                                backgroundColor: 'rgba(255, 71, 87, 0.1)',
                            },
                        }}
                    >
                        {`❌ ${t('checkout.address.cancel')}`}
                    </Button>
                    <Button
                        onClick={newAddress.id ? handleEditAddress : handleSaveAddress}
                        variant="contained"
                        sx={{
                            backgroundColor: '#ff6b81',
                            color: 'white',
                            borderRadius: '12px',
                            px: 3,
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
                        💾 {newAddress.id ? t('checkout.address.saveChanges') : t('checkout.address.save')}
                    </Button>
                </DialogActions>
            </Dialog>
        </Container>
    );
};

export default CheckoutPage;
