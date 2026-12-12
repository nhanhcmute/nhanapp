import React, { useState, useEffect } from 'react';
import { Container, TextField, Button, Typography, Box, MenuItem, Paper, Alert, CircularProgress } from '@mui/material';
import { FaPaw } from 'react-icons/fa';
import SaveIcon from '@mui/icons-material/Save';
import Sidebar from '../components/layout/Sidebar';
import { useNavigate } from 'react-router-dom';
import { ref, set } from 'firebase/database'; 
import { database } from '../firebaseConfig';
import axios from 'axios';
import MapComponent from '../components/common/MapComponent';
import { getCoordinatesFromAddress, calculateDistance } from '../utils/shippingUtils';
import { useLanguage } from '../i18n/LanguageContext';
import { toast } from 'react-toastify';

const fieldSx = {
  '& .MuiOutlinedInput-root': {
    borderRadius: '12px',
    '& fieldset': { borderColor: 'rgba(255, 107, 129, 0.3)' },
    '&:hover fieldset': { borderColor: 'rgba(255, 107, 129, 0.5)' },
    '&.Mui-focused fieldset': { borderColor: '#ff6b81' },
  },
  '& .MuiInputLabel-root.Mui-focused': { color: '#ff6b81' },
};

const PersonalInfoPage = () => {
  const { t } = useLanguage();
  const [name, setName] = useState('');
  const [phone, setPhone] = useState('');
  const [dob, setDob] = useState('');
  const [province, setProvince] = useState('');
  const [district, setDistrict] = useState('');
  const [ward, setWard] = useState('');
  const [error, setError] = useState('');
  const [provinces, setProvinces] = useState([]);  // Đổi tên state này từ 'addresses' thành 'provinces'
  const [districts, setDistricts] = useState([]);
  const [wards, setWards] = useState([]);
  const [loading, setLoading] = useState(false);
  // Vị trí trên bản đồ, mặc định TP.HCM khi chưa chọn địa chỉ
  const [mapView, setMapView] = useState({ lat: 10.7769, lon: 106.7009, zoom: 11, label: '' });
  const navigate = useNavigate();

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
    if (province) {
      const fetchDistricts = async () => {
        try {
          setLoading(true);
          const response = await axios.get(`https://provinces.open-api.vn/api/p/${province}?depth=2`);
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
  }, [province]);

  // Lấy danh sách phường/xã dựa trên quận/huyện
  useEffect(() => {
    if (district) {
      const fetchWards = async () => {
        try {
          setLoading(true);
          const response = await axios.get(`https://provinces.open-api.vn/api/d/${district}?depth=2`);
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
  }, [district]);

  // Đưa bản đồ tới nơi đang chọn. Không tìm được phường thì lùi về quận, rồi tỉnh.
  const provinceName = provinces.find((p) => p.code === province)?.name || '';
  const districtName = districts.find((d) => d.code === district)?.name || '';
  const wardName = wards.find((w) => w.code === ward)?.name || '';

  useEffect(() => {
    if (!provinceName) return undefined;
    let cancelled = false;

    const locate = async () => {
      const find = async (parts) => {
        const coords = await getCoordinatesFromAddress(parts.join(', '), 1);
        return coords && { ...coords, label: parts.join(', ') };
      };
      const show = (place, zoom) => setMapView({ lat: place.lat, lon: place.lon, zoom, label: place.label });

      const districtPlace = districtName ? await find([districtName, provinceName]) : null;
      if (cancelled) return;
      if (districtPlace) {
        show(districtPlace, 13);
        if (!wardName) return;
        const wardPlace = await find([wardName, districtName, provinceName]);
        // Tìm theo tên có thể trúng nơi trùng chữ ở quận khác, nên bỏ kết quả nằm quá xa
        if (!cancelled && wardPlace
          && calculateDistance(districtPlace.lat, districtPlace.lon, wardPlace.lat, wardPlace.lon) <= 4) {
          show(wardPlace, 15);
        }
        return;
      }

      const provincePlace = await find([provinceName]);
      if (!cancelled && provincePlace) show(provincePlace, 10);
    };
    locate();

    // Người dùng chọn chỗ khác trước khi có kết quả thì bỏ kết quả cũ
    return () => { cancelled = true; };
  }, [provinceName, districtName, wardName]);

  const handleSubmit = (event) => {
    event.preventDefault();
  
    if (!name || !phone || !dob || !province || !district || !ward) {
      setError(t('account.personal.allRequired'));
      return;
    }
  
    const phoneRegex = /^[0-9]{10}$/;
    if (!phoneRegex.test(phone)) {
      setError(t('account.personal.invalidPhone'));
      return;
    }
  
    const personalInfo = {
      name, phone, dob, province: provinceName, district: districtName, ward: wardName,
      latitude: mapView.lat, longitude: mapView.lon, zoom: mapView.zoom,
    };

    // Trang Hồ sơ đọc từ localStorage
    localStorage.setItem('personalInfo', JSON.stringify(personalInfo));

    // Ghi thêm lên Firebase nhưng không bắt người dùng đợi: lỗi mạng hay quyền không được làm nút Lưu "đứng im"
    set(ref(database, 'personalInfo/' + phone), personalInfo)
      .catch((err) => console.error('Có lỗi khi lưu thông tin lên Firebase:', err));

    toast.success(t('account.personal.saved'));
    navigate('/profile');
  };

  const selectField = (label, value, onChange, options, disabled = false) => (
    <TextField select label={label} value={value} onChange={onChange} disabled={disabled}
      fullWidth margin="normal" sx={fieldSx}>
      {options.map((option) => (
        <MenuItem key={option.code} value={option.code}>{option.name}</MenuItem>
      ))}
    </TextField>
  );

  return (
    <Box
      sx={{
        display: 'flex',
        flexDirection: { xs: 'column', md: 'row' },
        minHeight: '100vh',
        background: 'linear-gradient(135deg, #ffffff 0%, #fff5f7 50%, #ffe8ec 100%)',
      }}
    >
      <Sidebar />
      <Container maxWidth="sm" sx={{ py: 6 }}>
        <Box sx={{ display: 'flex', justifyContent: 'center', alignItems: 'center', gap: 2, mb: 4 }}>
          <FaPaw size={32} color="#ff6b81" />
          <Typography variant="h4" align="center" sx={{ fontWeight: 700, color: '#ff6b81' }}>
            {t('account.personal.title')}
          </Typography>
          <FaPaw size={32} color="#ff6b81" />
        </Box>

        <Paper
          elevation={0}
          component="form"
          noValidate
          onSubmit={handleSubmit}
          sx={{
            p: { xs: 2, sm: 4 },
            backgroundColor: 'rgba(255, 255, 255, 0.85)',
            borderRadius: '24px',
            border: '2px solid rgba(255, 107, 129, 0.2)',
            boxShadow: '0 8px 24px rgba(255, 107, 129, 0.15)',
          }}
        >
          <TextField label={t('account.personal.fullName')} fullWidth margin="normal" sx={fieldSx}
            value={name} onChange={(e) => setName(e.target.value)} />
          <TextField label={t('account.personal.phone')} fullWidth margin="normal" sx={fieldSx}
            value={phone} onChange={(e) => setPhone(e.target.value)} />
          <TextField label={t('account.personal.birthday')} type="date" fullWidth margin="normal" sx={fieldSx}
            value={dob} onChange={(e) => setDob(e.target.value)} InputLabelProps={{ shrink: true }} />

          {selectField(t('checkout.address.province'), province,
            (e) => { setProvince(e.target.value); setDistrict(''); setWard(''); }, provinces)}
          {selectField(t('checkout.address.district'), district,
            (e) => { setDistrict(e.target.value); setWard(''); }, districts, !province)}
          {selectField(t('checkout.address.ward'), ward,
            (e) => setWard(e.target.value), wards, !district)}

          {loading && (
            <Box sx={{ textAlign: 'center', mt: 1 }}>
              <CircularProgress size={28} sx={{ color: '#ff6b81' }} />
            </Box>
          )}

          {/* Hiển thị bản đồ */}
          <Box sx={{ mt: 2, borderRadius: '16px', overflow: 'hidden', border: '2px solid rgba(255, 107, 129, 0.2)' }}>
            <MapComponent latitude={mapView.lat} longitude={mapView.lon} zoom={mapView.zoom} addressLabel={mapView.label} />
          </Box>

          {/* Lỗi đặt ngay trên nút Lưu để người dùng nhìn thấy */}
          {error && <Alert severity="error" sx={{ mt: 2, borderRadius: '12px' }}>{error}</Alert>}

          <Button
            type="submit"
            variant="contained"
            fullWidth
            startIcon={<SaveIcon />}
            disabled={loading}
            sx={{
              mt: 3, py: 1.5, borderRadius: '16px', fontWeight: 600, backgroundColor: '#ff6b81',
              boxShadow: '0 4px 12px rgba(255, 107, 129, 0.3)',
              '&:hover': { backgroundColor: '#ff4757' },
            }}
          >
            {t('account.personal.save')}
          </Button>
        </Paper>
      </Container>
    </Box>
  );
};

export default PersonalInfoPage;
