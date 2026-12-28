import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Alert, Box, Button, Chip, CircularProgress, IconButton, MenuItem, Pagination, Paper, Select, Table,
  TableBody, TableCell, TableHead, TableRow, TextField, Tooltip, Typography,
} from '@mui/material';
import DeleteIcon from '@mui/icons-material/Delete';
import { toast } from 'react-toastify';
import { adminApi } from '../../services/engageService';
import { getUser } from '../../utils/auth';
import { useLanguage } from '../../i18n/LanguageContext';
import { confirmDialog } from '../../utils/confirm';

const PINK = '#ff6b81';
const ROLE_COLOR = { 1: 'error', 2: 'default', 3: 'info' };

// Quản lý tài khoản thật trong MongoDB (trước đây trang này đọc Firebase nên quay mãi không có dữ liệu)
const UserManagementPage = () => {
  const { t, lang } = useLanguage();
  const me = getUser();
  const [role, setRole] = useState('');
  const [keyword, setKeyword] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [busyId, setBusyId] = useState('');
  const timer = useRef(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setData(await adminApi.users.list({ keyword: search, role: role || undefined, page }));
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [search, role, page, t]);

  useEffect(() => { load(); }, [load]);
  useEffect(() => () => clearTimeout(timer.current), []);

  const onKeyword = (value) => {
    setKeyword(value);
    clearTimeout(timer.current);
    timer.current = setTimeout(() => { setPage(1); setSearch(value.trim()); }, 400);
  };

  const changeRole = async (user, newRole) => {
    if (newRole === user.role) return;
    if (!await confirmDialog(t('admin.users.confirmRole', { name: user.name || user.username, role: t(`admin.users.roles.${newRole}`) }))) return;
    setBusyId(user.id);
    try {
      await adminApi.users.setRole(user.id, newRole);
      toast.success(t('admin.users.roleUpdated'));
      await load();
    } catch (e) {
      toast.error(e.message || t('admin.users.saveFailed'));
    } finally {
      setBusyId('');
    }
  };

  const remove = async (user) => {
    if (!await confirmDialog(t('admin.users.confirmDelete', { name: user.name || user.username }))) return;
    setBusyId(user.id);
    try {
      await adminApi.users.remove(user.id);
      toast.success(t('admin.users.deleted'));
      await load();
    } catch (e) {
      toast.error(e.message || t('admin.users.deleteFailed'));
    } finally {
      setBusyId('');
    }
  };

  const fmt = (iso) => (iso ? new Date(iso).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN') : t('admin.users.never'));
  const items = data?.items || [];

  return (
    <Box sx={{ p: { xs: 1, md: 3 }, display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color: PINK }}>👥 {t('admin.users.title')}</Typography>

      <Box sx={{ display: 'flex', gap: 2, flexWrap: 'wrap' }}>
        <TextField size="small" value={keyword} onChange={(e) => onKeyword(e.target.value)} placeholder={t('admin.users.search')} sx={{ minWidth: 300, flex: 1 }} />
        <Select size="small" displayEmpty value={role} onChange={(e) => { setRole(e.target.value); setPage(1); }} sx={{ minWidth: 160 }}>
          <MenuItem value="">{t('admin.users.all')}</MenuItem>
          {[1, 2, 3].map((r) => <MenuItem key={r} value={r}>{t(`admin.users.roles.${r}`)}</MenuItem>)}
        </Select>
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && (
        <Paper sx={{ overflowX: 'auto', borderRadius: '16px' }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('admin.users.name')}</TableCell>
                <TableCell>{t('admin.users.username')}</TableCell>
                <TableCell>{t('admin.common.email')}</TableCell>
                <TableCell>{t('admin.users.phone')}</TableCell>
                <TableCell>{t('admin.users.role')}</TableCell>
                <TableCell>{t('admin.users.joined')}</TableCell>
                <TableCell>{t('admin.users.lastLogin')}</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {items.length === 0 && <TableRow><TableCell colSpan={8} sx={{ textAlign: 'center', color: '#999', py: 4 }}>{t('admin.users.empty')}</TableCell></TableRow>}
              {items.map((u) => {
                const self = u.id === me?.id;
                return (
                  <TableRow key={u.id} hover>
                    <TableCell sx={{ fontWeight: 600 }}>{u.name} {self && <Chip size="small" label={t('admin.users.you')} sx={{ ml: 0.5 }} />}</TableCell>
                    <TableCell>{u.username}</TableCell>
                    <TableCell>{u.email}</TableCell>
                    <TableCell>{u.phone}</TableCell>
                    <TableCell>
                      {self
                        ? <Chip size="small" color={ROLE_COLOR[u.role]} label={t(`admin.users.roles.${u.role}`)} />
                        : (
                          <Select size="small" value={u.role} disabled={busyId === u.id} onChange={(e) => changeRole(u, e.target.value)} sx={{ minWidth: 130, fontSize: 13 }}>
                            {[1, 2, 3].map((r) => <MenuItem key={r} value={r}>{t(`admin.users.roles.${r}`)}</MenuItem>)}
                          </Select>
                        )}
                    </TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{fmt(u.createdAt)}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{fmt(u.lastLogin)}</TableCell>
                    <TableCell>
                      {!self && u.role !== 1 && (
                        <Tooltip title={t('engage.common.delete')}>
                          <IconButton size="small" color="error" disabled={busyId === u.id} onClick={() => remove(u)}><DeleteIcon fontSize="small" /></IconButton>
                        </Tooltip>
                      )}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </Paper>
      )}

      {data?.totalPages > 1 && (
        <Box sx={{ display: 'flex', justifyContent: 'center' }}>
          <Pagination count={data.totalPages} page={page} onChange={(e, p) => setPage(p)} color="primary" />
        </Box>
      )}
    </Box>
  );
};

export default UserManagementPage;
