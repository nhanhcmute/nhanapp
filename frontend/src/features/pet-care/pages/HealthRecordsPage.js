import React, { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Box, Button, MenuItem, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { Bar } from 'react-chartjs-2';
import { Chart as ChartJS, BarElement, CategoryScale, LinearScale, Tooltip } from 'chart.js';
import AddIcon from '@mui/icons-material/Add';
import ShieldOutlinedIcon from '@mui/icons-material/ShieldOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import CalendarMonthOutlinedIcon from '@mui/icons-material/CalendarMonthOutlined';
import { usePetCare } from '../store/PetCareContext';
import { useLanguage } from '../../../i18n/LanguageContext';
import { SPECIES, todayIso } from '../data/constants';
import { Card, EmptyText, Notice, PageHeader, Pill, StatCard } from '../components/common';
import { CareItemDialog, HealthNoteDialog } from '../components/dialogs';
import { pc, fieldSx, primaryBtnSx, outlineBtnSx } from '../petCareStyles';

ChartJS.register(BarElement, CategoryScale, LinearScale, Tooltip);

const TABS = ['vaccines', 'weights', 'visits'];

const headCellSx = { color: pc.faint, fontSize: 12, fontWeight: 700, borderColor: pc.border, whiteSpace: 'nowrap', bgcolor: '#fffafb' };
const cellSx = { fontSize: 13, color: pc.ink, borderColor: pc.border, py: 2 };

const HealthRecordsPage = () => {
  const { t, pick, lang, formatDate } = useLanguage();
  const { pets, vaccines, weights, visits, reminders, addVisit, addCareItem, completeCareItem, notify, requireLogin } = usePetCare();
  const [tab, setTab] = useState('vaccines');
  const [params, setParams] = useSearchParams();
  const [dialog, setDialog] = useState(null); // 'care' | 'note'
  const [busyId, setBusyId] = useState('');

  // Bé đang xem lấy từ ?pet=..., rỗng = tất cả
  const petId = pets.some((p) => p.id === params.get('pet')) ? params.get('pet') : '';
  const setPetId = (id) => setParams(id ? { pet: id } : {}, { replace: true });
  const ofPet = (list) => (petId ? list.filter((x) => x.petId === petId) : list);
  const careItems = ofPet(vaccines);
  const petVisits = ofPet(visits);
  // Biểu đồ luôn là của 1 bé
  const chartPetId = petId || pets[0]?.id || '';
  const today = todayIso();

  const openDialog = (name) => {
    if (!requireLogin()) return;
    if (!pets.length) notify(t('petCare.booking.errors.pet'), 'warning');
    else setDialog(name);
  };

  const markDone = async (id) => {
    setBusyId(id);
    if (await completeCareItem(id)) notify(t('petCare.health.markedDone'));
    setBusyId('');
  };

  const petById = useMemo(() => Object.fromEntries(pets.map((p) => [p.id, p])), [pets]);
  const petLabel = (id) => {
    const p = petById[id];
    return p ? `${SPECIES[p.species]?.emoji || ''} ${p.name}` : t('petCare.unknown');
  };

  const chartPoints = weights.filter((w) => w.petId === chartPetId);
  const manyYears = new Set(chartPoints.map((w) => w.year)).size > 1;

  // Tiếng Việt: T6, T7...; tiếng Anh: Jun, Jul... Thêm năm khi dữ liệu trải qua nhiều năm
  const monthLabel = ({ month, year }) => {
    const label = lang === 'vi' ? `T${month}` : new Date(year, month - 1, 1).toLocaleDateString('en-US', { month: 'short' });
    return manyYears ? `${label}/${String(year).slice(2)}` : label;
  };

  const chartData = {
    labels: chartPoints.map(monthLabel),
    datasets: [{
      label: t('petCare.health.chartLabel'),
      data: chartPoints.map((w) => w.kg),
      backgroundColor: chartPoints.map((_, i) => (i === chartPoints.length - 1 ? pc.primary : '#ffc2cd')),
      borderRadius: 10,
      maxBarThickness: 48,
    }],
  };

  return (
    <Box>
      <PageHeader
        crumb={t('petCare.health.crumb')}
        eyebrow={t('petCare.health.eyebrow')}
        title={t('petCare.health.title')}
        subtitle={t('petCare.health.subtitle')}
        action={
          <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.5 }}>
            <Button startIcon={<AddIcon />} sx={primaryBtnSx} onClick={() => openDialog('care')}>{t('petCare.health.addCare')}</Button>
            <Button startIcon={<AddIcon />} sx={outlineBtnSx} onClick={() => openDialog('note')}>{t('petCare.health.addNote')}</Button>
          </Box>
        }
      />

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' }, gap: 2, mb: 3 }}>
        <StatCard icon={<ShieldOutlinedIcon />} value={careItems.filter((v) => v.status === 'done').length} label={t('petCare.health.stats.vaccines')} bg={pc.primarySoft} color={pc.primary} />
        <StatCard icon={<CheckCircleOutlineIcon />} value={petId ? 1 : pets.length} label={t('petCare.health.stats.pets')} bg={pc.greenSoft} color={pc.green} />
        <StatCard icon={<CalendarMonthOutlinedIcon />} value={ofPet(reminders).length} label={t('petCare.health.stats.reminders')} bg={pc.blueSoft} color={pc.blue} />
      </Box>

      <Box sx={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 2, mb: 2 }}>
        <Box role="tablist" sx={{ display: 'flex', gap: 1, overflowX: 'auto', maxWidth: '100%' }}>
          {TABS.map((key) => (
            <Box
              key={key} component="button" role="tab" aria-selected={tab === key} onClick={() => setTab(key)}
              sx={{
                border: `1px solid ${tab === key ? pc.primaryBorder : 'transparent'}`, bgcolor: tab === key ? pc.primarySoft : 'transparent', fontFamily: 'inherit',
                color: tab === key ? pc.primary : pc.muted, borderRadius: '12px', px: 2, py: 1.1, fontSize: 14, fontWeight: 700, cursor: 'pointer', whiteSpace: 'nowrap',
              }}
            >
              {t(`petCare.health.tabs.${key}`)}
            </Box>
          ))}
        </Box>
        <TextField
          select size="small" label={t('petCare.health.cols.pet')} value={petId || 'all'}
          onChange={(e) => setPetId(e.target.value === 'all' ? '' : e.target.value)} sx={{ ...fieldSx, minWidth: 180 }}
        >
          <MenuItem value="all">{t('petCare.health.allPets')}</MenuItem>
          {pets.map((p) => <MenuItem key={p.id} value={p.id}>{p.name}</MenuItem>)}
        </TextField>
      </Box>

      <Card sx={{ overflow: 'hidden' }}>
        {tab === 'vaccines' && (
          <TableContainer>
            <Table sx={{ minWidth: 600 }}>
              <TableHead>
                <TableRow>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.pet')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.vaccine')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.date')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.status')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {careItems.map((v) => (
                  <TableRow key={v.id}>
                    <TableCell sx={{ ...cellSx, fontWeight: 700 }}>{petLabel(v.petId)}</TableCell>
                    <TableCell sx={cellSx}>{pick(v.name)}</TableCell>
                    <TableCell sx={cellSx}>{formatDate(v.date)}</TableCell>
                    <TableCell sx={cellSx}>
                      {v.status !== 'upcoming' && <Pill tone="green">{t('petCare.health.done')}</Pill>}
                      {v.status === 'upcoming' && (
                        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, flexWrap: 'wrap' }}>
                          {v.date < today
                            ? <Pill tone="red">{t('petCare.health.overdue')}</Pill>
                            : <Pill tone="amber">{t('petCare.health.upcoming')}</Pill>}
                          <Button size="small" disabled={busyId === v.id} sx={{ ...outlineBtnSx, py: 0.25, px: 1.25, fontSize: 12 }} onClick={() => markDone(v.id)}>
                            {t('petCare.health.markDone')}
                          </Button>
                        </Box>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
        {tab === 'vaccines' && !careItems.length && <EmptyText>{t('petCare.data.noVaccines')}</EmptyText>}

        {tab === 'weights' && (
          <Box sx={{ p: { xs: 2, md: 3 } }}>
            <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', gap: 2, mb: 2 }}>
              <Box>
                <Typography sx={{ fontWeight: 800, color: pc.ink }}>{t('petCare.health.chartTitle', { name: petById[chartPetId]?.name || '' })}</Typography>
                <Typography sx={{ fontSize: 12, color: pc.faint }}>{t('petCare.health.chartSubtitle')}</Typography>
              </Box>
            </Box>
            {chartPoints.length ? (
              <Box sx={{ height: 280 }}>
                <Bar
                  data={chartData}
                  options={{
                    maintainAspectRatio: false,
                    plugins: { legend: { display: false } },
                    scales: {
                      x: { grid: { display: false }, ticks: { color: pc.faint } },
                      y: { beginAtZero: true, grid: { color: '#f6eef1' }, ticks: { color: pc.faint } },
                    },
                  }}
                />
              </Box>
            ) : (
              <Typography sx={{ color: pc.muted, fontSize: 14, py: 6, textAlign: 'center' }}>{t('petCare.health.chartEmpty')}</Typography>
            )}
          </Box>
        )}

        {tab === 'visits' && (
          <TableContainer>
            <Table sx={{ minWidth: 600 }}>
              <TableHead>
                <TableRow>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.visitDate')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.pet')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.type')}</TableCell>
                  <TableCell sx={headCellSx}>{t('petCare.health.cols.detail')}</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {petVisits.map((v) => (
                  <TableRow key={v.id}>
                    <TableCell sx={{ ...cellSx, whiteSpace: 'nowrap' }}>{formatDate(v.date)}</TableCell>
                    <TableCell sx={{ ...cellSx, fontWeight: 700 }}>{petLabel(v.petId)}</TableCell>
                    <TableCell sx={cellSx}>{pick(v.type)}</TableCell>
                    <TableCell sx={{ ...cellSx, color: pc.muted }}>{pick(v.detail)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
        {tab === 'visits' && !petVisits.length && <EmptyText>{t('petCare.data.noVisits')}</EmptyText>}
      </Card>

      <Notice sx={{ mt: 2.5 }}>{t('petCare.health.notice')}</Notice>

      <CareItemDialog
        open={dialog === 'care'}
        pets={pets}
        defaultPetId={petId}
        onClose={() => setDialog(null)}
        onSave={async (item) => {
          if (!(await addCareItem(item))) return;
          setDialog(null);
          setTab('vaccines');
          notify(t('petCare.health.careAdded'));
        }}
      />
      <HealthNoteDialog
        open={dialog === 'note'}
        pets={pets}
        defaultPetId={petId}
        onClose={() => setDialog(null)}
        onSave={async (visit) => {
          if (!(await addVisit(visit))) return;
          setDialog(null);
          setTab('visits');
          notify(t('petCare.health.noteAdded'));
        }}
      />
    </Box>
  );
};

export default HealthRecordsPage;
