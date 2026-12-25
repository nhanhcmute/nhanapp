import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Alert, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, Pagination, Paper,
  Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { adminApi } from '../../services/engageService';
import { useLanguage } from '../../i18n/LanguageContext';

const money = (v) => `${Number(v || 0).toLocaleString('vi-VN')} VND`;

// Khách hàng thật từ MongoDB, số đơn và tổng tiền tính từ bảng đơn hàng
const CustomerManagement = () => {
  const { t, lang } = useLanguage();
  const [keyword, setKeyword] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [selected, setSelected] = useState(null);
  const timer = useRef(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setData(await adminApi.customers.list({ keyword: search, page }));
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [search, page, t]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => () => clearTimeout(timer.current), []);

  const onKeyword = (value) => {
    setKeyword(value);
    clearTimeout(timer.current);
    timer.current = setTimeout(() => { setPage(1); setSearch(value.trim()); }, 400);
  };

  const fmtDate = (iso) => (iso ? new Date(iso).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN') : '—');
  const items = data?.items || [];

  return (
    <Box sx={{ p: 3 }}>
      <Typography variant="h4" gutterBottom>{t('admin.customers.title')}</Typography>

      <TextField label={t('admin.customers.search')} variant="outlined" fullWidth value={keyword} onChange={(e) => onKeyword(e.target.value)} sx={{ mb: 2 }} />

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}><CircularProgress /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && (
        <>
          <TableContainer component={Paper}>
            <Table sx={{ minWidth: 650 }}>
              <TableHead>
                <TableRow>
                  <TableCell>{t('admin.customers.name')}</TableCell>
                  <TableCell>{t('admin.common.email')}</TableCell>
                  <TableCell>{t('admin.customers.phone')}</TableCell>
                  <TableCell>{t('admin.customers.orders')}</TableCell>
                  <TableCell>{t('admin.customers.spent')}</TableCell>
                  <TableCell>{t('admin.common.actions')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {items.length === 0 && <TableRow><TableCell colSpan={6} sx={{ textAlign: 'center', color: '#999', py: 4 }}>{t('admin.customers.empty')}</TableCell></TableRow>}
                {items.map((c) => (
                  <TableRow key={c.id} hover>
                    <TableCell>{c.name}</TableCell>
                    <TableCell>{c.email}</TableCell>
                    <TableCell>{c.phone || '—'}</TableCell>
                    <TableCell>{c.orderCount}</TableCell>
                    <TableCell>{money(c.totalSpent)}</TableCell>
                    <TableCell><Button onClick={() => setSelected(c)}>{t('admin.customers.viewDetail')}</Button></TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          <Typography sx={{ fontSize: 12.5, color: '#888', mt: 1 }}>{t('admin.customers.spentNote')}</Typography>
        </>
      )}

      {data?.totalPages > 1 && (
        <Box sx={{ display: 'flex', justifyContent: 'center', mt: 2 }}>
          <Pagination count={data.totalPages} page={page} onChange={(e, p) => setPage(p)} color="primary" />
        </Box>
      )}

      <Dialog open={Boolean(selected)} onClose={() => setSelected(null)} fullWidth maxWidth="sm">
        <DialogTitle>{selected && t('admin.customers.detail', { name: selected.name })}</DialogTitle>
        {selected && (
          <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 0.75 }}>
            <Typography>Email: {selected.email}</Typography>
            <Typography>{t('admin.customers.phoneLine', { v: selected.phone || '—' })}</Typography>
            <Typography>{t('admin.customers.joined')}: {fmtDate(selected.createdAt)}</Typography>
            <Typography>{t('admin.customers.orders')}: {selected.orderCount} · {t('admin.customers.completedOrders')}: {selected.completedCount}</Typography>
            <Typography>{t('admin.customers.spentLine', { v: Number(selected.totalSpent).toLocaleString('vi-VN') })}</Typography>
            <Typography sx={{ fontWeight: 700, mt: 1 }}>{t('admin.customers.recentOrders')}</Typography>
            {selected.recentOrders.length === 0 && <Typography sx={{ color: '#999' }}>{t('admin.customers.noOrders')}</Typography>}
            {selected.recentOrders.map((o) => (
              <Box key={o.code} sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 1, borderBottom: '1px solid #eee', py: 0.75 }}>
                <Box>
                  <Typography sx={{ fontWeight: 600, fontSize: 14 }}>#{o.code}</Typography>
                  <Typography sx={{ fontSize: 12, color: '#888' }}>{fmtDate(o.createdAt)}</Typography>
                </Box>
                <Chip size="small" label={t(`admin.customers.orderStatuses.${o.status}`)} color={o.status === 'COMPLETED' ? 'success' : 'default'} />
                <Typography sx={{ fontWeight: 600, fontSize: 14 }}>{money(o.amount)}</Typography>
              </Box>
            ))}
          </DialogContent>
        )}
        <DialogActions sx={{ p: 2 }}>
          <Button onClick={() => setSelected(null)}>{t('admin.customers.close')}</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
};

export default CustomerManagement;
