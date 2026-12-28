import { ADMIN_STATUS_OPTIONS, mapOrderStatus, toOrderStatusEnum } from './orderStatus';

test('converts numeric status to the enum name', () => {
  expect(toOrderStatusEnum(3)).toBe('PROCESSING');
  expect(toOrderStatusEnum('6')).toBe('CANCELLED');
  expect(toOrderStatusEnum(99)).toBe('99');
  expect(toOrderStatusEnum('PAID')).toBe('PAID');
});

test('shows the Vietnamese label', () => {
  expect(mapOrderStatus('SHIPPING')).toBe('Chờ giao hàng');
  expect(mapOrderStatus(5)).toBe('Hoàn thành');
  expect(mapOrderStatus('LẠ')).toBe('LẠ');
});

test('admin options only contain enum values', () => {
  ADMIN_STATUS_OPTIONS.forEach((o) => expect(toOrderStatusEnum(o.value)).toBe(o.value));
});
