import React from 'react';
import { Box, MenuItem, TextField, Typography } from '@mui/material';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutline';
import MonitorHeartOutlinedIcon from '@mui/icons-material/MonitorHeartOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import { usePetCare } from '../store/PetCareContext';
import { petCareApi, usePetCareQuery } from '../api/petCareApi';
import { useLanguage } from '../../../i18n/LanguageContext';
import { Card, DataState, PageHeader, Pill, StatCard } from '../components/common';
import { pc, fieldSx } from '../petCareStyles';

const COLUMNS = [
  { state: 'pending', tone: 'amber' },
  { state: 'processing', tone: 'blue' },
  { state: 'done', tone: 'green' },
];

const VetCasesPage = () => {
  const { t, pick, lang } = useLanguage();
  const { notify } = usePetCare();
  const { data, loading, error, reload, setData } = usePetCareQuery('get_cases');
  const cases = data || [];
  const count = (state) => cases.filter((c) => c.state === state).length;
  const caseTitle = (c) => `${c.petName} · ${t(`petCare.species.${c.species}`)}`;

  const changeState = async (vetCase, state) => {
    try {
      await petCareApi('update_case', { id: vetCase.id, state });
      setData((list) => list.map((c) => (c.id === vetCase.id ? { ...c, state } : c)));
      notify(t('petCare.vet.updated', { title: caseTitle(vetCase) }));
    } catch (err) {
      console.error('petcare.ctr/update_case', err);
      const known = ['case_cancelled', 'not_yet'].includes(err.code);
      notify(t(known ? `petCare.data.errors.${err.code}` : 'petCare.data.saveFailed'), 'error');
      if (err.code === 'case_cancelled') reload();
    }
  };

  const caseTime = (iso) => new Date(iso).toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN', {
    day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit',
  });

  return (
    <Box>
      <PageHeader
        crumb={t('petCare.vet.crumb')}
        eyebrow={t('petCare.vet.eyebrow')}
        title={t('petCare.vet.title')}
      />

      <DataState loading={loading} error={error} onRetry={reload}>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' }, gap: 2, mb: 3 }}>
        <StatCard icon={<ChatBubbleOutlineIcon />} value={count('pending')} label={t('petCare.vet.stats.pending')} bg={pc.primarySoft} color={pc.primary} />
        <StatCard icon={<MonitorHeartOutlinedIcon />} value={count('processing')} label={t('petCare.vet.stats.processing')} bg={pc.blueSoft} color={pc.blue} />
        <StatCard icon={<CheckCircleOutlineIcon />} value={count('done')} label={t('petCare.vet.stats.done')} bg={pc.greenSoft} color={pc.green} />
      </Box>

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
        {COLUMNS.map((col) => (
          <Card key={col.state} sx={{ p: 2, minHeight: { md: 300 } }}>
            <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', mb: 2 }}>
              <Typography sx={{ fontWeight: 800, color: pc.ink }}>{t(`petCare.vet.columns.${col.state}`)}</Typography>
              <Pill tone={col.tone}>{count(col.state)}</Pill>
            </Box>
            <Box sx={{ display: 'grid', gap: 1.5 }}>
              {cases.filter((c) => c.state === col.state).map((c) => (
                <Box key={c.id} sx={{ p: 2, borderRadius: '14px', border: `1px solid ${pc.border}`, bgcolor: '#fff' }}>
                  <Typography sx={{ fontWeight: 800, color: pc.ink, fontSize: 14 }}>{caseTitle(c)}</Typography>
                  <Typography sx={{ fontSize: 12, color: pc.muted, mt: 0.5 }}>{pick(c.description)}</Typography>
                  {c.owner ? (
                    <Box sx={{ mt: 1, p: 1, borderRadius: '10px', bgcolor: pc.primarySoft, fontSize: 12, color: pc.ink, display: 'grid', gap: 0.25 }}>
                      <Box component="span"><b>{t('petCare.vet.owner')}:</b> {c.owner.name}{c.owner.username && c.owner.username !== c.owner.name ? ` (@${c.owner.username})` : ''}</Box>
                      {c.owner.phone && <Box component="a" href={`tel:${c.owner.phone}`} sx={{ color: pc.primary, textDecoration: 'none' }}>📞 {c.owner.phone}</Box>}
                      {c.owner.email && <Box component="a" href={`mailto:${c.owner.email}`} sx={{ color: pc.primary, textDecoration: 'none', wordBreak: 'break-all' }}>✉️ {c.owner.email}</Box>}
                    </Box>
                  ) : !c.appointmentId && (
                    <Typography sx={{ fontSize: 11, color: pc.faint, mt: 0.75, fontStyle: 'italic' }}>{t('petCare.vet.noOwner')}</Typography>
                  )}
                  <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, mt: 1.5 }}>
                    <Typography sx={{ fontSize: 11, color: pc.faint }}>{caseTime(c.createdAt)}</Typography>
                    <TextField
                      select size="small" value={c.state}
                      onChange={(e) => changeState(c, e.target.value)}
                      sx={{ ...fieldSx, '& .MuiSelect-select': { fontSize: 12, py: 0.75 } }}
                    >
                      {COLUMNS.map((o) => <MenuItem key={o.state} value={o.state} sx={{ fontSize: 13 }}>{t(`petCare.vet.options.${o.state}`)}</MenuItem>)}
                    </TextField>
                  </Box>
                </Box>
              ))}
              {!count(col.state) && (
                <Typography sx={{ fontSize: 12, color: pc.faint, textAlign: 'center', py: 4 }}>{t('petCare.vet.empty')}</Typography>
              )}
            </Box>
          </Card>
        ))}
      </Box>

      </DataState>
    </Box>
  );
};

export default VetCasesPage;
