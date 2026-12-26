import { formatDate, formatTry, formatTryInput, parseTryInput, possessive } from './money';

describe('money', () => {
  it.each([
    ['1840000.00', '₺1.840.000'],
    ['129750.50', '₺129.750,50'],
    ['999999999999.00', '₺999.999.999.999'],
    ['1.00', '₺1'],
    ['0.05', '₺0,05'],
    ['0', '₺0'],
    ['1234567.8', '₺1.234.567,80'],
  ])('formats %s as %s (tr-TR, no float)', (amount, expected) => {
    expect(formatTry(amount)).toBe(expected);
  });

  it.each([
    ['1.250.000', '1250000'],
    ['1.250.000,50', '1250000.50'],
    ['380000', '380000'],
    ['10,5', '10.5'],
    ['10.55', '10.55'],
    ['₺ 2.400', '2400'],
    ['999.999.999.999', '999999999999'],
  ])('reads "%s" as %s', (text, expected) => {
    expect(parseTryInput(text)).toBe(expected);
  });

  it.each(['', 'abc', 'yüz bin', '1,2,3', '1.25.000', '12a', '1.250,'])('rejects "%s"', (text) => {
    expect(parseTryInput(text)).toBeNull();
  });

  it('keeps every kuruş of a large amount: parse then format is lossless', () => {
    expect(formatTry(parseTryInput('999.999.999.999,99') ?? '')).toBe('₺999.999.999.999,99');
  });

  it('formats dates without the browser time zone', () => {
    expect(formatDate('2027-01-19')).toBe('19.01.2027');
  });

  it.each([
    [0, "0'ı"],
    [1, "1'i"],
    [2, "2'si"],
    [3, "3'ü"],
    [6, "6'sı"],
    [9, "9'u"],
    [10, "10'u"],
    [40, "40'ı"],
    [100, "100'ü"],
    [1000, "1000'i"],
  ])('possessive %i → %s', (n, expected) => {
    expect(possessive(n)).toBe(expected);
  });

  it.each([
    ['95000.00', '95.000,00'],
    ['129166.7', '129.166,70'],
    ['999999999999.99', '999.999.999.999,99'],
    ['0.01', '0,01'],
    ['abc', 'abc'],
  ])('formatTryInput(%s) → %s, read back without loss', (amount, text) => {
    expect(formatTryInput(amount)).toBe(text);
    if (amount !== 'abc') expect(Number(parseTryInput(text))).toBe(Number(amount));
  });
});
