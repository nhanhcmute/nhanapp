import React, { useCallback, useEffect, useState } from 'react';
import { Box, Container, Typography, CircularProgress, Tabs, Tab, Alert, Button } from '@mui/material';
import { useNavigate } from 'react-router-dom';
import { toast } from 'react-toastify';
import { couponApi } from '../services/engageService';
import { useLanguage } from '../i18n/LanguageContext';
import VoucherCard from '../components/engage/VoucherCard';

const PINK = '#ff6b81';

// Kho voucher: voucher đang có (lưu vào ví) + ví của tôi (đã lưu, sinh nhật, đổi điểm)
const VouchersPage = () => {
  const { t } = useLanguage();
  const navigate = useNavigate();
  const [tab, setTab] = useState(0);
  const [available, setAvailable] = useState([]);
  const [mine, setMine] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [claiming, setClaiming] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [a, m] = await Promise.all([couponApi.available(), couponApi.mine()]);
      setAvailable(a);
      setMine(m);
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { load(); }, [load]);

  const claim = async (coupon) => {
    setClaiming(coupon.code);
    try {
      await couponApi.claim(coupon.code);
      toast.success(t('engage.events.claimSuccess'));
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setClaiming('');
    }
  };

  const list = tab === 0 ? available : mine;

  return (
    <Container maxWidth="md" sx={{ py: 4 }}>
      <Box sx={{ textAlign: 'center', mb: 2 }}>
        <Typography variant="h4" sx={{ fontWeight: 800, color: PINK }}>🎟️ {t('engage.vouchers.title')}</Typography>
        <Typography sx={{ color: '#777' }}>{t('engage.vouchers.subtitle')}</Typography>
      </Box>

      <Tabs value={tab} onChange={(e, v) => setTab(v)} centered sx={{ mb: 3, '& .Mui-selected': { color: PINK }, '& .MuiTabs-indicator': { bgcolor: PINK } }}>
        <Tab label={t('engage.vouchers.tabAvailable')} sx={{ textTransform: 'none', fontWeight: 700 }} />
        <Tab label={`${t('engage.vouchers.tabMine')} (${mine.length})`} sx={{ textTransform: 'none', fontWeight: 700 }} />
      </Tabs>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && list.length === 0 && (
        <Typography sx={{ textAlign: 'center', color: '#999', py: 6 }}>{tab === 0 ? t('engage.vouchers.emptyAvailable') : t('engage.vouchers.emptyMine')}</Typography>
      )}

      <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
        {list.map((c) => (
          <VoucherCard key={c.code} coupon={c} onClaim={tab === 0 ? claim : undefined} claiming={claiming === c.code} />
        ))}
      </Box>

      {tab === 1 && mine.length > 0 && (
        <Box sx={{ textAlign: 'center', mt: 3 }}>
          <Typography sx={{ color: '#888', fontSize: 13, mb: 1 }}>{t('engage.vouchers.howToUse')}</Typography>
          <Button variant="contained" onClick={() => navigate('/productlist')} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', '&:hover': { bgcolor: '#ff4757' } }}>
            {t('engage.vouchers.useNow')}
          </Button>
        </Box>
      )}
    </Container>
  );
};

export default VouchersPage;
