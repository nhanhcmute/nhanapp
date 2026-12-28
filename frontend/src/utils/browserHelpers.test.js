import { confirmDialog, registerConfirmHost } from './confirm';
import { getPetTypeHint, rememberPetType } from './petPreference';

test('remembers only dog or cat', () => {
  localStorage.clear();
  rememberPetType('Cả hai');
  expect(getPetTypeHint()).toBeUndefined();
  rememberPetType('Mèo');
  expect(getPetTypeHint()).toBe('Mèo');
});

test('uses the mounted confirm host, window.confirm otherwise', async () => {
  const unregister = registerConfirmHost(({ message }) => Promise.resolve(message === 'ok'));
  await expect(confirmDialog('ok')).resolves.toBe(true);
  unregister();
  window.confirm = jest.fn(() => false);
  await expect(confirmDialog('ok')).resolves.toBe(false);
  expect(window.confirm).toHaveBeenCalledWith('ok');
});
