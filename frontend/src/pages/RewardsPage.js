import React, { useCallback, useEffect, useState } from 'react';
import { Box, Container, Typography, CircularProgress, LinearProgress, Button, Alert, Chip } from '@mui/material';
import { toast } from 'react-toastify';
import { loyaltyApi } from '../services/engageService';
import { useLanguage } from '../i18n/LanguageContext';

const PINK = '#ff6b81';
const rankColors = { 'Đồng': '#b87333', 'Bạc': '#8e99a4', 'Vàng': '#e6a700', 'Kim cương': '#3aa8e8' };

const RewardsPage = () => {
  const { t, lang } = useLanguage();
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [redeeming, setRedeeming] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setData(await loyaltyApi.get());
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { load(); }, [load]);

  const redeem = async (reward) => {
    setRedeeming(reward.id);
    try {
      const res = await loyaltyApi.redeem(reward.id);
      toast.success(t('engage.rewards.redeemSuccess', { code: res.code }), { autoClose: 6000 });
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setRedeeming('');
    }
  };

  if (loading) return <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}><CircularProgress sx={{ color: PINK }} /></Box>;
  if (error || !data) {
    return (
      <Container maxWidth="sm" sx={{ py: 6 }}>
        <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error || t('engage.common.loadError')}</Alert>
      </Container>
    );
  }

  const rankLabel = (name) => t(`engage.rewards.ranks.${name}`);
  const currentFrom = data.ranks.find((r) => r.name === data.rank)?.from ?? 0;
  const progress = data.nextRankAt ? Math.min(100, ((data.lifetimePoints - currentFrom) / (data.nextRankAt - currentFrom)) * 100) : 100;

  return (
    <Container maxWidth="md" sx={{ py: 4, display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Typography variant="h4" sx={{ fontWeight: 800, color: PINK, textAlign: 'center' }}>🏆 {t('engage.rewards.title')}</Typography>

      <Box sx={{ borderRadius: '24px', p: 3, color: '#fff', background: `linear-gradient(135deg, ${PINK}, #ffa8b5)`, display: 'flex', flexDirection: 'column', gap: 1.5 }}>
        <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
          <Box>
            <Typography sx={{ opacity: 0.9 }}>{t('engage.rewards.yourPoints')}</Typography>
            <Typography sx={{ fontSize: 44, fontWeight: 800, lineHeight: 1 }}>{data.points.toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN')}</Typography>
          </Box>
          <Chip label={`${t('engage.rewards.rank')}: ${rankLabel(data.rank)}`} sx={{ bgcolor: '#fff', color: rankColors[data.rank], fontWeight: 800, fontSize: 15, height: 36 }} />
        </Box>
        <LinearProgress variant="determinate" value={progress} sx={{ height: 10, borderRadius: 5, bgcolor: 'rgba(255,255,255,0.35)', '& .MuiLinearProgress-bar': { bgcolor: '#fff' } }} />
        <Typography sx={{ fontSize: 13.5 }}>
          {data.nextRank ? t('engage.rewards.toNext', { points: Math.max(0, data.nextRankAt - data.lifetimePoints), rank: rankLabel(data.nextRank) }) : t('engage.rewards.topRank')}
        </Typography>
        <Typography sx={{ fontSize: 13, opacity: 0.9 }}>{t('engage.rewards.multiplier', { value: data.multiplier })}</Typography>
      </Box>

      <Box>
        <Typography sx={{ fontWeight: 800, fontSize: 20, mb: 1.5 }}>{t('engage.rewards.redeemTitle')}</Typography>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
          {data.rewards.map((r) => {
            const enough = data.points >= r.cost;
            return (
              <Box key={r.id} sx={{ border: '1px solid #ffe1e7', borderRadius: '18px', p: 2, bgcolor: '#fff', display: 'flex', flexDirection: 'column', gap: 1.5, justifyContent: 'space-between' }}>
                <Typography sx={{ fontWeight: 700, color: '#2b2d42' }}>{r.name}</Typography>
                <Box>
                  <Typography sx={{ color: PINK, fontWeight: 800, mb: 1 }}>{t('engage.rewards.cost', { points: r.cost })}</Typography>
                  <Button fullWidth variant="contained" disabled={!enough || Boolean(redeeming)} onClick={() => redeem(r)} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', fontWeight: 700, '&:hover': { bgcolor: '#ff4757' } }}>
                    {redeeming === r.id ? '...' : enough ? t('engage.rewards.redeem') : t('engage.rewards.notEnough')}
                  </Button>
                </Box>
              </Box>
            );
          })}
        </Box>
      </Box>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 3 }}>
        <Box>
          <Typography sx={{ fontWeight: 800, fontSize: 18, mb: 1 }}>{t('engage.rewards.earnTitle')}</Typography>
          <Box component="ul" sx={{ m: 0, pl: 2.5, color: '#555', lineHeight: 1.9 }}>
            {t('engage.rewards.earn').map((line) => <li key={line}>{line}</li>)}
          </Box>
        </Box>
        <Box>
          <Typography sx={{ fontWeight: 800, fontSize: 18, mb: 1 }}>{t('engage.rewards.historyTitle')}</Typography>
          {data.history.length === 0 && <Typography sx={{ color: '#999' }}>{t('engage.rewards.historyEmpty')}</Typography>}
          {data.history.map((h, i) => (
            <Box key={i} sx={{ display: 'flex', justifyContent: 'space-between', gap: 1, py: 0.75, borderBottom: '1px solid #f3e4e8' }}>
              <Box sx={{ minWidth: 0 }}>
                <Typography sx={{ fontSize: 14 }} noWrap>{h.reason}</Typography>
                <Typography sx={{ fontSize: 12, color: '#999' }}>{new Date(h.createdAt).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN')}</Typography>
              </Box>
              <Typography sx={{ fontWeight: 800, color: h.delta > 0 ? '#2e9e5b' : '#d64550' }}>{h.delta > 0 ? `+${h.delta}` : h.delta}</Typography>
            </Box>
          ))}
        </Box>
      </Box>
    </Container>
  );
};

export default RewardsPage;
