import React from 'react';
import { Box } from '@mui/material';
import { usePetCareQuery } from '../api/petCareApi';
import { useLanguage } from '../../../i18n/LanguageContext';
import { DataState, EmptyText, PageHeader } from '../components/common';
import { ArticleCard } from '../components/ArticleCard';

const HealthArticlesPage = () => {
  const { t } = useLanguage();
  const { data: articles, loading, error, reload } = usePetCareQuery('get_articles');

  return (
    <Box>
      <PageHeader
        crumb={t('petCare.articles.crumb')}
        eyebrow={t('petCare.articles.eyebrow')}
        title={t('petCare.articles.title')}
        subtitle={t('petCare.articles.subtitle')}
      />

      <DataState loading={loading} error={error} onRetry={reload}>
        {articles?.length ? (
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(3, 1fr)' }, gap: 2.5 }}>
            {articles.map((a) => <ArticleCard key={a.id} article={a} />)}
          </Box>
        ) : (
          <EmptyText>{t('petCare.articles.empty')}</EmptyText>
        )}
      </DataState>
    </Box>
  );
};

export default HealthArticlesPage;
