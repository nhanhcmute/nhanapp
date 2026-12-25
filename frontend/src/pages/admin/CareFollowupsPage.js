import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Alert, Autocomplete, Box, Button, Checkbox, Chip, CircularProgress, Dialog, DialogActions, DialogContent,
  DialogTitle, FormControl, FormControlLabel, IconButton, InputLabel, MenuItem, Pagination, Paper, Select,
  Table, TableBody, TableCell, TableHead, TableRow, Tab, Tabs, TextField, Tooltip, Typography,
} from '@mui/material';
import DeleteIcon from '@mui/icons-material/Delete';
import { toast } from 'react-toastify';
import { adminApi } from '../../services/engageService';
import { useLanguage } from '../../i18n/LanguageContext';
import { confirmDialog } from '../../utils/confirm';

const PINK = '#ff6b81';
const VIEWS = ['open', 'overdue', 'soon', 'done', 'all'];
const MILESTONES = [1, 3, 6, 12, 24];
const statusColor = { PENDING: 'default', REMINDED: 'info', DONE: 'success', SKIPPED: 'default' };
const today = () => new Date().toISOString().slice(0, 10);

const StatCard = ({ label, value, color }) => (
  <Paper sx={{ p: 2, borderRadius: '16px', textAlign: 'center', borderTop: `4px solid ${color}` }}>
    <Typography sx={{ fontSize: 30, fontWeight: 800, color }}>{value ?? '–'}</Typography>
    <Typography sx={{ fontSize: 13, color: '#666' }}>{label}</Typography>
  </Paper>
);

const emptyCreate = () => ({
  customer: null, petName: '', species: 'dog', breed: '', orderCode: '', purchaseDate: today(), intervals: [3, 6, 12], note: '',
});

const CareFollowupsPage = () => {
  const { t, lang } = useLanguage();
  const [view, setView] = useState('open');
  const [keyword, setKeyword] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState(null);
  const [stats, setStats] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [busyId, setBusyId] = useState('');
  const [createDlg, setCreateDlg] = useState(null);
  const [completeDlg, setCompleteDlg] = useState(null);
  const [saving, setSaving] = useState(false);
  const [customerOptions, setCustomerOptions] = useState([]);
  const searchTimer = useRef(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [list, st] = await Promise.all([adminApi.care.list({ view, keyword: search, page, pageSize: 15 }), adminApi.care.stats()]);
      setData(list);
      setStats(st);
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [view, search, page, t]);

  useEffect(() => { load(); }, [load]);

  // Chờ người dùng gõ xong rồi mới tìm, tránh gọi API mỗi phím
  const onKeyword = (value) => {
    setKeyword(value);
    clearTimeout(searchTimer.current);
    searchTimer.current = setTimeout(() => { setPage(1); setSearch(value.trim()); }, 400);
  };
  useEffect(() => () => clearTimeout(searchTimer.current), []);

  const findCustomers = (q) => {
    if (q.trim().length < 2) { setCustomerOptions([]); return; }
    adminApi.care.customers(q).then(setCustomerOptions).catch(() => setCustomerOptions([]));
  };

  const fmtDate = (iso) => new Date(iso).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN');
  const daysLeft = (iso) => Math.ceil((new Date(iso).setHours(0, 0, 0, 0) - new Date().setHours(0, 0, 0, 0)) / 86400000);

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

  const submitCreate = async () => {
    const f = createDlg;
    if (!f.customer) return toast.error(t('engage.admin.care.needCustomer'));
    if (!f.petName.trim() || f.intervals.length === 0) return toast.error(t('engage.admin.events.invalid'));
    setSaving(true);
    try {
      await adminApi.care.create({
        customerId: f.customer.id, petName: f.petName, species: f.species, breed: f.breed, orderCode: f.orderCode,
        purchaseDate: new Date(f.purchaseDate).toISOString(), intervalMonths: f.intervals, note: f.note,
      });
      toast.success(t('engage.admin.care.created'));
      setCreateDlg(null);
      setView('open');
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setSaving(false);
    }
    return undefined;
  };

  const submitComplete = async () => {
    const repeat = Number(completeDlg.repeat);
    setSaving(true);
    try {
      await adminApi.care.complete(completeDlg.item.id, { note: completeDlg.note, repeatMonths: repeat > 0 ? repeat : null });
      toast.success(t('engage.admin.care.completed'));
      setCompleteDlg(null);
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setSaving(false);
    }
  };

  const items = data?.data || [];

  return (
    <Box sx={{ p: { xs: 1, md: 3 }, display: 'flex', flexDirection: 'column', gap: 2.5 }}>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
        <Box>
          <Typography variant="h5" sx={{ fontWeight: 800, color: PINK }}>🩺 {t('engage.admin.care.title')}</Typography>
          <Typography sx={{ color: '#777', fontSize: 14 }}>{t('engage.admin.care.subtitle')}</Typography>
        </Box>
        <Button variant="contained" onClick={() => setCreateDlg(emptyCreate())} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', '&:hover': { bgcolor: '#ff4757' } }}>
          + {t('engage.admin.care.add')}
        </Button>
      </Box>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, gap: 2 }}>
        <StatCard label={t('engage.admin.care.overdue')} value={stats?.overdue} color="#d64550" />
        <StatCard label={t('engage.admin.care.soon')} value={stats?.soon} color="#f0a020" />
        <StatCard label={t('engage.admin.care.open')} value={stats?.open} color="#3a7bd5" />
        <StatCard label={t('engage.admin.care.doneMonth')} value={stats?.doneThisMonth} color="#2e9e5b" />
      </Box>

      <Alert severity="info" sx={{ borderRadius: '12px' }}>{t('engage.admin.care.autoNote')}</Alert>

      <Box sx={{ display: 'flex', gap: 2, alignItems: 'center', flexWrap: 'wrap' }}>
        <Tabs value={view} onChange={(e, v) => { setView(v); setPage(1); }} variant="scrollable" sx={{ '& .Mui-selected': { color: PINK }, '& .MuiTabs-indicator': { bgcolor: PINK } }}>
          {VIEWS.map((v) => <Tab key={v} value={v} label={t(`engage.admin.care.views.${v}`)} sx={{ textTransform: 'none', fontWeight: 700 }} />)}
        </Tabs>
        <TextField size="small" value={keyword} onChange={(e) => onKeyword(e.target.value)} placeholder={t('engage.admin.care.searchPlaceholder')} sx={{ minWidth: 280, flex: 1 }} />
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && (
        <Paper sx={{ overflowX: 'auto', borderRadius: '16px' }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('engage.admin.care.customer')}</TableCell>
                <TableCell>{t('engage.admin.care.pet')}</TableCell>
                <TableCell>{t('engage.admin.care.task')}</TableCell>
                <TableCell>{t('engage.admin.care.due')}</TableCell>
                <TableCell>{t('engage.admin.care.status')}</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {items.length === 0 && <TableRow><TableCell colSpan={6} sx={{ textAlign: 'center', color: '#999', py: 4 }}>{t('engage.admin.care.empty')}</TableCell></TableRow>}
              {items.map((it) => {
                const open = it.status === 'PENDING' || it.status === 'REMINDED';
                const left = daysLeft(it.dueDate);
                return (
                  <TableRow key={it.id} hover>
                    <TableCell>
                      <Typography sx={{ fontWeight: 600, fontSize: 14 }}>{it.customerName}</Typography>
                      <Typography sx={{ fontSize: 12, color: '#888' }}>{it.customerPhone}{it.orderCode ? ` · #${it.orderCode}` : ''}</Typography>
                    </TableCell>
                    <TableCell>{it.petName}<Typography component="span" sx={{ fontSize: 12, color: '#888' }}> ({t(`engage.admin.care.speciesList.${it.species}`)}{it.breed ? `, ${it.breed}` : ''})</Typography></TableCell>
                    <TableCell sx={{ maxWidth: 260 }}>{it.title}{it.note && <Typography sx={{ fontSize: 12, color: '#888' }}>{it.note}</Typography>}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>
                      {fmtDate(it.dueDate)}
                      {open && left < 0 && <Chip size="small" color="error" label={`${-left}d`} sx={{ ml: 0.75 }} />}
                      {open && left >= 0 && left <= 7 && <Chip size="small" color="warning" label={`${left}d`} sx={{ ml: 0.75 }} />}
                    </TableCell>
                    <TableCell><Chip size="small" color={statusColor[it.status]} label={t(`engage.admin.care.statuses.${it.status}`)} /></TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>
                      {open && (
                        <>
                          <Button size="small" disabled={busyId === it.id} onClick={() => act(it.id, () => adminApi.care.remind(it.id), t('engage.admin.care.reminded'))} sx={{ textTransform: 'none' }}>{t('engage.admin.care.remind')}</Button>
                          <Button size="small" disabled={busyId === it.id} onClick={() => setCompleteDlg({ item: it, note: '', repeat: '' })} sx={{ textTransform: 'none', color: '#2e9e5b' }}>{t('engage.admin.care.complete')}</Button>
                          <Button size="small" disabled={busyId === it.id} onClick={() => act(it.id, () => adminApi.care.skip(it.id), t('engage.admin.care.skipped'))} sx={{ textTransform: 'none', color: '#888' }}>{t('engage.admin.care.skip')}</Button>
                        </>
                      )}
                      <Tooltip title={t('engage.common.delete')}>
                        <IconButton size="small" color="error" disabled={busyId === it.id} onClick={async () => (await confirmDialog(t('engage.common.confirmDelete'))) && act(it.id, () => adminApi.care.remove(it.id), t('engage.admin.care.deleted'))}>
                          <DeleteIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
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

      {/* Thêm lịch chăm sóc */}
      <Dialog open={Boolean(createDlg)} onClose={() => !saving && setCreateDlg(null)} fullWidth maxWidth="sm">
        <DialogTitle>{t('engage.admin.care.add')}</DialogTitle>
        {createDlg && (
          <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: '8px !important' }}>
            <Autocomplete
              options={customerOptions}
              value={createDlg.customer}
              onChange={(e, v) => setCreateDlg({ ...createDlg, customer: v })}
              onInputChange={(e, v, reason) => reason === 'input' && findCustomers(v)}
              getOptionLabel={(o) => `${o.name} · ${o.phone || o.email}`}
              isOptionEqualToValue={(a, b) => a.id === b.id}
              filterOptions={(x) => x}
              noOptionsText={t('engage.admin.care.searchCustomer')}
              renderInput={(params) => <TextField {...params} label={t('engage.admin.care.searchCustomer')} />}
            />
            <Box sx={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 2 }}>
              <TextField label={t('engage.admin.care.petName')} value={createDlg.petName} onChange={(e) => setCreateDlg({ ...createDlg, petName: e.target.value })} />
              <FormControl>
                <InputLabel>{t('engage.admin.care.species')}</InputLabel>
                <Select label={t('engage.admin.care.species')} value={createDlg.species} onChange={(e) => setCreateDlg({ ...createDlg, species: e.target.value })}>
                  {['dog', 'cat', 'other'].map((s) => <MenuItem key={s} value={s}>{t(`engage.admin.care.speciesList.${s}`)}</MenuItem>)}
                </Select>
              </FormControl>
              <TextField label={t('engage.admin.care.breed')} value={createDlg.breed} onChange={(e) => setCreateDlg({ ...createDlg, breed: e.target.value })} />
              <TextField label={t('engage.admin.care.orderCode')} value={createDlg.orderCode} onChange={(e) => setCreateDlg({ ...createDlg, orderCode: e.target.value })} />
              <TextField type="date" label={t('engage.admin.care.purchaseDate')} value={createDlg.purchaseDate} onChange={(e) => setCreateDlg({ ...createDlg, purchaseDate: e.target.value })} InputLabelProps={{ shrink: true }} inputProps={{ max: today() }} />
            </Box>
            <Box>
              <Typography sx={{ fontSize: 14, fontWeight: 600 }}>{t('engage.admin.care.intervals')}</Typography>
              <Box sx={{ display: 'flex', flexWrap: 'wrap' }}>
                {MILESTONES.map((m) => (
                  <FormControlLabel
                    key={m}
                    label={`${m}`}
                    control={(
                      <Checkbox
                        checked={createDlg.intervals.includes(m)}
                        onChange={(e) => setCreateDlg({ ...createDlg, intervals: e.target.checked ? [...createDlg.intervals, m].sort((a, b) => a - b) : createDlg.intervals.filter((x) => x !== m) })}
                        sx={{ '&.Mui-checked': { color: PINK } }}
                      />
                    )}
                  />
                ))}
              </Box>
            </Box>
            <TextField label={t('engage.admin.care.note')} value={createDlg.note} onChange={(e) => setCreateDlg({ ...createDlg, note: e.target.value })} multiline minRows={2} />
          </DialogContent>
        )}
        <DialogActions sx={{ p: 2 }}>
          <Button onClick={() => setCreateDlg(null)} disabled={saving}>{t('engage.common.cancel')}</Button>
          <Button variant="contained" onClick={submitCreate} disabled={saving} sx={{ bgcolor: PINK, '&:hover': { bgcolor: '#ff4757' } }}>{saving ? '...' : t('engage.common.save')}</Button>
        </DialogActions>
      </Dialog>

      {/* Hoàn thành chăm sóc */}
      <Dialog open={Boolean(completeDlg)} onClose={() => !saving && setCompleteDlg(null)} fullWidth maxWidth="xs">
        <DialogTitle>{t('engage.admin.care.completeTitle')}</DialogTitle>
        {completeDlg && (
          <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: '8px !important' }}>
            <Typography sx={{ fontWeight: 600 }}>{completeDlg.item.petName} · {completeDlg.item.title}</Typography>
            <TextField label={t('engage.admin.care.note')} value={completeDlg.note} onChange={(e) => setCompleteDlg({ ...completeDlg, note: e.target.value })} multiline minRows={2} />
            <TextField type="number" label={t('engage.admin.care.repeat')} value={completeDlg.repeat} onChange={(e) => setCompleteDlg({ ...completeDlg, repeat: e.target.value })} inputProps={{ min: 1, max: 60 }} />
          </DialogContent>
        )}
        <DialogActions sx={{ p: 2 }}>
          <Button onClick={() => setCompleteDlg(null)} disabled={saving}>{t('engage.common.cancel')}</Button>
          <Button variant="contained" onClick={submitComplete} disabled={saving} sx={{ bgcolor: '#2e9e5b', '&:hover': { bgcolor: '#25804a' } }}>{saving ? '...' : t('engage.admin.care.complete')}</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
};

export default CareFollowupsPage;
