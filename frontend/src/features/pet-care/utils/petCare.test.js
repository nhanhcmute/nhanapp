import { hasPassed, isoAfterDays, todayIso } from '../data/constants';
import { breedInput, breedName, formatAge, formatWeight } from './format';
import { classifyQuestion } from './triage';

const t = (key, vars) => (vars ? `${key}:${vars.n}` : key);
const pick = (value) => value?.vi;

beforeEach(() => {
  // 2026-11-28 20:30 UTC = 2026-11-29 03:30 giờ Việt Nam
  jest.useFakeTimers().setSystemTime(new Date('2026-11-28T20:30:00Z'));
});

afterEach(() => jest.useRealTimers());

describe('clinic time (UTC+7)', () => {
  test('today follows Vietnam, not UTC', () => {
    expect(todayIso()).toBe('2026-11-29');
    expect(isoAfterDays(2)).toBe('2026-12-01');
  });

  test('hasPassed compares date and time', () => {
    expect(hasPassed('2026-11-29', '03:30')).toBe(true);
    expect(hasPassed('2026-11-29', '08:00')).toBe(false);
    expect(hasPassed('2026-11-28', '17:00')).toBe(true);
  });
});

describe('formatAge', () => {
  test.each([
    ['2026-11-20', 'petCare.underOneMonth'],
    ['2026-10-01', 'petCare.monthOne:1'],
    ['2026-03-01', 'petCare.months:8'],
    ['2025-11-28', 'petCare.yearOne:1'],
    ['2022-01-01', 'petCare.years:4'],
  ])('born %s', (birthDate, expected) => {
    expect(formatAge({ birthDate, age: 99 }, t)).toBe(expected);
  });

  test('falls back to the stored age of old profiles', () => {
    expect(formatAge({ age: 4 }, t)).toBe('petCare.years:4');
    expect(formatAge({ age: 0 }, t)).toBe('petCare.underOneYear');
    expect(formatAge({ age: null }, t)).toBe('petCare.unknown');
  });
});

describe('empty values', () => {
  test('weight 0 is unknown', () => {
    expect(formatWeight(0, t)).toBe('petCare.unknown');
    expect(formatWeight(5.2, t)).toBe('5.2 kg');
  });

  test('blank or legacy breed is shown as unknown but not prefilled', () => {
    const legacy = { breed: { vi: 'Chưa xác định' } };
    expect(breedInput(legacy, pick)).toBe('');
    expect(breedName(legacy, pick, t)).toBe('petCare.unknownBreed');
    expect(breedName({ breed: { vi: 'Poodle' } }, pick, t)).toBe('Poodle');
  });
});

describe('offline triage', () => {
  test.each([
    ['Bé bị co giật', 'emergency'],
    ['my cat is not breathing', 'emergency'],
    ['bé bị nôn', 'digestion'],
    ['bé bỏ ăn', 'appetite'],
    ['lịch tiêm phòng', 'vaccine'],
    ['bé rất ngoan', 'general'],
  ])('%s -> %s', (question, key) => {
    expect(classifyQuestion(question)).toBe(key);
  });
});
