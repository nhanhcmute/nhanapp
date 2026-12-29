import { calculateDistance, calculateShippingFee } from './shippingUtils';

test('base fee by method, unknown method falls back to standard', () => {
  expect(calculateShippingFee()).toBe(20000);
  expect(calculateShippingFee('express')).toBe(50000);
  expect(calculateShippingFee('drone')).toBe(20000);
});

test('free shipping from the threshold', () => {
  expect(calculateShippingFee('express', { totalAmount: 500000 })).toBe(0);
});

test('extra fee for distance over 5 km and weight over 2 kg', () => {
  expect(calculateShippingFee('standard', { distance: 5, weight: 2 })).toBe(20000);
  expect(calculateShippingFee('standard', { distance: 8, weight: 4 })).toBe(36000);
  expect(calculateShippingFee('express', { distance: 6, weight: 3 })).toBe(65000);
});

test('distance between coordinates', () => {
  expect(calculateDistance(10, 106, 10, 106)).toBe(0);
  expect(calculateDistance(10, 106, 11, 106)).toBeCloseTo(111.19, 1);
});
