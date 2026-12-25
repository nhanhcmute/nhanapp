import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Avatar, Box, Button, CircularProgress, Container, Dialog, IconButton, Menu, MenuItem, TextField,
  ToggleButton, ToggleButtonGroup, Typography, Alert,
} from '@mui/material';
import FavoriteIcon from '@mui/icons-material/Favorite';
import FavoriteBorderIcon from '@mui/icons-material/FavoriteBorder';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutline';
import MoreHorizIcon from '@mui/icons-material/MoreHoriz';
import AddPhotoAlternateIcon from '@mui/icons-material/AddPhotoAlternate';
import CloseIcon from '@mui/icons-material/Close';
import { useNavigate } from 'react-router-dom';
import { toast } from 'react-toastify';
import { blogApi, blogImageUrl } from '../services/engageService';
import { getUser } from '../utils/auth';
import { useLanguage } from '../i18n/LanguageContext';
import { confirmDialog } from '../utils/confirm';

const PINK = '#ff6b81';
const MAX_FILES = 4;
const MAX_BYTES = 10 * 1024 * 1024;

const useTimeAgo = () => {
  const { t, lang } = useLanguage();
  return (iso) => {
    const diff = (Date.now() - new Date(iso).getTime()) / 1000;
    if (diff < 60) return t('engage.blog.justNow');
    if (diff < 3600) return t('engage.blog.minutesAgo', { n: Math.floor(diff / 60) });
    if (diff < 86400) return t('engage.blog.hoursAgo', { n: Math.floor(diff / 3600) });
    if (diff < 86400 * 7) return t('engage.blog.daysAgo', { n: Math.floor(diff / 86400) });
    return new Date(iso).toLocaleDateString(lang === 'en' ? 'en-US' : 'vi-VN');
  };
};

const Photos = ({ images, onOpen }) => {
  const cols = images.length === 1 ? '1fr' : '1fr 1fr';
  return (
    <Box sx={{ display: 'grid', gridTemplateColumns: cols, gap: 0.5 }}>
      {images.map((src, i) => (
        <Box
          key={src}
          component="img"
          src={blogImageUrl(src)}
          alt=""
          loading="lazy"
          onClick={() => onOpen(src)}
          sx={{
            width: '100%', objectFit: 'cover', cursor: 'zoom-in', display: 'block', bgcolor: '#fff5f7',
            height: images.length === 1 ? { xs: 300, md: 420 } : { xs: 160, md: 220 },
            // 3 ảnh: ảnh đầu chiếm trọn hàng trên
            gridColumn: images.length === 3 && i === 0 ? '1 / span 2' : undefined,
          }}
        />
      ))}
    </Box>
  );
};

const Comments = ({ post, onCountChange, user, requireLogin }) => {
  const { t } = useLanguage();
  const timeAgo = useTimeAgo();
  const [items, setItems] = useState(null);
  const [text, setText] = useState('');
  const [sending, setSending] = useState(false);

  useEffect(() => {
    let cancelled = false;
    blogApi.comments(post.id)
      .then((d) => !cancelled && setItems(d))
      .catch((e) => { if (!cancelled) { setItems([]); toast.error(e.message || t('engage.common.loadError')); } });
    return () => { cancelled = true; };
  }, [post.id, t]);

  const send = async (e) => {
    e.preventDefault();
    if (!user) return requireLogin();
    const value = text.trim();
    if (!value) return undefined;
    setSending(true);
    try {
      const created = await blogApi.addComment(post.id, value);
      setItems((prev) => [...(prev || []), created]);
      setText('');
      onCountChange(1);
    } catch (err) {
      toast.error(err.message || t('engage.common.actionError'));
    } finally {
      setSending(false);
    }
    return undefined;
  };

  const remove = async (c) => {
    try {
      await blogApi.removeComment(c.id);
      setItems((prev) => prev.filter((x) => x.id !== c.id));
      onCountChange(-1);
    } catch (err) {
      toast.error(err.message || t('engage.common.actionError'));
    }
  };

  return (
    <Box sx={{ px: 2, pb: 2, display: 'flex', flexDirection: 'column', gap: 1 }}>
      {items === null && <CircularProgress size={20} sx={{ color: PINK, alignSelf: 'center' }} />}
      {items?.length === 0 && <Typography sx={{ fontSize: 13, color: '#999' }}>{t('engage.blog.noComments')}</Typography>}
      {items?.map((c) => (
        <Box key={c.id} sx={{ display: 'flex', gap: 1, alignItems: 'flex-start' }}>
          <Avatar sx={{ width: 28, height: 28, bgcolor: PINK, fontSize: 13 }}>{c.userName?.[0]?.toUpperCase()}</Avatar>
          <Box sx={{ bgcolor: '#fff5f7', borderRadius: '14px', px: 1.5, py: 0.75, flex: 1, minWidth: 0 }}>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', gap: 1 }}>
              <Typography sx={{ fontWeight: 700, fontSize: 13 }}>{c.userName}</Typography>
              <Typography sx={{ fontSize: 11.5, color: '#999' }}>{timeAgo(c.createdAt)}</Typography>
            </Box>
            <Typography sx={{ fontSize: 14, wordBreak: 'break-word', whiteSpace: 'pre-wrap' }}>{c.text}</Typography>
            {c.canDelete && (
              <Typography component="button" onClick={() => remove(c)} sx={{ border: 0, bgcolor: 'transparent', p: 0, color: '#d64550', fontSize: 12, cursor: 'pointer' }}>
                {t('engage.common.delete')}
              </Typography>
            )}
          </Box>
        </Box>
      ))}
      <Box component="form" onSubmit={send} sx={{ display: 'flex', gap: 1 }}>
        <TextField
          size="small" fullWidth value={text} onChange={(e) => setText(e.target.value)}
          placeholder={user ? t('engage.blog.writeComment') : t('engage.blog.loginToInteract')}
          onFocus={() => { if (!user) requireLogin(); }}
          inputProps={{ maxLength: 500 }}
        />
        <Button type="submit" variant="contained" disabled={sending || !text.trim()} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', '&:hover': { bgcolor: '#ff4757' } }}>
          {t('engage.blog.send')}
        </Button>
      </Box>
    </Box>
  );
};

const PostCard = ({ post, user, onChange, onDeleted, onOpenImage, requireLogin }) => {
  const { t } = useLanguage();
  const timeAgo = useTimeAgo();
  const [showComments, setShowComments] = useState(false);
  const [menuAnchor, setMenuAnchor] = useState(null);
  const [liking, setLiking] = useState(false);

  const toggleLike = async () => {
    if (!user) return requireLogin();
    if (liking) return undefined;
    setLiking(true);
    // Cập nhật ngay cho mượt, rồi lấy số thật từ server
    onChange({ ...post, likedByMe: !post.likedByMe, likeCount: post.likeCount + (post.likedByMe ? -1 : 1) });
    try {
      const res = await blogApi.like(post.id);
      onChange({ ...post, likedByMe: res.liked, likeCount: res.likeCount });
    } catch (e) {
      onChange(post);
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setLiking(false);
    }
    return undefined;
  };

  const remove = async () => {
    setMenuAnchor(null);
    if (!await confirmDialog(t('engage.common.confirmDelete'))) return;
    try {
      await blogApi.remove(post.id);
      toast.success(t('engage.blog.deleted'));
      onDeleted(post.id);
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    }
  };

  const report = async () => {
    setMenuAnchor(null);
    if (!user) return requireLogin();
    try {
      await blogApi.report(post.id);
      toast.success(t('engage.blog.reported'));
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    }
    return undefined;
  };

  return (
    <Box sx={{ bgcolor: '#fff', borderRadius: '20px', border: '1px solid #ffe1e7', boxShadow: '0 6px 18px rgba(255,107,129,0.08)', overflow: 'hidden' }}>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, p: 2 }}>
        <Avatar sx={{ bgcolor: PINK }}>{post.userName?.[0]?.toUpperCase()}</Avatar>
        <Box sx={{ flex: 1, minWidth: 0 }}>
          <Typography sx={{ fontWeight: 700 }} noWrap>
            {post.userName}{post.petName ? ` 🐾 ${post.petName}` : ''}
          </Typography>
          <Typography sx={{ fontSize: 12, color: '#999' }}>{timeAgo(post.createdAt)}</Typography>
        </Box>
        <IconButton size="small" onClick={(e) => setMenuAnchor(e.currentTarget)} aria-label="menu"><MoreHorizIcon /></IconButton>
        <Menu anchorEl={menuAnchor} open={Boolean(menuAnchor)} onClose={() => setMenuAnchor(null)}>
          {post.canDelete && <MenuItem onClick={remove} sx={{ color: '#d64550' }}>{t('engage.blog.delete')}</MenuItem>}
          {post.userId !== user?.id && <MenuItem onClick={report}>{t('engage.blog.report')}</MenuItem>}
        </Menu>
      </Box>

      {post.caption && <Typography sx={{ px: 2, pb: 1.5, whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}>{post.caption}</Typography>}
      <Photos images={post.images} onOpen={onOpenImage} />

      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, px: 2, py: 1 }}>
        <Box sx={{ display: 'flex', alignItems: 'center' }}>
          <IconButton onClick={toggleLike} aria-label={t('engage.blog.like')} sx={{ color: post.likedByMe ? '#ff4757' : '#666' }}>
            {post.likedByMe ? <FavoriteIcon /> : <FavoriteBorderIcon />}
          </IconButton>
          <Typography sx={{ fontSize: 14, fontWeight: 600 }}>{post.likeCount}</Typography>
        </Box>
        <Box sx={{ display: 'flex', alignItems: 'center' }}>
          <IconButton onClick={() => setShowComments((v) => !v)} aria-label={t('engage.blog.comment')} sx={{ color: showComments ? PINK : '#666' }}>
            <ChatBubbleOutlineIcon />
          </IconButton>
          <Typography sx={{ fontSize: 14, fontWeight: 600 }}>{post.commentCount}</Typography>
        </Box>
      </Box>

      {showComments && (
        <Comments
          post={post}
          user={user}
          requireLogin={requireLogin}
          onCountChange={(d) => onChange({ ...post, commentCount: Math.max(0, post.commentCount + d) })}
        />
      )}
    </Box>
  );
};

const Composer = ({ onPosted }) => {
  const { t } = useLanguage();
  const [caption, setCaption] = useState('');
  const [petName, setPetName] = useState('');
  const [files, setFiles] = useState([]);
  const [posting, setPosting] = useState(false);
  const inputRef = useRef(null);
  const previews = useMemo(() => files.map((f) => URL.createObjectURL(f)), [files]);
  useEffect(() => () => previews.forEach(URL.revokeObjectURL), [previews]);

  const pick = (e) => {
    const chosen = Array.from(e.target.files || []);
    e.target.value = ''; // cho phép chọn lại đúng tệp đó sau khi xóa
    if (chosen.some((f) => !f.type.startsWith('image/'))) return toast.error(t('engage.blog.notImage'));
    if (chosen.some((f) => f.size > MAX_BYTES)) return toast.error(t('engage.blog.tooBig'));
    if (files.length + chosen.length > MAX_FILES) return toast.error(t('engage.blog.tooMany'));
    setFiles((prev) => [...prev, ...chosen]);
    return undefined;
  };

  const submit = async () => {
    if (files.length === 0) return toast.error(t('engage.blog.needPhoto'));
    setPosting(true);
    try {
      const post = await blogApi.create({ caption, petName, files });
      toast.success(t('engage.blog.posted'));
      setCaption(''); setPetName(''); setFiles([]);
      onPosted(post);
    } catch (e) {
      toast.error(e.message || t('engage.common.actionError'));
    } finally {
      setPosting(false);
    }
    return undefined;
  };

  return (
    <Box sx={{ bgcolor: '#fff', borderRadius: '20px', border: '1px solid #ffe1e7', p: 2, display: 'flex', flexDirection: 'column', gap: 1.5 }}>
      <Typography sx={{ fontWeight: 800, color: '#2b2d42' }}>📸 {t('engage.blog.createTitle')}</Typography>
      <TextField multiline minRows={2} maxRows={6} fullWidth value={caption} onChange={(e) => setCaption(e.target.value)} placeholder={t('engage.blog.captionPlaceholder')} inputProps={{ maxLength: 1000 }} />
      <TextField size="small" value={petName} onChange={(e) => setPetName(e.target.value)} placeholder={t('engage.blog.petNamePlaceholder')} inputProps={{ maxLength: 40 }} />
      {previews.length > 0 && (
        <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
          {previews.map((src, i) => (
            <Box key={src} sx={{ position: 'relative' }}>
              <Box component="img" src={src} alt="" sx={{ width: 88, height: 88, objectFit: 'cover', borderRadius: '12px' }} />
              <IconButton size="small" onClick={() => setFiles((prev) => prev.filter((_, idx) => idx !== i))} sx={{ position: 'absolute', top: -8, right: -8, bgcolor: '#fff', boxShadow: 1, width: 22, height: 22 }}>
                <CloseIcon sx={{ fontSize: 14 }} />
              </IconButton>
            </Box>
          ))}
        </Box>
      )}
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, flexWrap: 'wrap' }}>
        <input ref={inputRef} type="file" accept="image/*" multiple hidden onChange={pick} />
        <Button startIcon={<AddPhotoAlternateIcon />} onClick={() => inputRef.current?.click()} disabled={posting || files.length >= MAX_FILES} sx={{ textTransform: 'none', color: PINK, fontWeight: 700 }}>
          {t('engage.blog.addPhotos')}
        </Button>
        <Typography sx={{ fontSize: 12, color: '#999', flex: 1 }}>{t('engage.blog.maxPhotos')}</Typography>
        <Button variant="contained" onClick={submit} disabled={posting || files.length === 0} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', fontWeight: 700, px: 3, '&:hover': { bgcolor: '#ff4757' } }}>
          {posting ? t('engage.blog.posting') : t('engage.blog.post')}
        </Button>
      </Box>
    </Box>
  );
};

const PetOfWeek = ({ onOpenImage }) => {
  const { t } = useLanguage();
  const [items, setItems] = useState([]);
  useEffect(() => {
    blogApi.petOfWeek(3).then(setItems).catch(() => setItems([])); // phần phụ: lỗi thì chỉ ẩn đi
  }, []);
  if (items.length === 0) return null;
  const medals = ['🥇', '🥈', '🥉'];
  return (
    <Box sx={{ bgcolor: '#fff8e7', border: '1px solid #ffe2a8', borderRadius: '20px', p: 2 }}>
      <Typography sx={{ fontWeight: 800, color: '#b07800' }}>🏅 {t('engage.blog.petOfWeek')}</Typography>
      <Typography sx={{ fontSize: 12.5, color: '#a08a50', mb: 1.5 }}>{t('engage.blog.petOfWeekSub')}</Typography>
      <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 1.5 }}>
        {items.map(({ post, weeklyLikes }, i) => (
          <Box key={post.id} sx={{ textAlign: 'center' }}>
            <Box component="img" src={blogImageUrl(post.images[0])} alt="" onClick={() => onOpenImage(post.images[0])} sx={{ width: '100%', aspectRatio: '1', objectFit: 'cover', borderRadius: '14px', cursor: 'zoom-in' }} />
            <Typography sx={{ fontWeight: 700, fontSize: 13, mt: 0.5 }} noWrap>{medals[i]} {post.petName || post.userName}</Typography>
            <Typography sx={{ fontSize: 11.5, color: '#a08a50' }}>{t('engage.blog.weeklyLikes', { count: weeklyLikes })}</Typography>
          </Box>
        ))}
      </Box>
    </Box>
  );
};

const BlogPage = () => {
  const { t } = useLanguage();
  const navigate = useNavigate();
  const user = getUser();
  const [sort, setSort] = useState('new');
  const [posts, setPosts] = useState([]);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState('');
  const [lightbox, setLightbox] = useState(null);

  const requireLogin = useCallback(() => {
    toast.info(t('engage.common.loginRequired'));
    navigate('/login', { state: { from: '/blog' } });
  }, [navigate, t]);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const d = await blogApi.posts({ sort, page: 1 });
      setPosts(d.items);
      setPage(1);
      setTotalPages(d.totalPages);
    } catch (e) {
      setError(e.message || t('engage.common.loadError'));
    } finally {
      setLoading(false);
    }
  }, [sort, t]);

  useEffect(() => { load(); }, [load]);

  const loadMore = async () => {
    setLoadingMore(true);
    try {
      const d = await blogApi.posts({ sort, page: page + 1 });
      // Bỏ bài đã có (bài mới đăng làm lệch trang)
      setPosts((prev) => [...prev, ...d.items.filter((p) => !prev.some((x) => x.id === p.id))]);
      setPage(page + 1);
      setTotalPages(d.totalPages);
    } catch (e) {
      toast.error(e.message || t('engage.common.loadError'));
    } finally {
      setLoadingMore(false);
    }
  };

  const replacePost = (updated) => setPosts((prev) => prev.map((p) => (p.id === updated.id ? updated : p)));

  return (
    <Container maxWidth="sm" sx={{ py: 4, display: 'flex', flexDirection: 'column', gap: 2.5 }}>
      <Box sx={{ textAlign: 'center' }}>
        <Typography variant="h4" sx={{ fontWeight: 800, color: PINK }}>🐾 {t('engage.blog.title')}</Typography>
        <Typography sx={{ color: '#777' }}>{t('engage.blog.subtitle')}</Typography>
      </Box>

      <PetOfWeek onOpenImage={setLightbox} />

      {user ? (
        <Composer onPosted={(p) => setPosts((prev) => [p, ...prev])} />
      ) : (
        <Box sx={{ bgcolor: '#fff', border: '1px dashed #ffb3c1', borderRadius: '20px', p: 2.5, textAlign: 'center' }}>
          <Typography sx={{ color: '#666', mb: 1 }}>{t('engage.blog.loginToPost')}</Typography>
          <Button variant="contained" onClick={requireLogin} sx={{ bgcolor: PINK, textTransform: 'none', borderRadius: '999px', '&:hover': { bgcolor: '#ff4757' } }}>{t('engage.common.login')}</Button>
        </Box>
      )}

      <Box sx={{ display: 'flex', justifyContent: 'center' }}>
        <ToggleButtonGroup size="small" exclusive value={sort} onChange={(e, v) => v && setSort(v)}>
          <ToggleButton value="new" sx={{ textTransform: 'none', px: 2 }}>{t('engage.blog.newest')}</ToggleButton>
          <ToggleButton value="top" sx={{ textTransform: 'none', px: 2 }}>{t('engage.blog.top')}</ToggleButton>
        </ToggleButtonGroup>
      </Box>

      {loading && <Box sx={{ display: 'flex', justifyContent: 'center', py: 5 }}><CircularProgress sx={{ color: PINK }} /></Box>}
      {!loading && error && <Alert severity="error" action={<Button color="inherit" size="small" onClick={load}>{t('engage.common.retry')}</Button>}>{error}</Alert>}
      {!loading && !error && posts.length === 0 && <Typography sx={{ textAlign: 'center', color: '#999', py: 4 }}>{t('engage.blog.empty')}</Typography>}

      {posts.map((p) => (
        <PostCard
          key={p.id}
          post={p}
          user={user}
          requireLogin={requireLogin}
          onChange={replacePost}
          onDeleted={(id) => setPosts((prev) => prev.filter((x) => x.id !== id))}
          onOpenImage={setLightbox}
        />
      ))}

      {!loading && page < totalPages && (
        <Button onClick={loadMore} disabled={loadingMore} sx={{ textTransform: 'none', color: PINK, fontWeight: 700 }}>
          {loadingMore ? t('engage.common.loading') : t('engage.common.loadMore')}
        </Button>
      )}

      <Dialog open={Boolean(lightbox)} onClose={() => setLightbox(null)} maxWidth="md" PaperProps={{ sx: { bgcolor: 'transparent', boxShadow: 'none' } }}>
        {lightbox && <Box component="img" src={blogImageUrl(lightbox)} alt="" onClick={() => setLightbox(null)} sx={{ maxWidth: '100%', maxHeight: '90vh', borderRadius: '12px', cursor: 'zoom-out' }} />}
      </Dialog>
    </Container>
  );
};

export default BlogPage;
