import React, { useCallback, useEffect, useState } from 'react';
import { Box, Container, Typography, CircularProgress, Chip, ToggleButton, ToggleButtonGroup, Button, Alert } from '@mui/material';
import { Link, useNavigate } from 'react-router-dom';
import { toast } from 'react-toastify';
import { FaPaw } from 'react-icons/fa';
import { eventApi, couponApi } from '../services/engageService';
import { getUser } from '../utils/auth';
import { useLanguage } from '../i18n/LanguageContext';
import VoucherCard from '../components/engage/VoucherCard';

const PINK = '#ff6b81';
const phaseColor = { ongoing: '#2e9e5b', upcoming: '#f0a020', ended: '#9aa0a6' };

export const EventBanner = ({ event, height = 160 }) => (
  <Box
    sx={{
      height,
      background: event.bannerImage ? `url(${event.bannerImage}) center/cover` : 'linear-gradient(135deg, #ff6b81 0%, #ffa8b5 100%)',
      display: 'flex', alignItems: 'center', justifyContent: 'center', color: '#fff',
    }}
  >
    {!event.bannerImage && <FaPaw size={48} />}
  </Box>
);

export const EventMeta = ({ event }) => {
  const { t, lang } = useLanguage();
  const fmt = (d) => new Date(d).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN');
  return (
    <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>
      <Chip size="small" label={t(`engage.events.${event.phase}`)} sx={{ bgcolor: phaseColor[event.phase], color: '#fff', fontWeight: 700 }} />
      <Chip size="small" label={t(`engage.events.types.${event.type}`)} sx={{ bgcolor: '#fff0f3', color: PINK, fontWeight: 600 }} />
      {event.audience === 'DOG' && <Chip size="small" label={t('engage.events.forDogs')} variant="outlined" />}
      {event.audience === 'CAT' && <Chip size="small" label={t('engage.events.forCats')} variant="outlined" />}
      <Typography sx={{ fontSize: 12.5, color: '#888' }}>{fmt(event.startDate)} – {fmt(event.endDate)}</Typography>
    </Box>
  );
};

const EventsPage = () => {
  const { t } = useLanguage();
  const navigate = useNavigate();
  const [events, setEvents] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [filter, setFilter] = useState('all');
  const [claimedCodes, setClaimedCodes] = useState(new Set());
  const [claiming, setClaiming] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setEvents(await eventApi.list());
      if (getUser()) {
        const wallet = await couponApi.mine().catch(() => []);
        setClaimedCodes(new Set(wallet.map((c) => c.code)));
      }
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { load(); }, [load]);

  const claim = async (coupon) => {
    if (!getUser()) {
      toast.info(t('engage.common.loginRequired'));
      navigate('/login', { state: { from: '/events' } });
      return;
    }
    setClaiming(coupon.code);
    try {
      await couponApi.claim(coupon.code);
      setClaimedCodes((prev) => new Set(prev).add(coupon.code));
      toast.success(t('engage.events.claimSuccess'));
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setClaiming('');
    }
  };

  const visible = events.filter((e) => filter === 'all' || e.phase === filter);

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Box sx={{ textAlign: 'center', mb: 3 }}>
        <Typography variant="h4" sx={{ fontWeight: 800, color: PINK }}>🎉 {t('engage.events.title')}</Typography>
        <Typography sx={{ color: '#777', mt: 0.5 }}>{t('engage.events.subtitle')}</Typography>
      </Box>

      <Box sx={{ display: 'flex', justifyContent: 'center', mb: 3 }}>
        <ToggleButtonGroup value={filter} exclusive onChange={(e, v) => v && setFilter(v)} size="small" sx={{ flexWrap: 'wrap' }}>
          {['all', 'ongoing', 'upcoming', 'ended'].map((f) => (
            <ToggleButton key={f} value={f} sx={{ textTransform: 'none', px: 2 }}>{t(`engage.events.${f}`)}</ToggleButton>
          ))}
        </ToggleButtonGroup>
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}><CircularProgress sx={{ color: PINK }} /></Box>}

      {!loading && error && (
        <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>
      )}

      {!loading && !error && visible.length === 0 && (
        <Typography sx={{ textAlign: 'center', color: '#999', py: 6 }}>{t('engage.events.empty')}</Typography>
      )}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 3 }}>
        {visible.map((ev) => (
          <Box key={ev.id} sx={{ borderRadius: '20px', overflow: 'hidden', bgcolor: '#fff', border: '1px solid #ffe1e7', boxShadow: '0 6px 18px rgba(255,107,129,0.1)', opacity: ev.phase === 'ended' ? 0.7 : 1 }}>
            <Link to={`/events/${ev.id}`} style={{ textDecoration: 'none', color: 'inherit' }}>
              <EventBanner event={ev} />
              <Box sx={{ p: 2, display: 'flex', flexDirection: 'column', gap: 1 }}>
                <EventMeta event={ev} />
                <Typography sx={{ fontWeight: 800, fontSize: 18, color: '#2b2d42' }}>{ev.title}</Typography>
                {ev.summary && <Typography sx={{ color: '#666', fontSize: 14 }}>{ev.summary}</Typography>}
              </Box>
            </Link>
            {ev.coupon && ev.phase !== 'ended' && (
              <Box sx={{ px: 2, pb: 2 }}>
                <VoucherCard
                  compact
                  coupon={{ ...ev.coupon, claimed: claimedCodes.has(ev.coupon.code) }}
                  onClaim={claim}
                  claiming={claiming === ev.coupon.code}
                />
              </Box>
            )}
          </Box>
        ))}
      </Box>
    </Container>
  );
};

export default EventsPage;
