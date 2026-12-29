import { getImageSrc, getPetImageSrc, getProductImageSrc } from './imageUtils';

test('falls back to the default image', () => {
  expect(getImageSrc(null)).toBe('/default-product.jpg');
  expect(getImageSrc(123)).toBe('/default-product.jpg');
  expect(getProductImageSrc(null)).toBe('/default-product.jpg');
  expect(getPetImageSrc(null)).toBe('/placeholder-pet.jpg');
});

test('keeps URLs, data URIs and absolute paths', () => {
  ['https://a.vn/x.jpg', 'data:image/png;base64,AAA', '/x.png'].forEach((v) => expect(getImageSrc(v)).toBe(v));
});

test('adds a mime prefix to raw base64', () => {
  expect(getImageSrc('iVBORw0KGgo' + 'A'.repeat(60))).toMatch(/^data:image\/png;base64,/);
  expect(getImageSrc('R0lGOD' + 'A'.repeat(60))).toMatch(/^data:image\/gif;base64,/);
});

test('looks up imported assets and object fields', () => {
  expect(getImageSrc('cat.png', { 'cat.png': '/static/cat.hash.png' })).toBe('/static/cat.hash.png');
  expect(getProductImageSrc({ Image: '/p.png' })).toBe('/p.png');
  expect(getPetImageSrc({ imageData: '/pet.png' })).toBe('/pet.png');
});
