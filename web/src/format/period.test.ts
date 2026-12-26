import { addMonths, formatPeriod, periodOf, periodRange, planPeriods } from './period';

describe('period', () => {
  it.each([
    ['2026-10', 'Ekim 2026'],
    ['2027-01', 'Ocak 2027'],
    ['2000-01', 'Ocak 2000'],
    ['2026-12', 'Aralık 2026'],
    ['2026-13', '2026-13'],
    ['x', 'x'],
  ])('formatPeriod(%s) → %s', (period, text) => expect(formatPeriod(period)).toBe(text));

  it('adds months across the year (Kasım → Aralık → Ocak)', () => {
    expect(addMonths('2026-11', 1)).toBe('2026-12');
    expect(addMonths('2026-11', 2)).toBe('2027-01');
    expect(addMonths('2027-01', -1)).toBe('2026-12');
    expect(addMonths('2026-12', 120)).toBe('2036-12');
  });

  it('a date belongs to its month', () => expect(periodOf('2026-12-20')).toBe('2026-12'));

  it('lists a range in order, both ends included', () =>
    expect(periodRange('2026-11', '2027-02')).toEqual(['2026-11', '2026-12', '2027-01', '2027-02']));

  it('a plan reaches from Ocak 2000 to the start month + 120', () => {
    const periods = planPeriods('2026-12-20');
    expect(periods[0]).toBe('2000-01');
    expect(periods.at(-1)).toBe('2036-12');
    expect(periods).toHaveLength(37 * 12); // 2000-01 … 2036-12
  });
});
