import React, { useCallback, useEffect, useState } from 'react';
import {
  Alert, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, FormControl,
  FormControlLabel, IconButton, InputLabel, MenuItem, Paper, Select, Switch, Table, TableBody, TableCell,
  TableHead, TableRow, TextField, Typography, Tooltip,
} from '@mui/material';
import EditIcon from '@mui/icons-material/Edit';
import DeleteIcon from '@mui/icons-material/Delete';
import { toast } from 'react-toastify';
import { adminApi } from '../../services/engageService';
import { useLanguage } from '../../i18n/LanguageContext';
import { confirmDialog } from '../../utils/confirm';

const PINK = '#ff6b81';
const money = (v) => Number(v || 0).toLocaleString('vi-VN');

// ISO (UTC) <-> giá trị của <input type="datetime-local"> (giờ máy)
const toLocalInput = (iso) => {
  const d = new Date(iso);
  const pad = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
};
const nowPlus = (days) => toLocalInput(new Date(Date.now() + days * 86400000).toISOString());

const emptyForm = () => ({
  title: '', summary: '', content: '', type: 'SALE', audience: 'ALL',
  startDate: nowPlus(0), endDate: nowPlus(7), bannerImage: '',
  withCoupon: false, code: '', discountType: 'PERCENT', discountValue: '', minOrderAmount: '', maxDiscountAmount: '', usageLimit: '',
});

const formFromEvent = (ev) => ({
  title: ev.title, summary: ev.summary, content: ev.content || '', type: ev.type, audience: ev.audience,
  startDate: toLocalInput(ev.startDate), endDate: toLocalInput(ev.endDate), bannerImage: ev.bannerImage || '',
  withCoupon: Boolean(ev.coupon), code: ev.coupon?.code || '', discountType: ev.coupon?.discountType || 'PERCENT',
  discountValue: ev.coupon?.discountValue ?? '', minOrderAmount: ev.coupon?.minOrderAmount ?? '',
  maxDiscountAmount: ev.coupon?.maxDiscountAmount ?? '', usageLimit: ev.coupon?.usageLimit ?? '',
});

const EventsAdminPage = () => {
  const { t, lang } = useLanguage();
  const [events, setEvents] = useState([]);
  const [coupons, setCoupons] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [dialog, setDialog] = useState(null); // { id?: string, form }
  const [saving, setSaving] = useState(false);
  const [busyId, setBusyId] = useState('');

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const [e, c] = await Promise.all([adminApi.events.list(), adminApi.coupons.list()]);
      setEvents(e);
      setCoupons(c);
    } catch (err) {
      setError(err.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { load(); }, [load]);

  const fmt = (iso) => new Date(iso).toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN', { dateStyle: 'short', timeStyle: 'short' });
  const setField = (name) => (e) => setDialog((d) => ({ ...d, form: { ...d.form, [name]: e.target.value } }));

  const pickBanner = (e) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    if (!file.type.startsWith('image/') || file.size > 6 * 1024 * 1024) return toast.error(t('engage.blog.notImage'));
    const reader = new FileReader();
    reader.onload = () => setDialog((d) => ({ ...d, form: { ...d.form, bannerImage: reader.result } }));
    reader.readAsDataURL(file);
    return undefined;
  };

  const buildPayload = (f) => {
    const payload = {
      title: f.title.trim(), summary: f.summary.trim(), content: f.content, type: f.type, audience: f.audience,
      startDate: new Date(f.startDate).toISOString(), endDate: new Date(f.endDate).toISOString(),
      bannerImage: f.bannerImage || null, coupon: null,
    };
    if (f.withCoupon) {
      payload.coupon = {
        code: f.code.trim(), discountType: f.discountType, discountValue: Number(f.discountValue),
        minOrderAmount: Number(f.minOrderAmount) || 0,
        maxDiscountAmount: f.maxDiscountAmount === '' ? null : Number(f.maxDiscountAmount),
        usageLimit: f.usageLimit === '' ? null : Number(f.usageLimit),
      };
    }
    return payload;
  };

  const save = async () => {
    const f = dialog.form;
    const invalid = !f.title.trim() || !f.startDate || !f.endDate || new Date(f.endDate) <= new Date(f.startDate)
      || (f.withCoupon && (!f.code.trim() || !(Number(f.discountValue) > 0)));
    if (invalid) return toast.error(t('engage.admin.events.invalid'));
    setSaving(true);
    try {
      const payload = buildPayload(f);
      if (dialog.id) await adminApi.events.update(dialog.id, payload); else await adminApi.events.create(payload);
      toast.success(t('engage.admin.events.saved'));
      setDialog(null);
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setSaving(false);
    }
    return undefined;
  };

  const run = async (id, fn, successMessage) => {
    setBusyId(id);
    try {
      const res = await fn();
      toast.success(successMessage || res?.message || t('engage.admin.events.saved'));
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setBusyId('');
    }
  };

  const publish = async (ev) => {
    if (!await confirmDialog(t('engage.admin.events.confirmPublish'))) return;
    setBusyId(ev.id);
    try {
      // message do server tạo: đã gửi cho bao nhiêu khách, hoặc hẹn giờ gửi
      const res = await adminApi.events.publish(ev.id);
      toast.success(res.message);
      await load();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setBusyId('');
    }
  };

  const remove = async (ev) => {
    if (!await confirmDialog(t('engage.common.confirmDelete'))) return;
    await run(ev.id, () => adminApi.events.remove(ev.id), t('engage.admin.events.saved'));
  };

  const f = dialog?.form;

  return (
    <Box sx={{ p: { xs: 1, md: 3 }, display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
        <Typography variant="h5" sx={{ fontWeight: 800, color: PINK }}>🎉 {t('engage.admin.events.title')}</Typography>
        <Button variant="contained" onClick={() => setDialog({ form: emptyForm() })} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', '&:hover': { bgcolor: '#ff4757' } }}>
          + {t('engage.admin.events.create')}
        </Button>
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}

      {!loading && !error && (
        <Paper sx={{ overflowX: 'auto', borderRadius: '16px' }}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>{t('engage.admin.events.name')}</TableCell>
                <TableCell>{t('engage.admin.events.type')}</TableCell>
                <TableCell>{t('engage.admin.events.audience')}</TableCell>
                <TableCell>{t('engage.admin.events.start')} – {t('engage.admin.events.end')}</TableCell>
                <TableCell>{t('engage.admin.events.code')}</TableCell>
                <TableCell>{t('engage.admin.events.status')}</TableCell>
                <TableCell />
              </TableRow>
            </TableHead>
            <TableBody>
              {events.length === 0 && <TableRow><TableCell colSpan={7} sx={{ textAlign: 'center', color: '#999', py: 4 }}>{t('engage.admin.events.empty')}</TableCell></TableRow>}
              {events.map((ev) => (
                <TableRow key={ev.id} hover>
                  <TableCell sx={{ maxWidth: 240, fontWeight: 600 }}>{ev.title}</TableCell>
                  <TableCell>{t(`engage.events.types.${ev.type}`)}</TableCell>
                  <TableCell>{t(`engage.admin.events.audiences.${ev.audience}`)}</TableCell>
                  <TableCell sx={{ whiteSpace: 'nowrap', fontSize: 12.5 }}>{fmt(ev.startDate)}<br />{fmt(ev.endDate)}</TableCell>
                  <TableCell sx={{ fontFamily: 'monospace' }}>{ev.couponCode || '—'}</TableCell>
                  <TableCell>
                    <Chip size="small" label={ev.status === 'PUBLISHED' ? t('engage.admin.events.published') : t('engage.admin.events.draft')} color={ev.status === 'PUBLISHED' ? 'success' : 'default'} />
                    <Typography sx={{ fontSize: 11.5, color: '#888', mt: 0.5 }}>
                      {ev.notifiedAt ? t('engage.admin.events.notified', { count: ev.notifiedCount }) : t('engage.admin.events.notNotified')}
                    </Typography>
                  </TableCell>
                  <TableCell sx={{ whiteSpace: 'nowrap' }}>
                    {ev.status === 'PUBLISHED'
                      ? <Button size="small" disabled={busyId === ev.id} onClick={() => run(ev.id, () => adminApi.events.unpublish(ev.id))} sx={{ textTransform: 'none' }}>{t('engage.admin.events.unpublish')}</Button>
                      : <Button size="small" variant="contained" disabled={busyId === ev.id} onClick={() => publish(ev)} sx={{ textTransform: 'none', bgcolor: PINK, '&:hover': { bgcolor: '#ff4757' } }}>{t('engage.admin.events.publish')}</Button>}
                    <Tooltip title={t('engage.common.edit')}><IconButton size="small" onClick={() => setDialog({ id: ev.id, form: formFromEvent(ev) })}><EditIcon fontSize="small" /></IconButton></Tooltip>
                    <Tooltip title={t('engage.common.delete')}><IconButton size="small" color="error" disabled={busyId === ev.id} onClick={() => remove(ev)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </Paper>
      )}

      {!loading && !error && coupons.length > 0 && (
        <Box>
          <Typography sx={{ fontWeight: 800, mb: 1 }}>🎟️ {t('engage.admin.events.couponsTitle')}</Typography>
          <Paper sx={{ overflowX: 'auto', borderRadius: '16px' }}>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>{t('engage.admin.events.code')}</TableCell>
                  <TableCell>{t('engage.admin.events.value')}</TableCell>
                  <TableCell>{t('engage.admin.events.minOrder')}</TableCell>
                  <TableCell>{t('engage.admin.events.end')}</TableCell>
                  <TableCell>{t('engage.admin.events.used')}</TableCell>
                  <TableCell />
                </TableRow>
              </TableHead>
              <TableBody>
                {coupons.map((c) => (
                  <TableRow key={c.id} hover>
                    <TableCell sx={{ fontFamily: 'monospace', fontWeight: 700 }}>
                      {c.code} {c.personal && <Chip size="small" label={t('engage.admin.events.personal')} sx={{ ml: 0.5 }} />}
                    </TableCell>
                    <TableCell>{c.discountType === 'PERCENT' ? `${c.discountValue}%` : `${money(c.discountValue)}đ`}</TableCell>
                    <TableCell>{money(c.minOrderAmount)}đ</TableCell>
                    <TableCell sx={{ fontSize: 12.5 }}>{fmt(c.endDate)}</TableCell>
                    <TableCell>{c.usedCount}{c.usageLimit ? ` / ${c.usageLimit}` : ''}</TableCell>
                    <TableCell>
                      <Button size="small" disabled={busyId === c.id} onClick={() => run(c.id, () => adminApi.coupons.setStatus(c.id, c.status === 'active' ? 'inactive' : 'active'))} sx={{ textTransform: 'none' }}>
                        {c.status === 'active' ? t('engage.admin.events.deactivate') : t('engage.admin.events.activate')}
                      </Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>
        </Box>
      )}

      <Dialog open={Boolean(dialog)} onClose={() => !saving && setDialog(null)} fullWidth maxWidth="md">
        <DialogTitle>{dialog?.id ? t('engage.admin.events.edit') : t('engage.admin.events.create')}</DialogTitle>
        {f && (
          <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: '8px !important' }}>
            <TextField label={t('engage.admin.events.name')} value={f.title} onChange={setField('title')} required fullWidth />
            <TextField label={t('engage.admin.events.summary')} value={f.summary} onChange={setField('summary')} fullWidth inputProps={{ maxLength: 200 }} />
            <TextField label={t('engage.admin.events.content')} value={f.content} onChange={setField('content')} multiline minRows={3} fullWidth />
            <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2 }}>
              <FormControl fullWidth>
                <InputLabel>{t('engage.admin.events.type')}</InputLabel>
                <Select label={t('engage.admin.events.type')} value={f.type} onChange={setField('type')}>
                  {['SALE', 'VOUCHER', 'FESTIVAL', 'CARE'].map((k) => <MenuItem key={k} value={k}>{t(`engage.events.types.${k}`)}</MenuItem>)}
                </Select>
              </FormControl>
              <FormControl fullWidth>
                <InputLabel>{t('engage.admin.events.audience')}</InputLabel>
                {/* Đã gửi thông báo rồi thì khóa đối tượng (khách đã nhận theo đối tượng cũ) */}
                <Select label={t('engage.admin.events.audience')} value={f.audience} onChange={setField('audience')} disabled={Boolean(dialog.id && events.find((e) => e.id === dialog.id)?.notifiedAt)}>
                  {['ALL', 'DOG', 'CAT'].map((k) => <MenuItem key={k} value={k}>{t(`engage.admin.events.audiences.${k}`)}</MenuItem>)}
                </Select>
              </FormControl>
              <TextField type="datetime-local" label={t('engage.admin.events.start')} value={f.startDate} onChange={setField('startDate')} InputLabelProps={{ shrink: true }} />
              <TextField type="datetime-local" label={t('engage.admin.events.end')} value={f.endDate} onChange={setField('endDate')} InputLabelProps={{ shrink: true }} />
            </Box>

            <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, flexWrap: 'wrap' }}>
              <Button component="label" variant="outlined" sx={{ textTransform: 'none' }}>
                {t('engage.admin.events.chooseBanner')}
                <input type="file" accept="image/*" hidden onChange={pickBanner} />
              </Button>
              {f.bannerImage && <Box component="img" src={f.bannerImage} alt="" sx={{ height: 64, borderRadius: '8px' }} />}
            </Box>

            <FormControlLabel control={<Switch checked={f.withCoupon} onChange={(e) => setDialog((d) => ({ ...d, form: { ...d.form, withCoupon: e.target.checked } }))} />} label={t('engage.admin.events.attachVoucher')} />
            {f.withCoupon && (
              <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, gap: 2, p: 2, bgcolor: '#fff5f7', borderRadius: '12px' }}>
                <TextField label={t('engage.admin.events.code')} value={f.code} onChange={(e) => setDialog((d) => ({ ...d, form: { ...d.form, code: e.target.value.toUpperCase().replace(/\s/g, '') } }))} inputProps={{ maxLength: 30 }} />
                <FormControl>
                  <InputLabel>{t('engage.admin.events.discountType')}</InputLabel>
                  <Select label={t('engage.admin.events.discountType')} value={f.discountType} onChange={setField('discountType')}>
                    <MenuItem value="PERCENT">{t('engage.admin.events.percent')}</MenuItem>
                    <MenuItem value="FIXED">{t('engage.admin.events.fixed')}</MenuItem>
                  </Select>
                </FormControl>
                <TextField type="number" label={t('engage.admin.events.value')} value={f.discountValue} onChange={setField('discountValue')} inputProps={{ min: 0 }} />
                <TextField type="number" label={t('engage.admin.events.minOrder')} value={f.minOrderAmount} onChange={setField('minOrderAmount')} inputProps={{ min: 0 }} />
                {f.discountType === 'PERCENT' && <TextField type="number" label={t('engage.admin.events.maxDiscount')} value={f.maxDiscountAmount} onChange={setField('maxDiscountAmount')} inputProps={{ min: 0 }} />}
                <TextField type="number" label={t('engage.admin.events.usageLimit')} value={f.usageLimit} onChange={setField('usageLimit')} inputProps={{ min: 1 }} />
              </Box>
            )}
          </DialogContent>
        )}
        <DialogActions sx={{ p: 2 }}>
          <Button onClick={() => setDialog(null)} disabled={saving}>{t('engage.common.cancel')}</Button>
          <Button variant="contained" onClick={save} disabled={saving} sx={{ bgcolor: PINK, '&:hover': { bgcolor: '#ff4757' } }}>{saving ? '...' : t('engage.common.save')}</Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
};

export default EventsAdminPage;
