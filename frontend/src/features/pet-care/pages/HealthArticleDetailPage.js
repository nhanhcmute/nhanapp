import React from 'react';
import { Box, Button, Typography } from '@mui/material';
import { useNavigate, useParams } from 'react-router-dom';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import AutoAwesomeOutlinedIcon from '@mui/icons-material/AutoAwesomeOutlined';
import CalendarMonthOutlinedIcon from '@mui/icons-material/CalendarMonthOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import { usePetCareQuery } from '../api/petCareApi';
import { useLanguage } from '../../../i18n/LanguageContext';
import { Card, DataState, Notice, PageHeader, Pill, SectionHeading } from '../components/common';
import { ArticleCard } from '../components/ArticleCard';
import { pc, primaryBtnSx, outlineBtnSx } from '../petCareStyles';

const textSx = { color: pc.muted, fontSize: 15, lineHeight: 1.85 };
const headingSx = { fontSize: 19, fontWeight: 800, color: pc.ink, mb: 1.5 };

const BulletList = ({ items }) => {
  const { pick } = useLanguage();
  if (!items?.length) return null;
  return (
    <Box component="ul" sx={{ m: 0, pl: 2.5, display: 'grid', gap: 0.75, '& li::marker': { color: pc.primary } }}>
      {items.map((item, i) => <Typography component="li" key={i} sx={textSx}>{pick(item)}</Typography>)}
    </Box>
  );
};

// 3 bài liên quan: ưu tiên cùng chủ đề, thiếu thì lấy các bài kế tiếp
const relatedTo = (article, list) => {
  const others = list.filter((a) => a.id !== article.id);
  const sameTag = others.filter((a) => a.tag.vi === article.tag.vi);
  const next = others.filter((a) => a.order > article.order);
  return [...new Set([...sameTag, ...next, ...others])].slice(0, 3);
};

const ArticleContent = ({ article }) => {
  const { t, pick } = useLanguage();
  const navigate = useNavigate();
  const { data: articles } = usePetCareQuery('get_articles');
  const related = articles ? relatedTo(article, articles) : [];

  return (
    <>
      <Card sx={{ overflow: 'hidden' }}>
        <Box sx={{ height: { xs: 130, md: 180 }, background: article.gradient, display: 'grid', placeItems: 'center', fontSize: { xs: 64, md: 88 } }}>
          {article.emoji}
        </Box>
        <Box sx={{ p: { xs: 2.5, md: 4 }, maxWidth: 800, mx: 'auto' }}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, mb: 2 }}>
            <Pill>{pick(article.tag)}</Pill>
            <Typography sx={{ fontSize: 12, color: pc.faint }}>{t('petCare.articles.minutes', { n: article.readMinutes })}</Typography>
          </Box>
          <Typography sx={{ ...textSx, color: pc.ink, fontSize: 16 }}>{pick(article.intro)}</Typography>

          {article.keyPoints?.length > 0 && (
            <Box sx={{ mt: 3, p: 2.5, borderRadius: '16px', bgcolor: pc.greenSoft }}>
              <Typography sx={{ fontWeight: 800, color: pc.ink, mb: 1.5 }}>{t('petCare.articles.keyPoints')}</Typography>
              <Box sx={{ display: 'grid', gap: 1 }}>
                {article.keyPoints.map((point, i) => (
                  <Box key={i} sx={{ display: 'flex', gap: 1.25, alignItems: 'flex-start' }}>
                    <CheckCircleOutlineIcon sx={{ fontSize: 18, color: pc.green, mt: '3px' }} />
                    <Typography sx={{ fontSize: 14, color: pc.ink, lineHeight: 1.7 }}>{pick(point)}</Typography>
                  </Box>
                ))}
              </Box>
            </Box>
          )}

          {article.sections?.map((section, i) => (
            <Box component="section" key={i} sx={{ mt: 4 }}>
              <Typography component="h2" sx={headingSx}>{pick(section.heading)}</Typography>
              {section.paragraphs?.map((p, j) => <Typography key={j} sx={{ ...textSx, mb: 1.5 }}>{pick(p)}</Typography>)}
              <BulletList items={section.bullets} />
            </Box>
          ))}

          {article.vetSigns?.length > 0 && (
            <Box sx={{ mt: 4, p: 2.5, borderRadius: '16px', bgcolor: pc.redSoft, border: '1px solid #ffd0cc' }}>
              <Typography component="h2" sx={{ fontWeight: 800, color: '#b42318', mb: 1.5 }}>{t('petCare.articles.vetSigns')}</Typography>
              <BulletList items={article.vetSigns} />
            </Box>
          )}

          <Notice sx={{ mt: 3 }}>{t('petCare.articles.disclaimer')}</Notice>

          <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.5, mt: 3 }}>
            <Button startIcon={<CalendarMonthOutlinedIcon />} sx={primaryBtnSx} onClick={() => navigate('/pet-care/appointments')}>
              {t('petCare.dashboard.bookVet')}
            </Button>
            <Button startIcon={<AutoAwesomeOutlinedIcon />} sx={outlineBtnSx} onClick={() => navigate('/pet-care/ai-consultation')}>
              {t('petCare.dashboard.askAi')}
            </Button>
          </Box>
        </Box>
      </Card>

      {related.length > 0 && (
        <Box sx={{ mt: 4 }}>
          <SectionHeading title={t('petCare.articles.related')} />
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(3, 1fr)' }, gap: 2.5 }}>
            {related.map((a) => <ArticleCard key={a.id} article={a} />)}
          </Box>
        </Box>
      )}
    </>
  );
};

const HealthArticleDetailPage = () => {
  const { articleId } = useParams();
  const navigate = useNavigate();
  const { t, pick } = useLanguage();
  const { data: article, loading, error, reload } = usePetCareQuery('get_article', { id: articleId });
  const notFound = error?.status === 404;

  return (
    <Box>
      <PageHeader
        crumb={t('petCare.articles.crumb')}
        title={article ? pick(article.title) : t('petCare.articles.crumb')}
        subtitle={article ? pick(article.summary) : undefined}
        action={
          <Button startIcon={<ArrowBackIcon />} sx={outlineBtnSx} onClick={() => navigate('/pet-care/articles')}>
            {t('petCare.articles.back')}
          </Button>
        }
      />

      {notFound ? (
        <Notice>{t('petCare.articles.notFound')}</Notice>
      ) : (
        <DataState loading={loading} error={error} onRetry={reload}>
          {article && <ArticleContent article={article} />}
        </DataState>
      )}
    </Box>
  );
};

export default HealthArticleDetailPage;
