import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Alert, Autocomplete, Box, Button, Chip, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, FormControl,
  InputLabel, MenuItem, Paper, Select, Table, TableBody, TableCell, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { toast } from 'react-toastify';
import { adminApi } from '../../services/engageService';
import { useLanguage } from '../../i18n/LanguageContext';
import { confirmDialog } from '../../utils/confirm';

const PINK = '#ff6b81';
const BRACKET = /\[[^\]]*\]/;
const AUDIENCES = ['ALL', 'DOG', 'CAT', 'NEW', 'LOYAL', 'TOP', 'INACTIVE', 'NEVER_BOUGHT', 'SPECIFIC'];
const blank = () => ({ title: '', message: '', link: '', type: 'PROMOTION', audience: 'ALL', eventId: '', picked: [] });

// Gửi thông báo hàng loạt tới khách (dữ liệu thật trong MongoDB). Trước đây trang này đọc Firestore nên luôn báo lỗi tải.
const NotificationsPage = () => {
  const { t, lang } = useLanguage();
  const [form, setForm] = useState(null); // null = đóng hộp thoại
  const [count, setCount] = useState(null);
  const [sample, setSample] = useState([]);
  const [options, setOptions] = useState([]);
  const searchTimer = useRef(null);
  const [counting, setCounting] = useState(false);
  const [sending, setSending] = useState(false);
  const [history, setHistory] = useState([]);
  const [events, setEvents] = useState([]); // sự kiện đang diễn ra, để gắn vào thông báo
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const loadHistory = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      setHistory(await adminApi.notifications.history());
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => { loadHistory(); }, [loadHistory]);

  useEffect(() => {
    // Phần phụ: lỗi thì chỉ không có danh sách sự kiện để gắn, không chặn việc gửi thông báo
    adminApi.events.list()
      .then((list) => setEvents(list.filter((e) => e.status === 'PUBLISHED' && new Date(e.endDate) >= new Date())))
      .catch(() => setEvents([]));
  }, []);

  // Đếm số khách sẽ nhận mỗi khi đổi đối tượng, bỏ qua kết quả của lần chọn cũ
  const audience = form?.audience;
  useEffect(() => {
    if (!audience || audience === 'SPECIFIC') return undefined; // nhóm chọn tay: đếm theo số người đã chọn
    let cancelled = false;
    setCounting(true);
    setCount(null);
    setSample([]);
    adminApi.notifications.audienceCount(audience)
      .then((d) => { if (!cancelled) { setCount(d.count); setSample(d.sample || []); } })
      .catch(() => !cancelled && toast.error(t('engage.admin.notify.countFailed')))
      .finally(() => !cancelled && setCounting(false));
    return () => { cancelled = true; };
  }, [audience, t]);

  const templates = t('engage.admin.notify.templates');
  const specific = form?.audience === 'SPECIFIC';
  const recipientCount = specific ? form.picked.length : count;

  // Tìm khách: để trống thì liệt kê sẵn khách mới nhất, gõ thì chờ gõ xong rồi mới tìm
  const [searching, setSearching] = useState(false);
  const searchCustomers = (text, immediate = false) => {
    clearTimeout(searchTimer.current);
    const run = () => {
      setSearching(true);
      adminApi.customers.list({ keyword: text.trim() || undefined, pageSize: 20 })
        .then((d) => setOptions(d.items))
        .catch(() => { setOptions([]); toast.error(t('engage.common.loadError')); })
        .finally(() => setSearching(false));
    };
    if (immediate) run(); else searchTimer.current = setTimeout(run, 350);
  };
  useEffect(() => () => clearTimeout(searchTimer.current), []);
  useEffect(() => { if (specific) searchCustomers('', true); /* eslint-disable-next-line react-hooks/exhaustive-deps */ }, [specific]);
  const set = (name) => (e) => setForm((f) => ({ ...f, [name]: e.target.value }));

  // Gắn sự kiện: khách bấm thông báo sẽ vào đúng trang sự kiện đó (không chỉ danh sách chung)
  const attachEvent = (id) => {
    const ev = events.find((x) => x.id === id);
    setForm((f) => (ev
      ? { ...f, eventId: id, link: `/events/${ev.id}`, type: 'PROMOTION', title: `🎉 ${ev.title}`, message: (ev.summary || ev.title) + (ev.couponCode ? ` ${t('engage.admin.notify.codeLabel')}: ${ev.couponCode}.` : '') }
      : { ...f, eventId: '' }));
  };

  const send = async () => {
    const title = form.title.trim();
    const message = form.message.trim();
    if (!title || !message) return toast.error(t('engage.admin.notify.invalid'));
    if (BRACKET.test(title) || BRACKET.test(message)) return toast.warning(t('engage.admin.notify.fillBrackets'));
    if (!count) return toast.error(t('engage.admin.notify.countFailed'));
    if (!await confirmDialog(t('engage.admin.notify.confirm', { title, count }))) return undefined;

    setSending(true);
    try {
      const { eventId, picked, ...payload } = form; // eventId, picked chỉ để chọn trên giao diện
      const res = await adminApi.notifications.send({ ...payload, title, message, link: form.link.trim() || null, userIds: specific ? picked.map((c) => c.id) : undefined });
      toast.success(res.message);
      setForm(null);
      loadHistory();
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setSending(false);
    }
    return undefined;
  };

  const fmt = (iso) => new Date(iso).toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN', { dateStyle: 'short', timeStyle: 'short' });

  return (
    <Box sx={{ p: { xs: 1, md: 3 }, display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color: PINK }}>🔔 {t('engage.admin.notify.title')}</Typography>

      <Box>
        <Typography sx={{ fontWeight: 800 }}>{t('engage.admin.notify.quick')}</Typography>
        <Typography sx={{ fontSize: 13, color: '#777', mb: 1.5 }}>{t('engage.admin.notify.quickHint')}</Typography>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, gap: 1.5 }}>
          {templates.map((tpl) => (
            <Box
              key={tpl.key} component="button" type="button"
              onClick={() => setForm({ title: tpl.title, message: tpl.message, link: tpl.link, type: tpl.type, audience: 'ALL', eventId: '', picked: [] })}
              sx={{
                textAlign: 'left', cursor: 'pointer', fontFamily: 'inherit', bgcolor: '#fff', border: '1px solid #ffd3da', borderRadius: '14px', p: 1.75,
                transition: '0.15s', '&:hover': { borderColor: PINK, boxShadow: '0 6px 16px rgba(255,107,129,0.18)', transform: 'translateY(-2px)' },
              }}
            >
              <Box sx={{ fontSize: 26 }}>{tpl.icon}</Box>
              <Typography sx={{ fontWeight: 700, fontSize: 14, mt: 0.5 }}>{tpl.label}</Typography>
              <Typography sx={{ fontSize: 11.5, color: '#999' }}>{t(`engage.admin.notify.types.${tpl.type}`)}</Typography>
            </Box>
          ))}
          <Box
            component="button" type="button" onClick={() => setForm(blank())}
            sx={{ cursor: 'pointer', fontFamily: 'inherit', bgcolor: '#fff5f7', border: '1.5px dashed #ff9aa9', borderRadius: '14px', p: 1.75, color: PINK, fontWeight: 800 }}
          >
            ✏️ {t('engage.admin.notify.custom')}
          </Box>
        </Box>
      </Box>

      <Box>
        <Typography sx={{ fontWeight: 800, mb: 1 }}>{t('engage.admin.notify.history')}</Typography>
        {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 3 }}><CircularProgress sx={{ color: PINK }} /></Box>}
        {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={loadHistory}>{t('engage.common.retry')}</Button>}>{error}</Alert>}
        {!loading && !error && (
          <Paper sx={{ overflowX: 'auto', borderRadius: '16px' }}>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>{t('engage.admin.notify.titleLabel')}</TableCell>
                  <TableCell>{t('engage.admin.notify.type')}</TableCell>
                  <TableCell>{t('engage.admin.notify.audience')}</TableCell>
                  <TableCell>{t('engage.admin.notify.recipientsCol')}</TableCell>
                  <TableCell>{t('engage.admin.notify.sentAt')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {history.length === 0 && <TableRow><TableCell colSpan={5} sx={{ textAlign: 'center', color: '#999', py: 3 }}>{t('engage.admin.notify.noHistory')}</TableCell></TableRow>}
                {history.map((h) => (
                  <TableRow key={h.id} hover>
                    <TableCell sx={{ maxWidth: 360 }}>
                      <Typography sx={{ fontWeight: 600, fontSize: 14 }}>{h.title}</Typography>
                      <Typography sx={{ fontSize: 12.5, color: '#888' }}>{h.message}</Typography>
                    </TableCell>
                    <TableCell><Chip size="small" label={t(`engage.admin.notify.types.${h.type}`)} /></TableCell>
                    <TableCell>{t(`engage.admin.notify.audiences.${h.audience}`)}</TableCell>
                    <TableCell>{h.sentCount}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap', fontSize: 12.5 }}>{fmt(h.sentAt)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </Paper>
        )}
      </Box>

      <Dialog open={Boolean(form)} onClose={() => !sending && setForm(null)} fullWidth maxWidth="sm">
        <DialogTitle>{t('engage.admin.notify.title')}</DialogTitle>
        {form && (
          <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: '8px !important' }}>
            {events.length > 0 && (
              <FormControl>
                <InputLabel shrink>{t('engage.admin.notify.attachEvent')}</InputLabel>
                <Select label={t('engage.admin.notify.attachEvent')} value={form.eventId || ''} displayEmpty notched onChange={(e) => attachEvent(e.target.value)}>
                  <MenuItem value=""><em>{t('engage.admin.notify.noEvent')}</em></MenuItem>
                  {events.map((ev) => <MenuItem key={ev.id} value={ev.id}>{ev.title}</MenuItem>)}
                </Select>
              </FormControl>
            )}
            <TextField label={t('engage.admin.notify.titleLabel')} value={form.title} onChange={set('title')} inputProps={{ maxLength: 100 }} fullWidth />
            <TextField label={t('engage.admin.notify.messageLabel')} value={form.message} onChange={set('message')} inputProps={{ maxLength: 300 }} multiline minRows={3} fullWidth helperText={`${form.message.length}/300`} />
            <TextField label={t('engage.admin.notify.linkLabel')} value={form.link} onChange={set('link')} helperText={t('engage.admin.notify.linkHelp')} fullWidth />
            <Box sx={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 2 }}>
              <FormControl>
                <InputLabel>{t('engage.admin.notify.type')}</InputLabel>
                <Select label={t('engage.admin.notify.type')} value={form.type} onChange={set('type')}>
                  {['PROMOTION', 'SYSTEM', 'PET_CARE', 'ORDER_STATUS'].map((k) => <MenuItem key={k} value={k}>{t(`engage.admin.notify.types.${k}`)}</MenuItem>)}
                </Select>
              </FormControl>
              <FormControl>
                <InputLabel>{t('engage.admin.notify.audience')}</InputLabel>
                <Select label={t('engage.admin.notify.audience')} value={form.audience} onChange={set('audience')}>
                  {AUDIENCES.map((k) => <MenuItem key={k} value={k}>{t(`engage.admin.notify.audiences.${k}`)}</MenuItem>)}
                </Select>
              </FormControl>
            </Box>
            {specific && (
              <Autocomplete
                multiple options={options} value={form.picked}
                onChange={(e, v) => setForm((f) => ({ ...f, picked: v }))}
                loading={searching}
                onInputChange={(e, v, reason) => { if (reason === 'input') searchCustomers(v); else if (reason === 'clear') searchCustomers('', true); }}
                getOptionLabel={(o) => `${o.name} · ${o.email}`}
                isOptionEqualToValue={(a, b) => a.id === b.id}
                filterOptions={(x) => x}
                noOptionsText={t('engage.admin.notify.noCustomerFound')}
                loadingText={t('engage.common.loading')}
                renderInput={(params) => <TextField {...params} label={t('engage.admin.notify.pickCustomers')} />}
              />
            )}
            <Box>
              <Typography sx={{ fontSize: 13.5, color: !specific && (counting || count === null) ? '#999' : recipientCount ? '#2e9e5b' : '#d64550', fontWeight: 600 }}>
                {specific
                  ? t('engage.admin.notify.pickedCount', { count: form.picked.length })
                  : counting || count === null ? '...' : count === 0 ? t('engage.admin.notify.noneInGroup') : t('engage.admin.notify.recipients', { count })}
              </Typography>
              {!specific && sample.length > 0 && (
                <Typography sx={{ fontSize: 12.5, color: '#888' }}>
                  {t('engage.admin.notify.includes', { names: sample.join(', ') + (count > sample.length ? '…' : '') })}
                </Typography>
              )}
            </Box>
          </DialogContent>
        )}
        <DialogActions sx={{ p: 2 }}>
          <Button onClick={() => setForm(null)} disabled={sending}>{t('engage.common.cancel')}</Button>
          <Button variant="contained" onClick={send} disabled={sending || (!specific && counting)} sx={{ bgcolor: PINK, '&:hover': { bgcolor: '#ff4757' } }}>
            {sending ? t('engage.admin.notify.sending') : t('engage.admin.notify.send')}
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
};

export default NotificationsPage;
