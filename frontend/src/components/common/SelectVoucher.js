import React, { useState, useEffect } from 'react';
import { Select, MenuItem, FormControl, InputLabel, FormHelperText } from '@mui/material';
import { useLanguage } from '../../i18n/LanguageContext';
import { toast } from 'react-toastify';
import { couponApi } from '../../services/engageService';

// Voucher lấy từ ví của khách trên server (Mongo). Số tiền giảm ở đây chỉ để hiển thị:
// server tính lại khi tạo đơn và mới là giá trị thật.
const calcDiscount = (v, total) => {
  let amount = v.discountType === 'PERCENT' ? (total * v.discountValue) / 100 : v.discountValue;
  if (v.discountType === 'PERCENT' && v.maxDiscountAmount) amount = Math.min(amount, v.maxDiscountAmount);
  return Math.min(Math.round(amount), total);
};

const label = (v) => `${v.code} - ${v.discountType === 'PERCENT' ? `${v.discountValue}%` : `${Number(v.discountValue).toLocaleString('vi-VN')} VND`}`;

const SelectVoucher = ({ onVoucherChange, calculateTotalAmount }) => {
  const { t } = useLanguage();
  const [vouchers, setVouchers] = useState([]);
  const [voucher, setVoucher] = useState('');
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let cancelled = false;
    couponApi.mine()
      .then((list) => { if (!cancelled) setVouchers(list); })
      .catch(() => { if (!cancelled) setFailed(true); });
    return () => { cancelled = true; };
  }, []);

  const handleVoucherChange = (code) => {
    setVoucher(code);
    const found = vouchers.find((v) => v.code === code);
    if (!found) {
      onVoucherChange(0, '');
      return;
    }
    const total = calculateTotalAmount();
    if (total < (found.minOrderAmount || 0)) {
      // Không áp dụng nếu chưa đủ giá trị đơn tối thiểu
      setVoucher('');
      onVoucherChange(0, '');
      toast.warning(t('engage.vouchers.minOrderNotMet', { min: Number(found.minOrderAmount).toLocaleString('vi-VN') }));
      return;
    }
    onVoucherChange(calcDiscount(found, total), found.code);
  };

  return (
    <FormControl fullWidth sx={{ marginBottom: 2 }}>
      <InputLabel>{t('shop.voucher.choose')}</InputLabel>
      <Select value={voucher} onChange={(e) => handleVoucherChange(e.target.value)} label={t('shop.voucher.choose')}>
        <MenuItem value="">{t('engage.vouchers.noVoucher')}</MenuItem>
        {vouchers.map((v) => (
          <MenuItem key={v.code} value={v.code}>{label(v)}</MenuItem>
        ))}
        {vouchers.length === 0 && <MenuItem disabled>{t('shop.voucher.none')}</MenuItem>}
      </Select>
      {failed && <FormHelperText error>{t('engage.common.loadError')}</FormHelperText>}
    </FormControl>
  );
};

export default SelectVoucher;
