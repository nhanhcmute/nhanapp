import React, { useEffect, useState } from 'react';
import {
  Box, Button, Dialog, DialogContent, IconButton, MenuItem, TextField, Typography,
} from '@mui/material';
import CloseIcon from '@mui/icons-material/Close';
import { SPECIES, todayIso } from '../data/constants';
import { useLanguage } from '../../../i18n/LanguageContext';
import { breedInput } from '../utils/format';
import { pc, fieldSx, primaryBtnSx, outlineBtnSx } from '../petCareStyles';

const PetCareDialog = ({ open, onClose, title, children }) => {
  const { t } = useLanguage();
  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm" PaperProps={{ sx: { borderRadius: '22px', m: 2, width: 'calc(100% - 32px)' } }}>
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', px: 3, pt: 2.5 }}>
        <Typography sx={{ fontSize: 19, fontWeight: 800, color: pc.ink }}>{title}</Typography>
        <IconButton onClick={onClose} aria-label={t('common.close')} size="small"><CloseIcon /></IconButton>
      </Box>
      <DialogContent sx={{ px: 3, pb: 3 }}>{children}</DialogContent>
    </Dialog>
  );
};

const DialogActions = ({ onClose, submitLabel, saving }) => {
  const { t } = useLanguage();
  return (
    <Box sx={{ display: 'flex', justifyContent: 'flex-end', gap: 1.5, mt: 1 }}>
      <Button onClick={onClose} sx={outlineBtnSx}>{t('common.cancel')}</Button>
      <Button type="submit" disabled={saving} sx={primaryBtnSx}>{submitLabel}</Button>
    </Box>
  );
};

const emptyPet = { name: '', species: 'dog', breed: '', sex: 'male', birthDate: '', weight: '' };

export const PetFormDialog = ({ open, onClose, onSave, pet }) => {
  const { t, pick } = useLanguage();
  const [form, setForm] = useState(emptyPet);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) {
      setForm(pet
        ? { ...pet, breed: breedInput(pet, pick), birthDate: pet.birthDate || '', weight: pet.weight ? String(pet.weight) : '' }
        : emptyPet);
    }
  }, [open, pet, pick]);

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));

  // onSave trả về Promise; khóa nút gửi trong lúc chờ để không tạo trùng hồ sơ
  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!form.name.trim() || saving) return;
    setSaving(true);
    try {
      await onSave({
        ...form,
        name: form.name.trim(),
        breed: form.breed.trim(),
        weight: parseFloat(form.weight) || 0,
      });
    } finally {
      setSaving(false);
    }
  };

  return (
    <PetCareDialog open={open} onClose={onClose} title={t(pet ? 'petCare.pets.form.editTitle' : 'petCare.pets.form.addTitle')}>
      <Box component="form" onSubmit={handleSubmit} sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, gap: 2, pt: 1 }}>
        <TextField label={t('petCare.pets.form.name')} inputProps={{ maxLength: 60 }} required value={form.name} onChange={set('name')} sx={{ ...fieldSx, gridColumn: { sm: '1 / -1' } }} />
        <TextField select label={t('petCare.pets.form.species')} value={form.species} onChange={set('species')} sx={fieldSx}>
          {Object.entries(SPECIES).map(([key, s]) => <MenuItem key={key} value={key}>{s.emoji} {t(`petCare.species.${key}`)}</MenuItem>)}
        </TextField>
        <TextField label={t('petCare.pets.form.breed')} inputProps={{ maxLength: 80 }} value={form.breed} onChange={set('breed')} sx={fieldSx} />
        <TextField select label={t('petCare.pets.form.sex')} value={form.sex} onChange={set('sex')} sx={fieldSx}>
          <MenuItem value="male">{t('petCare.sex.male')}</MenuItem>
          <MenuItem value="female">{t('petCare.sex.female')}</MenuItem>
        </TextField>
        <TextField
          label={t('petCare.pets.form.birthDate')} type="date" value={form.birthDate} onChange={set('birthDate')}
          InputLabelProps={{ shrink: true }} inputProps={{ max: todayIso() }} helperText={t('petCare.pets.form.birthDateHint')} sx={fieldSx}
        />
        <TextField
          label={t('petCare.pets.form.weight')} type="number" inputProps={{ min: 0, max: 200, step: 0.1 }}
          value={form.weight} onChange={set('weight')} sx={fieldSx}
        />
        <Box sx={{ gridColumn: '1 / -1' }}>
          <DialogActions onClose={onClose} saving={saving} submitLabel={t(pet ? 'petCare.pets.form.submitEdit' : 'petCare.pets.form.submitAdd')} />
        </Box>
      </Box>
    </PetCareDialog>
  );
};

export const HealthNoteDialog = ({ open, onClose, onSave, pets, defaultPetId }) => {
  const { t } = useLanguage();
  const today = todayIso();
  const [form, setForm] = useState({ petId: '', date: today, detail: '' });
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) setForm({ petId: defaultPetId || pets[0]?.id || '', date: today, detail: '' });
  }, [open, pets, defaultPetId, today]);

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!form.petId || !form.date || !form.detail.trim() || saving) return;
    setSaving(true);
    try {
      await onSave({ ...form, detail: form.detail.trim() });
    } finally {
      setSaving(false);
    }
  };

  return (
    <PetCareDialog open={open} onClose={onClose} title={t('petCare.health.noteForm.title')}>
      <Box component="form" onSubmit={handleSubmit} sx={{ display: 'grid', gap: 2, pt: 1 }}>
        <TextField select label={t('petCare.health.noteForm.pet')} value={form.petId} onChange={set('petId')} sx={fieldSx}>
          {pets.map((p) => <MenuItem key={p.id} value={p.id}>{p.name}</MenuItem>)}
        </TextField>
        <TextField label={t('petCare.health.noteForm.date')} type="date" required value={form.date} onChange={set('date')} InputLabelProps={{ shrink: true }} inputProps={{ max: today }} sx={fieldSx} />
        <TextField
          label={t('petCare.health.noteForm.content')} required multiline minRows={3} value={form.detail} onChange={set('detail')}
          inputProps={{ maxLength: 1000 }} placeholder={t('petCare.health.noteForm.placeholder')} sx={fieldSx}
        />
        <DialogActions onClose={onClose} saving={saving} submitLabel={t('petCare.health.noteForm.submit')} />
      </Box>
    </PetCareDialog>
  );
};

// Thêm mốc tiêm phòng / chăm sóc: đã làm (kèm ngày nhắc lại nếu có) hoặc dự kiến
export const CareItemDialog = ({ open, onClose, onSave, pets, defaultPetId }) => {
  const { t } = useLanguage();
  const today = todayIso();
  const [form, setForm] = useState({ petId: '', name: '', status: 'done', date: today, nextDate: '' });
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) setForm({ petId: defaultPetId || pets[0]?.id || '', name: '', status: 'done', date: today, nextDate: '' });
  }, [open, pets, defaultPetId, today]);

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));
  const done = form.status === 'done';

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!form.petId || !form.name.trim() || !form.date || saving) return;
    setSaving(true);
    try {
      await onSave({ ...form, name: form.name.trim(), nextDate: done ? form.nextDate : '' });
    } finally {
      setSaving(false);
    }
  };

  return (
    <PetCareDialog open={open} onClose={onClose} title={t('petCare.health.careForm.title')}>
      <Box component="form" onSubmit={handleSubmit} sx={{ display: 'grid', gap: 2, pt: 1 }}>
        <TextField select label={t('petCare.health.noteForm.pet')} value={form.petId} onChange={set('petId')} sx={fieldSx}>
          {pets.map((p) => <MenuItem key={p.id} value={p.id}>{p.name}</MenuItem>)}
        </TextField>
        <TextField
          label={t('petCare.health.careForm.name')} required value={form.name} onChange={set('name')}
          inputProps={{ maxLength: 120 }} placeholder={t('petCare.health.careForm.placeholder')} sx={fieldSx}
        />
        <TextField
          select label={t('petCare.health.careForm.status')} value={form.status} sx={fieldSx}
          onChange={(e) => setForm((f) => ({ ...f, status: e.target.value, date: today, nextDate: '' }))}
        >
          <MenuItem value="done">{t('petCare.health.careForm.done')}</MenuItem>
          <MenuItem value="upcoming">{t('petCare.health.careForm.upcoming')}</MenuItem>
        </TextField>
        <TextField
          label={t(done ? 'petCare.health.careForm.doneDate' : 'petCare.health.careForm.plannedDate')} type="date" required
          value={form.date} onChange={set('date')} InputLabelProps={{ shrink: true }}
          inputProps={done ? { max: today } : { min: today }} sx={fieldSx}
        />
        {done && (
          <TextField
            label={t('petCare.health.careForm.nextDate')} type="date" value={form.nextDate} onChange={set('nextDate')}
            InputLabelProps={{ shrink: true }} inputProps={{ min: today }} sx={fieldSx}
          />
        )}
        <DialogActions onClose={onClose} saving={saving} submitLabel={t('petCare.health.careForm.submit')} />
      </Box>
    </PetCareDialog>
  );
};
