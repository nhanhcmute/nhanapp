import React, { useState, useEffect } from "react";
import { Container, Grid, Paper, Typography, Box, CircularProgress, Alert } from "@mui/material";
import { Line, Bar, Pie } from "react-chartjs-2";
import {
  Chart as ChartJS,
  CategoryScale,
  LinearScale,
  BarElement,
  PointElement,
  LineElement,
  Title,
  Tooltip,
  Legend,
  ArcElement,
} from "chart.js";
import { API_URL } from '../../config/api';
import { apiFetch } from '../../utils/auth';
import { useLanguage } from '../../i18n/LanguageContext';

// Registering ChartJS components
ChartJS.register(
  CategoryScale,
  LinearScale,
  BarElement,
  PointElement,
  LineElement,
  Title,
  Tooltip,
  Legend,
  ArcElement
);

const Dashboard = () => {
  const { t, lang } = useLanguage();
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const response = await apiFetch(`${API_URL}/api/admin/reports/dashboard`);
        const json = await response.json().catch(() => null);
        if (!response.ok || !json?.data) throw new Error(json?.message || `HTTP ${response.status}`);
        if (!cancelled) setData(json.data);
      } catch (err) {
        console.error('Error fetching dashboard data:', err);
        if (!cancelled) setError(true);
      }
      if (!cancelled) setLoading(false);
    })();
    return () => { cancelled = true; };
  }, []);

  if (loading) {
    return (
      <Container>
        <Typography variant="h4" gutterBottom>{t('admin.dashboard.title')}</Typography>
        <Box display="flex" justifyContent="center" marginTop={5}><CircularProgress /></Box>
      </Container>
    );
  }

  if (error || !data) {
    return (
      <Container>
        <Typography variant="h4" gutterBottom>{t('admin.dashboard.title')}</Typography>
        <Alert severity="error" sx={{ mt: 2 }}>{t('admin.reports.noData')}</Alert>
      </Container>
    );
  }

  const locale = lang === 'en' ? 'en-US' : 'vi-VN';
  const money = (v) => `${Number(v || 0).toLocaleString(locale)} ${t('shop.currency')}`;
  const monthLabel = ({ year, month }) =>
    new Date(year, month - 1, 1).toLocaleDateString(locale, { month: 'short' });

  const revenueData = {
    labels: data.monthlyRevenue.map(monthLabel),
    datasets: [
      {
        label: t('admin.dashboard.revenue'),
        data: data.monthlyRevenue.map((m) => m.revenue),
        borderColor: "rgba(75, 192, 192, 1)",
        backgroundColor: "rgba(75, 192, 192, 0.2)",
        tension: 0.4,
      },
    ],
  };

  const orderData = {
    labels: t('admin.dashboard.orderLabels'),
    datasets: [
      {
        label: t('admin.dashboard.orders'),
        data: [data.pending, data.completed, data.canceled],
        backgroundColor: ["#ffeb3b", "#4caf50", "#f44336"],
      },
    ],
  };

  const productData = {
    labels: data.topProducts.map((p) => p.name),
    datasets: [
      {
        label: t('admin.dashboard.topProducts'),
        data: data.topProducts.map((p) => p.quantity),
        backgroundColor: ["#ff5733", "#33ff57", "#3357ff"],
      },
    ],
  };

  const customersData = {
    labels: [t('admin.dashboard.newCustomers')],
    datasets: [
      {
        label: t('admin.dashboard.customers'),
        data: [data.newCustomers],
        backgroundColor: ["#3f51b5"],
      },
    ],
  };

  return (
    <Container>
      <Typography variant="h4" gutterBottom>
        {t('admin.dashboard.title')}
      </Typography>
      <Grid container spacing={3}>
        {/* Tổng doanh thu */}
        <Grid item xs={12} sm={6} md={3}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6">{t('admin.dashboard.totalRevenue')}</Typography>
            <Typography variant="h4">{money(data.totalRevenue)}</Typography>
            <Typography variant="body2">{t('admin.dashboard.daily', { v: money(data.revenueToday) })}</Typography>
            <Typography variant="body2">{t('admin.dashboard.monthly', { v: money(data.revenueMonth) })}</Typography>
            <Typography variant="body2">{t('admin.dashboard.yearly', { v: money(data.revenueYear) })}</Typography>
          </Paper>
        </Grid>

        {/* Số lượng đơn hàng */}
        <Grid item xs={12} sm={6} md={3}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6">{t('admin.dashboard.orders')}</Typography>
            <Typography variant="body1">{t('admin.dashboard.pending', { n: data.pending })}</Typography>
            <Typography variant="body1">{t('admin.dashboard.completed', { n: data.completed })}</Typography>
            <Typography variant="body1">{t('admin.dashboard.canceled', { n: data.canceled })}</Typography>
          </Paper>
        </Grid>

        {/* Sản phẩm bán chạy nhất */}
        <Grid item xs={12} sm={6} md={3}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6">{t('admin.dashboard.topSelling')}</Typography>
            {data.topProducts.length === 0 && (
              <Typography variant="body2" color="text.secondary">{t('admin.reports.noData')}</Typography>
            )}
            {data.topProducts.map((p) => (
              <Typography key={p.name} variant="body1">{t('admin.dashboard.units', { name: p.name, n: p.quantity })}</Typography>
            ))}
          </Paper>
        </Grid>

        {/* Số lượng khách hàng mới */}
        <Grid item xs={12} sm={6} md={3}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6">{t('admin.dashboard.newCustomers')}</Typography>
            <Typography variant="h4">{data.newCustomers}</Typography>
          </Paper>
        </Grid>

        {/* Biểu đồ doanh thu */}
        <Grid item xs={12} md={6}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6" gutterBottom>
              {t('admin.dashboard.revenueOverview')}
            </Typography>
            <Box sx={{ height: { xs: 220, sm: 280, md: 320 } }}>
              <Line data={revenueData} options={{ responsive: true, maintainAspectRatio: false }} />
            </Box>
          </Paper>
        </Grid>

        {/* Biểu đồ đơn hàng */}
        <Grid item xs={12} md={6}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6" gutterBottom>
              {t('admin.dashboard.ordersBreakdown')}
            </Typography>
            <Box sx={{ height: { xs: 220, sm: 280, md: 320 } }}>
              <Bar data={orderData} options={{ responsive: true, maintainAspectRatio: false }} />
            </Box>
          </Paper>
        </Grid>

        {/* Biểu đồ sản phẩm bán chạy */}
        <Grid item xs={12} md={6}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6" gutterBottom>
              {t('admin.dashboard.topProducts')}
            </Typography>
            <Box sx={{ height: { xs: 220, sm: 280, md: 320 } }}>
              <Pie data={productData} options={{ responsive: true, maintainAspectRatio: false }} />
            </Box>
          </Paper>
        </Grid>

        {/* Biểu đồ khách hàng mới */}
        <Grid item xs={12} md={6}>
          <Paper elevation={3} sx={{ padding: 2 }}>
            <Typography variant="h6" gutterBottom>
              {t('admin.dashboard.newCustomersOverview')}
            </Typography>
            <Box sx={{ height: { xs: 220, sm: 280, md: 320 } }}>
              <Pie data={customersData} options={{ responsive: true, maintainAspectRatio: false }} />
            </Box>
          </Paper>
        </Grid>
      </Grid>
    </Container>
  );
};

export default Dashboard;
