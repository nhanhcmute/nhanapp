import React, { useState } from 'react';
import { Box, Button, Typography } from '@mui/material';
import { usePetCare } from '../store/PetCareContext';
import { useLanguage } from '../../../i18n/LanguageContext';
import { hasPassed } from '../data/constants';
import { APPOINTMENT_TONE } from '../utils/format';
import { Card, EmptyText, Pill, SectionHeading } from './common';
import { pc, outlineBtnSx } from '../petCareStyles';
import { confirmDialog } from '../../../utils/confirm';

export const MyAppointments = ({ doctors, onChanged }) => {
  const { t, pick, formatDate } = useLanguage();
  const { pets, appointments, cancelAppointment, notify } = usePetCare();
  const [busyId, setBusyId] = useState('');

  const cancel = async (a) => {
    if (!await confirmDialog(t('petCare.booking.mine.confirmCancel', { time: a.time, date: formatDate(a.date) }))) return;
    setBusyId(a.id);
    if (await cancelAppointment(a.id)) {
      notify(t('petCare.booking.mine.cancelled'));
      onChanged();
    }
    setBusyId('');
  };

  return (
    <Box sx={{ mt: 4 }}>
      <SectionHeading title={t('petCare.booking.mine.title')} />
      <Card sx={{ p: { xs: 1, sm: 1.5 } }}>
        {!appointments.length && <EmptyText>{t('petCare.booking.mine.empty')}</EmptyText>}
        {appointments.map((a) => {
          const active = a.status === 'pending' || a.status === 'confirmed';
          const expired = active && hasPassed(a.date, a.time);
          const status = expired ? 'expired' : a.status;
          const doctor = doctors.find((d) => d.id === a.doctorId);
          return (
            <Box key={a.id} sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 2, p: 1.5 }}>
              <Box sx={{ flex: 1, minWidth: 220 }}>
                <Typography sx={{ fontWeight: 800, color: pc.ink, fontSize: 14 }}>
                  {formatDate(a.date)} · {a.time} · {pets.find((p) => p.id === a.petId)?.name || t('petCare.unknown')}
                </Typography>
                <Typography sx={{ color: pc.muted, fontSize: 12, mt: 0.25, overflowWrap: 'anywhere' }}>
                  {doctor ? `${pick(doctor.name)} · ` : ''}{a.reason}
                </Typography>
              </Box>
              <Pill tone={APPOINTMENT_TONE[status]}>{t(`petCare.booking.mine.status.${status}`)}</Pill>
              {active && !expired && (
                <Button size="small" disabled={busyId === a.id} sx={{ ...outlineBtnSx, py: 0.5 }} onClick={() => cancel(a)}>
                  {t('petCare.booking.mine.cancel')}
                </Button>
              )}
            </Box>
          );
        })}
      </Card>
    </Box>
  );
};
