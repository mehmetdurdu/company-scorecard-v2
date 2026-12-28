import { locative } from './locative';
import { monthNames } from './period';

describe('locative (spec 0007, plan A-4)', () => {
  it.each([
    ['Ocak', "Ocak'ta"],
    ['Şubat', "Şubat'ta"],
    ['Mart', "Mart'ta"],
    ['Nisan', "Nisan'da"],
    ['Mayıs', "Mayıs'ta"],
    ['Haziran', "Haziran'da"],
    ['Temmuz', "Temmuz'da"],
    ['Ağustos', "Ağustos'ta"],
    ['Eylül', "Eylül'de"],
    ['Ekim', "Ekim'de"],
    ['Kasım', "Kasım'da"],
    ['Aralık', "Aralık'ta"],
  ])('%s → %s', (month, expected) => expect(locative(month)).toBe(expected));

  it('covers all twelve months', () => expect(monthNames).toHaveLength(12));

  it.each([
    ['2000', "2000'de"],
    ['2001', "2001'de"],
    ['2003', "2003'te"],
    ['2004', "2004'te"],
    ['2005', "2005'te"],
    ['2006', "2006'da"],
    ['2009', "2009'da"],
    ['2010', "2010'da"],
    ['2020', "2020'de"],
    ['2026', "2026'da"],
    ['2027', "2027'de"],
    ['2028', "2028'de"],
    ['2030', "2030'da"],
    ['2040', "2040'ta"],
    ['2060', "2060'ta"],
    ['2070', "2070'te"],
    ['2100', "2100'de"],
  ])('%s → %s', (year, expected) => expect(locative(year)).toBe(expected));
});
