import React, { useCallback, useEffect, useState } from 'react';
import { Alert, Box, Button, Chip, CircularProgress, Pagination, Paper, Tab, Tabs, Typography } from '@mui/material';
import { toast } from 'react-toastify';
import { adminApi, blogImageUrl } from '../../services/engageService';
import { useLanguage } from '../../i18n/LanguageContext';
import { confirmDialog } from '../../utils/confirm';

const PINK = '#ff6b81';

// Admin kiểm duyệt bài đăng trong Cộng đồng: xem bài bị báo cáo, ẩn/hiện, xóa
const BlogModerationPage = () => {
  const { t, lang } = useLanguage();
  const [reported, setReported] = useState(false);
  const [page, setPage] = useState(1);
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [busyId, setBusyId] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setData(await adminApi.blog.posts({ reported, page, pageSize: 10 }));
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [reported, page, t]);

  useEffect(() => { load(); }, [load]);

  const act = async (id, fn, message) => {
    setBusyId(id);
    try {
      await fn();
      toast.success(message);
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setBusyId('');
    }
  };

  const items = data?.items || [];

  return (
    <Box sx={{ p: { xs: 1, md: 3 }, display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color: PINK }}>🛡️ {t('engage.admin.blog.title')}</Typography>

      <Tabs value={reported ? 1 : 0} onChange={(e, v) => { setReported(v === 1); setPage(1); }} sx={{ '& .Mui-selected': { color: PINK }, '& .MuiTabs-indicator': { bgcolor: PINK } }}>
        <Tab label={t('engage.admin.blog.all')} sx={{ textTransform: 'none', fontWeight: 700 }} />
        <Tab label={t('engage.admin.blog.reported')} sx={{ textTransform: 'none', fontWeight: 700 }} />
      </Tabs>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}
      {!loading && !error && items.length === 0 && <Typography sx={{ color: '#999', textAlign: 'center', py: 4 }}>{t('engage.admin.blog.empty')}</Typography>}

      {items.map((p) => (
        <Paper key={p.id} sx={{ p: 2, borderRadius: '16px', display: 'flex', gap: 2, flexWrap: { xs: 'wrap', md: 'nowrap' }, opacity: p.status === 'HIDDEN' ? 0.6 : 1 }}>
          <Box sx={{ display: 'flex', gap: 0.5, flexShrink: 0 }}>
            {p.images.slice(0, 2).map((src) => <Box key={src} component="img" src={blogImageUrl(src)} alt="" sx={{ width: 96, height: 96, objectFit: 'cover', borderRadius: '10px' }} />)}
          </Box>
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <Box sx={{ display: 'flex', gap: 1, alignItems: 'center', flexWrap: 'wrap' }}>
              <Typography sx={{ fontWeight: 700 }}>{p.userName}</Typography>
              <Typography sx={{ fontSize: 12, color: '#888' }}>{new Date(p.createdAt).toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN')}</Typography>
              {p.status === 'HIDDEN' && <Chip size="small" label={t('engage.admin.blog.hidden')} />}
              {p.reportCount > 0 && <Chip size="small" color="error" label={t('engage.admin.blog.reports', { count: p.reportCount })} />}
            </Box>
            <Typography sx={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word', mt: 0.5 }}>{p.caption}</Typography>
            <Typography sx={{ fontSize: 12.5, color: '#888', mt: 0.5 }}>❤ {p.likeCount} · 💬 {p.commentCount}</Typography>
          </Box>
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 0.5 }}>
            <Button size="small" variant="outlined" disabled={busyId === p.id} onClick={() => act(p.id, () => adminApi.blog.setVisible(p.id, p.status === 'HIDDEN'), t('engage.admin.blog.updated'))} sx={{ textTransform: 'none' }}>
              {p.status === 'HIDDEN' ? t('engage.admin.blog.show') : t('engage.admin.blog.hide')}
            </Button>
            <Button size="small" color="error" disabled={busyId === p.id} onClick={async () => (await confirmDialog(t('engage.common.confirmDelete'))) && act(p.id, () => adminApi.blog.remove(p.id), t('engage.blog.deleted'))} sx={{ textTransform: 'none' }}>
              {t('engage.common.delete')}
            </Button>
          </Box>
        </Paper>
      ))}

      {data?.totalPages > 1 && (
        <Box sx={{ display: 'flex', justifyContent: 'center' }}>
          <Pagination count={data.totalPages} page={page} onChange={(e, p) => setPage(p)} color="primary" />
        </Box>
      )}
    </Box>
  );
};

export default BlogModerationPage;
