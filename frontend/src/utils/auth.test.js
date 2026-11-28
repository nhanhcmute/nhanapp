import { API_URL } from '../config/api';
import { apiFetch, clearSession, getUser } from './auth';

// Token giả có phần payload giống JWT thật (frontend chỉ đọc exp, server mới kiểm tra chữ ký)
const token = (secondsFromNow) => {
  const payload = btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + secondsFromNow }));
  return `header.${payload}.signature`;
};
const signIn = (secondsFromNow = 3600) => {
  const user = { id: 'u1', role: 2, token: token(secondsFromNow) };
  localStorage.setItem('user', JSON.stringify(user));
  return user;
};

const originalLocation = window.location;

beforeEach(() => {
  localStorage.clear();
  global.fetch = jest.fn().mockResolvedValue({ status: 200, ok: true });
  delete window.location;
  window.location = { hostname: 'localhost', pathname: '/cart', assign: jest.fn() };
});

afterAll(() => {
  window.location = originalLocation;
});

const sentHeaders = () => global.fetch.mock.calls[0][1]?.headers;

describe('getUser', () => {
  test('returns the user while the token is valid', () => {
    signIn();
    expect(getUser().id).toBe('u1');
  });

  test.each([
    ['expired token', JSON.stringify({ id: 'u1', token: token(-10) })],
    ['legacy session without token', JSON.stringify({ id: 'u1', role: 1 })],
    ['broken token', JSON.stringify({ id: 'u1', token: 'abc' })],
    ['broken JSON', '{oops'],
  ])('drops a session with %s', (_, stored) => {
    localStorage.setItem('user', stored);
    expect(getUser()).toBeNull();
    expect(localStorage.getItem('user')).toBeNull();
  });

  test('is null after clearSession', () => {
    signIn();
    clearSession();
    expect(getUser()).toBeNull();
  });
});

describe('apiFetch', () => {
  test('attaches the token to backend requests and keeps other headers', async () => {
    const user = signIn();
    await apiFetch(`${API_URL}/api/orders`, { method: 'POST', headers: { 'Content-Type': 'application/json' } });

    expect(sentHeaders().get('Authorization')).toBe(`Bearer ${user.token}`);
    expect(sentHeaders().get('Content-Type')).toBe('application/json');
  });

  test('never sends the token to another domain', async () => {
    signIn();
    await apiFetch('https://provinces.open-api.vn/api/');

    expect(sentHeaders()).toBeUndefined();
  });

  test.each(['login', 'signup', 'send_otp', 'verify_otp', 'forgot_password', 'reset_password'])(
    'does not send a token to user.ctr/%s',
    async (action) => {
      signIn(-10);
      await apiFetch(`${API_URL}/user.ctr/${action}`, { method: 'POST' });

      expect(sentHeaders()).toBeUndefined();
      expect(window.location.assign).not.toHaveBeenCalled();
    },
  );

  test('sends guests without a token', async () => {
    await apiFetch(`${API_URL}/product.ctr/get_all`);

    expect(sentHeaders()).toBeUndefined();
  });

  test('redirects to login instead of calling the API when the session has expired', async () => {
    signIn(-10);

    await expect(apiFetch(`${API_URL}/api/orders`)).rejects.toThrow('Session expired');
    expect(global.fetch).not.toHaveBeenCalled();
    expect(window.location.assign).toHaveBeenCalledWith('/login?expired=1');
  });

  test('ends the session when the server answers 401', async () => {
    signIn();
    global.fetch.mockResolvedValue({ status: 401, ok: false });

    await apiFetch(`${API_URL}/api/orders`);

    expect(localStorage.getItem('user')).toBeNull();
    expect(window.location.assign).toHaveBeenCalledWith('/login?expired=1');
  });

  test('keeps the session on 403', async () => {
    signIn();
    global.fetch.mockResolvedValue({ status: 403, ok: false });

    await apiFetch(`${API_URL}/api/admin/orders`);

    expect(getUser()).not.toBeNull();
    expect(window.location.assign).not.toHaveBeenCalled();
  });

  test('a guest receiving 401 is not redirected', async () => {
    global.fetch.mockResolvedValue({ status: 401, ok: false });

    await apiFetch(`${API_URL}/api/orders/1`);

    expect(window.location.assign).not.toHaveBeenCalled();
  });
});
