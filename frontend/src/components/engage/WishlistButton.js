import React from 'react';
import { IconButton, Tooltip } from '@mui/material';
import FavoriteIcon from '@mui/icons-material/Favorite';
import FavoriteBorderIcon from '@mui/icons-material/FavoriteBorder';
import { toast } from 'react-toastify';
import { useNavigate } from 'react-router-dom';
import { useWishlist } from '../../store/useWishlist';
import { getUser } from '../../utils/auth';
import { useLanguage } from '../../i18n/LanguageContext';

// Nút trái tim thêm/bỏ sản phẩm yêu thích. Đặt được trong thẻ <Link> vì tự chặn sự kiện nổi bọt.
const WishlistButton = ({ productId, size = 'small', sx }) => {
  const { t } = useLanguage();
  const navigate = useNavigate();
  const { has, toggle } = useWishlist();
  const active = has(productId);

  const handleClick = async (e) => {
    e.preventDefault();
    e.stopPropagation();
    if (!getUser()) {
      toast.info(t('engage.common.loginRequired'));
      navigate('/login', { state: { from: window.location.pathname } });
      return;
    }
    try {
      const nowActive = await toggle(productId);
      toast.success(nowActive ? t('engage.wishlist.added') : t('engage.wishlist.removed'));
    } catch (err) {
      toast.error(err.message || t('engage.common.actionError'));
    }
  };

  return (
    <Tooltip title={t('engage.nav.wishlist')}>
      <IconButton
        size={size}
        onClick={handleClick}
        aria-label={t('engage.nav.wishlist')}
        sx={{ bgcolor: 'rgba(255,255,255,0.92)', '&:hover': { bgcolor: '#fff' }, ...sx }}
      >
        {active ? <FavoriteIcon sx={{ color: '#ff4757' }} fontSize="small" /> : <FavoriteBorderIcon sx={{ color: '#ff6b81' }} fontSize="small" />}
      </IconButton>
    </Tooltip>
  );
};

export default WishlistButton;
