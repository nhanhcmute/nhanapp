import React from 'react';
import { Box, Typography } from '@mui/material';
import { Link } from 'react-router-dom';
import { useLanguage } from '../../../i18n/LanguageContext';
import { pc, cardSx } from '../petCareStyles';

export const ArticleCard = ({ article }) => {
  const { t, pick } = useLanguage();
  return (
    <Box
      component={Link} to={`/pet-care/articles/${article.id}`}
      sx={{
        ...cardSx, display: 'block', overflow: 'hidden', textDecoration: 'none', transition: 'all 0.2s ease',
        '&:hover': { transform: 'translateY(-3px)', boxShadow: '0 12px 28px rgba(255, 107, 129, 0.14)' },
      }}
    >
      <Box sx={{ position: 'relative', height: 130, background: article.gradient, display: 'grid', placeItems: 'center', fontSize: 64 }}>
        <Box component="span" sx={{ position: 'absolute', top: 14, left: 14, bgcolor: '#fff', color: pc.primary, fontSize: 11, fontWeight: 700, borderRadius: '8px', px: 1.25, py: 0.5 }}>
          {pick(article.tag)}
        </Box>
        {article.emoji}
      </Box>
      <Box sx={{ p: 2.5 }}>
        <Typography sx={{ fontWeight: 800, color: pc.ink, fontSize: 16, lineHeight: 1.4 }}>{pick(article.title)}</Typography>
        <Typography sx={{ fontSize: 12, color: pc.muted, mt: 1, lineHeight: 1.6 }}>{pick(article.summary)}</Typography>
        <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 1, mt: 1.5 }}>
          <Typography sx={{ fontSize: 13, color: pc.primary, fontWeight: 700 }}>{t('petCare.articles.read')}</Typography>
          <Typography sx={{ fontSize: 11, color: pc.faint }}>{t('petCare.articles.minutes', { n: article.readMinutes })}</Typography>
        </Box>
      </Box>
    </Box>
  );
};
