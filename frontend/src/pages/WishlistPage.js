import React, { useCallback, useEffect, useState } from 'react';
import { Box, Container, Typography, CircularProgress, Alert, Button } from '@mui/material';
import { Link } from 'react-router-dom';
import HomeProductCard from '../components/home/HomeProductCard';
import { wishlistApi } from '../services/engageService';
import { useLanguage } from '../i18n/LanguageContext';

const PINK = '#ff6b81';

const WishlistPage = () => {
  const { t } = useLanguage();
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setItems(await wishlistApi.list());
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { load(); }, [load]);

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Box sx={{ textAlign: 'center', mb: 3 }}>
        <Typography variant="h4" sx={{ fontWeight: 800, color: PINK }}>❤️ {t('engage.wishlist.title')}</Typography>
        <Typography sx={{ color: '#777', fontSize: 14 }}>{t('engage.wishlist.notice')}</Typography>
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && items.length === 0 && (
        <Box sx={{ textAlign: 'center', py: 6 }}>
          <Typography sx={{ color: '#999', mb: 2 }}>{t('engage.wishlist.empty')}</Typography>
          <Button component={Link} to="/productlist" variant="contained" sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px' }}>{t('engage.wishlist.browse')}</Button>
        </Box>
      )}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(3, 1fr)' }, gap: 2 }}>
        {items.map(({ product, priceAtAdd }) => (
          <Box key={product.id}>
            <HomeProductCard product={product} />
            {priceAtAdd > product.basePrice && product.basePrice > 0 && (
              <Typography sx={{ fontSize: 12.5, color: '#2e9e5b', fontWeight: 700, mt: 0.5, pl: 1 }}>
                {t('engage.wishlist.priceDropped', { old: Number(priceAtAdd).toLocaleString('vi-VN') })}
              </Typography>
            )}
          </Box>
        ))}
      </Box>
    </Container>
  );
};

export default WishlistPage;
