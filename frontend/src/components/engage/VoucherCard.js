import React from 'react';
import { Box, Button, Typography, Chip } from '@mui/material';
import { toast } from 'react-toastify';
import { useLanguage } from '../../i18n/LanguageContext';

const PINK = '#ff6b81';
export const money = (v) => Number(v || 0).toLocaleString('vi-VN');

// Thẻ voucher dùng ở trang Sự kiện, Kho voucher, Ví của tôi
const VoucherCard = ({ coupon, onClaim, claiming = false, compact = false }) => {
  const { t, lang } = useLanguage();
  if (!coupon) return null;
  const percent = coupon.discountType === 'PERCENT';
  const headline = percent
    ? t('engage.events.percentOff', { value: coupon.discountValue })
    : t('engage.events.fixedOff', { value: money(coupon.discountValue) });

  const details = [];
  if (percent && coupon.maxDiscountAmount) details.push(t('engage.events.maxOff', { value: money(coupon.maxDiscountAmount) }));
  if (coupon.minOrderAmount > 0) details.push(t('engage.events.minOrder', { value: money(coupon.minOrderAmount) }));
  if (coupon.remaining !== null && coupon.remaining !== undefined) details.push(t('engage.events.remaining', { count: coupon.remaining }));

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(coupon.code);
      toast.success(t('engage.common.copied'));
    } catch {
      toast.info(coupon.code); // trình duyệt chặn clipboard: hiện mã để khách tự chép
    }
  };

  return (
    <Box sx={{ display: 'flex', borderRadius: '16px', overflow: 'hidden', border: '1px dashed #ffb3c1', bgcolor: '#fff', minHeight: compact ? 84 : 104 }}>
      <Box sx={{ width: compact ? 104 : 132, flexShrink: 0, bgcolor: PINK, color: '#fff', display: 'flex', alignItems: 'center', justifyContent: 'center', textAlign: 'center', p: 1 }}>
        <Typography sx={{ fontWeight: 800, fontSize: compact ? 15 : 18, lineHeight: 1.2 }}>{headline}</Typography>
      </Box>
      <Box sx={{ flex: 1, p: 1.5, minWidth: 0, display: 'flex', flexDirection: 'column', justifyContent: 'center', gap: 0.5 }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, flexWrap: 'wrap' }}>
          <Typography sx={{ fontWeight: 800, color: '#2b2d42', letterSpacing: 1, fontFamily: 'monospace' }}>{coupon.code}</Typography>
          {coupon.personal && <Chip size="small" label={t('engage.vouchers.personal')} sx={{ bgcolor: '#fff0f3', color: PINK, fontWeight: 600 }} />}
        </Box>
        {coupon.description && <Typography sx={{ fontSize: 12.5, color: '#555' }} noWrap>{coupon.description}</Typography>}
        {details.length > 0 && <Typography sx={{ fontSize: 12, color: '#888' }}>{details.join(' · ')}</Typography>}
        {coupon.endDate && (
          <Typography sx={{ fontSize: 12, color: '#888' }}>
            {t('engage.vouchers.validUntil', { date: new Date(coupon.endDate).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN') })}
          </Typography>
        )}
      </Box>
      <Box sx={{ display: 'flex', flexDirection: 'column', justifyContent: 'center', gap: 0.5, pr: 1.5, flexShrink: 0 }}>
        {onClaim && (
          <Button
            size="small"
            variant="contained"
            disabled={coupon.claimed || claiming}
            onClick={() => onClaim(coupon)}
            sx={{ bgcolor: PINK, borderRadius: '999px', textTransform: 'none', fontWeight: 700, '&:hover': { bgcolor: '#ff4757' } }}
          >
            {coupon.claimed ? t('engage.events.claimed') : t('engage.events.claim')}
          </Button>
        )}
        <Button size="small" onClick={copy} sx={{ textTransform: 'none', color: PINK, fontWeight: 600 }}>
          {t('engage.common.copy')}
        </Button>
      </Box>
    </Box>
  );
};

export default VoucherCard;
