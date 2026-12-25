import React, { useEffect, useState } from 'react';
import { Box, Container, Typography, CircularProgress, Button } from '@mui/material';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { toast } from 'react-toastify';
import { eventApi, couponApi } from '../services/engageService';
import { getUser } from '../utils/auth';
import { useLanguage } from '../i18n/LanguageContext';
import VoucherCard from '../components/engage/VoucherCard';
import { EventBanner, EventMeta } from './EventsPage';

const PINK = '#ff6b81';

// Trang đích khi khách bấm vào thông báo sự kiện (/events/:id)
const EventDetailPage = () => {
  const { id } = useParams();
  const { t } = useLanguage();
  const navigate = useNavigate();
  const [event, setEvent] = useState(null);
  const [loading, setLoading] = useState(true);
  const [notFound, setNotFound] = useState(false);
  const [claimed, setClaimed] = useState(false);
  const [claiming, setClaiming] = useState(false);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      setLoading(true);
      setNotFound(false);
      try {
        const ev = await eventApi.get(id);
        if (cancelled) return;
        setEvent(ev);
        if (ev.coupon && getUser()) {
          const wallet = await couponApi.mine().catch(() => []);
          if (!cancelled) setClaimed(wallet.some((c) => c.code === ev.coupon.code));
        }
      } catch {
        if (!cancelled) setNotFound(true);
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => { cancelled = true; };
  }, [id]);

  const claim = async (coupon) => {
    if (!getUser()) {
      toast.info(t('engage.common.loginRequired'));
      navigate('/login', { state: { from: `/events/${id}` } });
      return;
    }
    setClaiming(true);
    try {
      await couponApi.claim(coupon.code);
      setClaimed(true);
      toast.success(t('engage.events.claimSuccess'));
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setClaiming(false);
    }
  };

  if (loading) return <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}><CircularProgress sx={{ color: PINK }} /></Box>;

  if (notFound || !event) {
    return (
      <Container maxWidth="sm" sx={{ py: 8, textAlign: 'center' }}>
        <Typography sx={{ color: '#777', mb: 2 }}>{t('engage.events.notFound')}</Typography>
        <Button component={Link} to="/events" variant="contained" sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px' }}>{t('engage.events.backToList')}</Button>
      </Container>
    );
  }

  return (
    <Container maxWidth="md" sx={{ py: 4 }}>
      <Button component={Link} to="/events" sx={{ textTransform: 'none', color: PINK, mb: 1 }}>← {t('engage.events.backToList')}</Button>
      <Box sx={{ borderRadius: '24px', overflow: 'hidden', bgcolor: '#fff', border: '1px solid #ffe1e7', boxShadow: '0 8px 24px rgba(255,107,129,0.12)' }}>
        <EventBanner event={event} height={260} />
        <Box sx={{ p: { xs: 2, md: 4 }, display: 'flex', flexDirection: 'column', gap: 2 }}>
          <EventMeta event={event} />
          <Typography variant="h4" sx={{ fontWeight: 800, color: '#2b2d42' }}>{event.title}</Typography>
          {event.summary && <Typography sx={{ color: '#555', fontSize: 16 }}>{event.summary}</Typography>}
          {event.coupon && (
            <>
              <VoucherCard coupon={{ ...event.coupon, claimed }} onClaim={claim} claiming={claiming} />
              <Typography sx={{ fontSize: 13, color: '#888' }}>{t('engage.vouchers.howToUse')}</Typography>
            </>
          )}
          {/* Nội dung do admin nhập: hiện dạng văn bản thuần, giữ xuống dòng */}
          {event.content && <Typography sx={{ whiteSpace: 'pre-wrap', color: '#444', lineHeight: 1.7 }}>{event.content}</Typography>}
          {event.phase !== 'ended' && (
            <Box>
              <Button component={Link} to="/productlist" variant="contained" sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', fontWeight: 700, px: 4, '&:hover': { bgcolor: '#ff4757' } }}>
                {t('engage.events.shopNow')}
              </Button>
            </Box>
          )}
        </Box>
      </Box>
    </Container>
  );
};

export default EventDetailPage;
