import React, { useState, useEffect } from 'react';
import { Container, Grid, Typography, CircularProgress, Card, CardContent, Divider, Box, Alert } from '@mui/material';
import { purple, blue, green, orange } from '@mui/material/colors';
import { API_URL } from '../../config/api';
import { apiFetch } from '../../utils/auth';
import { useLanguage } from '../../i18n/LanguageContext';

const formatNumber = (n) => Number(n || 0).toLocaleString('vi-VN');

function Reports() {
  const { t } = useLanguage();
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);

  useEffect(() => {
    let cancelled = false;
    async function loadData() {
      setLoading(true);
      setError(false);
      try {
        const response = await apiFetch(`${API_URL}/api/admin/reports/summary`);
        const json = await response.json().catch(() => null);
        if (!response.ok || !json?.data) throw new Error(json?.message || `HTTP ${response.status}`);
        if (!cancelled) setData(json.data);
      } catch (err) {
        console.error('Error fetching report data:', err);
        if (!cancelled) setError(true);
      }
      if (!cancelled) setLoading(false);
    }

    loadData();
    return () => { cancelled = true; };
  }, []);

  const title = (
    <Typography variant="h4" gutterBottom align="center" color="primary">{t('admin.reports.title')}</Typography>
  );

  if (loading) {
    return (
      <Container>
        {title}
        <Box display="flex" justifyContent="center" marginTop={5}>
          <CircularProgress />
        </Box>
      </Container>
    );
  }

  if (error || !data) {
    return (
      <Container>
        {title}
        <Alert severity="error" sx={{ mt: 2 }}>{t('admin.reports.noData')}</Alert>
      </Container>
    );
  }

  const cardSx = (color) => ({ height: '100%', backgroundColor: color[50], '&:hover': { backgroundColor: color[100] } });
  const categoryNames = t('shop.categoryNames') || {};

  return (
    <Container maxWidth="lg">
      {title}
      <Grid container spacing={3}>
        {/* Tổng quan thống kê */}
        <Grid item xs={12} sm={6} md={3}>
          <Card elevation={3} sx={cardSx(purple)}>
            <CardContent>
              <Typography variant="h6" gutterBottom color="primary">{t('admin.reports.overview')}</Typography>
              <Divider />
              <Typography variant="body1" marginTop={2}>{t('admin.reports.totalSales', { v: formatNumber(data.totalSales) })}</Typography>
              <Typography variant="body1">{t('admin.reports.totalOrders', { v: formatNumber(data.totalOrders) })}</Typography>
              <Typography variant="body1">{t('admin.reports.productsSold', { v: formatNumber(data.productsSold) })}</Typography>
            </CardContent>
          </Card>
        </Grid>

        {/* Doanh thu theo danh mục */}
        <Grid item xs={12} sm={6} md={3}>
          <Card elevation={3} sx={cardSx(blue)}>
            <CardContent>
              <Typography variant="h6" gutterBottom color="primary">{t('admin.reports.revenue')}</Typography>
              <Divider />
              {data.salesByCategory.length === 0 && (
                <Typography variant="body2" marginTop={2} color="text.secondary">{t('admin.reports.noData')}</Typography>
              )}
              {data.salesByCategory.map((item) => (
                <Box key={item.category} marginTop={1}>
                  <Typography variant="body1">
                    {t('admin.reports.categoryLine', {
                      category: categoryNames[item.category] || item.category,
                      sales: formatNumber(item.sales),
                      orders: formatNumber(item.orders),
                    })}
                  </Typography>
                </Box>
              ))}
            </CardContent>
          </Card>
        </Grid>

        {/* Thông tin khách hàng */}
        <Grid item xs={12} sm={6} md={3}>
          <Card elevation={3} sx={cardSx(green)}>
            <CardContent>
              <Typography variant="h6" gutterBottom color="primary">{t('admin.reports.customers')}</Typography>
              <Divider />
              <Typography variant="body1" marginTop={2}>{t('admin.reports.totalCustomers', { v: formatNumber(data.totalCustomers) })}</Typography>
              <Typography variant="body1">{t('admin.reports.newCustomers', { v: formatNumber(data.newCustomers) })}</Typography>
              <Typography variant="body1">{t('admin.reports.activeUsers', { v: formatNumber(data.activeUsers) })}</Typography>
            </CardContent>
          </Card>
        </Grid>

        {/* Đánh giá và sản phẩm */}
        <Grid item xs={12} sm={6} md={3}>
          <Card elevation={3} sx={cardSx(orange)}>
            <CardContent>
              <Typography variant="h6" gutterBottom color="primary">{t('admin.reports.reviewsProducts')}</Typography>
              <Divider />
              <Typography variant="body1" marginTop={2}>{t('admin.reports.totalReviews', { v: formatNumber(data.totalReviews) })}</Typography>
              <Typography variant="body1">{t('admin.reports.averageRating', { v: data.averageRating })}</Typography>
              <Typography variant="body1">{t('admin.reports.totalProducts', { v: formatNumber(data.totalProducts) })}</Typography>
              <Typography variant="body1">{t('admin.reports.outOfStock', { v: formatNumber(data.outOfStockProducts) })}</Typography>
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Container>
  );
}

export default Reports;
