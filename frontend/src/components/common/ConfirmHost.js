import React, { useEffect, useRef, useState } from 'react';
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Typography } from '@mui/material';
import { registerConfirmHost } from '../../utils/confirm';
import { useLanguage } from '../../i18n/LanguageContext';

const ConfirmHost = () => {
  const { t } = useLanguage();
  const [state, setState] = useState(null);
  const resolver = useRef(null);

  useEffect(() => registerConfirmHost((opts) => new Promise((resolve) => {
    // Có hộp đang mở thì coi như hủy hộp cũ
    resolver.current?.(false);
    resolver.current = resolve;
    setState(opts);
  })), []);

  const close = (result) => {
    resolver.current?.(result);
    resolver.current = null;
    setState(null);
  };

  return (
    <Dialog open={Boolean(state)} onClose={() => close(false)} maxWidth="xs" fullWidth PaperProps={{ sx: { borderRadius: '18px' } }}>
      <DialogTitle sx={{ fontWeight: 800 }}>{state?.title || t('engage.common.confirmTitle')}</DialogTitle>
      <DialogContent>
        <Typography sx={{ whiteSpace: 'pre-line', color: '#555' }}>{state?.message}</Typography>
      </DialogContent>
      <DialogActions sx={{ p: 2, pt: 0 }}>
        <Button onClick={() => close(false)} sx={{ textTransform: 'none', color: '#777' }}>{t('engage.common.cancel')}</Button>
        <Button autoFocus variant="contained" onClick={() => close(true)} sx={{ textTransform: 'none', borderRadius: '999px', px: 3 }}>
          {state?.confirmText || t('engage.common.confirm')}
        </Button>
      </DialogActions>
    </Dialog>
  );
};

export default ConfirmHost;
