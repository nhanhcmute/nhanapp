import React, { createContext, useState, useEffect } from 'react';
import AsyncStorage from '@react-native-async-storage/async-storage';
import client, { setSessionExpiredHandler } from '../api/client';

export const AuthContext = createContext();

export const AuthProvider = ({ children }) => {
  const [isLoading, setIsLoading] = useState(true);
  const [userToken, setUserToken] = useState(null);
  const [userInfo, setUserInfo] = useState(null);

  const login = async (username, password) => {
    setIsLoading(true);
    try {
      // Bỏ token cũ để không gửi kèm yêu cầu đăng nhập
      await AsyncStorage.removeItem('userToken');
      const response = await client.post('/user.ctr/login', { username, password });
      if (response.data.status === 200) {
        const user = response.data.data;
        if (user.role !== 3) {
          alert('Tài khoản này không phải là Shipper');
          setIsLoading(false);
          return;
        }
        setUserInfo(user);
        setUserToken(user.token);
        await AsyncStorage.setItem('userToken', user.token);
        await AsyncStorage.setItem('userInfo', JSON.stringify(user));
      } else {
        alert('Đăng nhập thất bại: ' + response.data.message);
      }
    } catch (error) {
      console.log(error);
      alert('Lỗi đăng nhập');
    } finally {
      setIsLoading(false);
    }
  };

  const logout = async () => {
    setIsLoading(true);
    setUserToken(null);
    setUserInfo(null);
    await AsyncStorage.removeItem('userToken');
    await AsyncStorage.removeItem('userInfo');
    setIsLoading(false);
  };

  const isLoggedIn = async () => {
    try {
      setIsLoading(true);
      let userToken = await AsyncStorage.getItem('userToken');
      let userInfo = await AsyncStorage.getItem('userInfo');
      
      const saved = userInfo ? JSON.parse(userInfo) : null;
      // Phiên cũ (chưa có token) hoặc token hết hạn thì bắt đăng nhập lại
      if (userToken && saved?.token === userToken && new Date(saved.expiresAt) > new Date()) {
        setUserToken(userToken);
        setUserInfo(saved);
      } else {
        await AsyncStorage.multiRemove(['userToken', 'userInfo']);
      }
      setIsLoading(false);
    } catch (e) {
      console.log(`isLoggedIn error ${e}`);
      setIsLoading(false);
    }
  };

  useEffect(() => {
    setSessionExpiredHandler(() => {
      logout();
    });
    isLoggedIn();
  }, []);

  return (
    <AuthContext.Provider value={{ login, logout, isLoading, userToken, userInfo }}>
      {children}
    </AuthContext.Provider>
  );
};
