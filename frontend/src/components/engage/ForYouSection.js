import React, { useEffect, useState } from 'react';
import { Box, Typography, CircularProgress, Chip } from '@mui/material';
import { Link } from 'react-router-dom';
import HomeProductCard from '../home/HomeProductCard';
import { recommendationApi } from '../../services/engageService';
import { getPetTypeHint } from '../../utils/petPreference';
import { useLanguage } from '../../i18n/LanguageContext';

const PINK = '#ff6b81';

// "Dành riêng cho bạn": sản phẩm đúng loài khách nuôi/đã mua (chó thì ra đồ cho chó) + vài giống cùng loài.
// Chưa đủ dữ liệu để cá nhân hóa thì gọi onFallback để trang chủ hiện danh sách mặc định.
const ForYouSection = ({ onAdded, fallback }) => {
  const { t } = useLanguage();
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let cancelled = false;
    recommendationApi
      .get(4, getPetTypeHint())
      .then((d) => !cancelled && setData(d))
      .catch(() => !cancelled && setData(null))
      .finally(() => !cancelled && setLoading(false));
    return () => { cancelled = true; };
  }, []);

  if (loading) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 5 }}>
        <CircularProgress sx={{ color: PINK }} />
      </Box>
    );
  }
  if (!data?.personalized || !data.products?.length) return fallback;

  const title = data.petType === 'Chó' ? t('engage.forYou.forDog') : data.petType === 'Mèo' ? t('engage.forYou.forCat') : t('engage.forYou.title');
  const reason = { pets: 'reasonPets', orders: 'reasonOrders', browsing: 'reasonBrowsing' }[data.reason];

  return (
    <Box>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, flexWrap: 'wrap', mb: 2 }}>
        <Typography sx={{ fontWeight: 800, fontSize: 22, color: '#2b2d42' }}>{title}</Typography>
        {reason && <Chip size="small" label={t(`engage.forYou.${reason}`)} sx={{ bgcolor: '#fff0f3', color: PINK, fontWeight: 600 }} />}
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(4, 1fr)' }, gap: 2 }}>
        {data.products.map((p) => <HomeProductCard key={p.id} product={p} compact onAdded={onAdded} />)}
      </Box>

      {data.breeds?.length > 0 && (
        <Box sx={{ mt: 3 }}>
          <Typography sx={{ fontWeight: 700, color: '#2b2d42', mb: 1.5 }}>{t('engage.forYou.breedsTitle')}</Typography>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: 'repeat(2, 1fr)', md: 'repeat(4, 1fr)' }, gap: 1.5 }}>
            {data.breeds.map((b) => (
              <Box
                key={`${b.kind}-${b.id}`}
                component={Link}
                to={b.kind === 'dog' ? '/dogs' : '/cats'}
                sx={{ textDecoration: 'none', color: 'inherit', borderRadius: '16px', overflow: 'hidden', border: '1px solid #ffe1e7', bgcolor: '#fff', '&:hover': { boxShadow: '0 8px 20px rgba(255,107,129,0.18)' } }}
              >
                <Box component="img" src={b.image} alt={b.name} loading="lazy" onError={(e) => { e.currentTarget.src = '/default-product.jpg'; }} sx={{ width: '100%', height: 120, objectFit: 'cover', display: 'block' }} />
                <Typography sx={{ p: 1, fontSize: 13, fontWeight: 700, textAlign: 'center' }} noWrap>{b.name}</Typography>
              </Box>
            ))}
          </Box>
        </Box>
      )}
    </Box>
  );
};

export default ForYouSection;
