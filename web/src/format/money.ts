/**
 * Money on the client is parsing and display only (AD-6): amounts arrive as decimal strings
 * ("1840000.00") and leave as decimal strings; no float ever touches them, no sum is made here.
 */

const DECIMAL = /^(-?)(\d+)(?:\.(\d{1,2}))?$/;

const groupThousands = (digits: string) => digits.replace(/\B(?=(\d{3})+(?!\d))/g, '.');

/** "1840000.00" → "₺1.840.000"; "129750.50" → "₺129.750,50" (tr-TR, kuruş only when present). */
export function formatTry(amount: string): string {
  const match = DECIMAL.exec(amount.trim());
  if (!match) return amount;
  const [, sign = '', whole = '0', fraction = ''] = match;
  const cents = fraction.padEnd(2, '0');
  const integer = groupThousands(whole.replace(/^0+(?=\d)/, ''));
  return `${sign}₺${integer}${cents === '00' ? '' : `,${cents}`}`;
}

/**
 * An amount from the API as an editable field shows it (tr-TR, always two decimals): "95000.00" → "95.000,00",
 * "129166.7" → "129.166,70". `parseTryInput` reads it back to the same decimal string.
 */
export function formatTryInput(amount: string): string {
  const match = DECIMAL.exec(amount.trim());
  if (!match) return amount;
  const [, sign = '', whole = '0', fraction = ''] = match;
  return `${sign}${groupThousands(whole.replace(/^0+(?=\d)/, ''))},${fraction.padEnd(2, '0')}`;
}

/**
 * What the user typed (tr-TR) → a decimal string for the API, or null when it is not a number.
 * "1.250.000" → "1250000"; "1.250.000,50" → "1250000.50"; "380000" → "380000"; "10,5" → "10.5".
 * Range and decimal places are the server's rules (field errors); this only reads the number.
 */
export function parseTryInput(text: string): string | null {
  const value = text.trim().replace(/\s|₺/g, '');
  if (value === '') return null;
  if (value.includes(',')) {
    const [whole = '', fraction = '', extra] = value.split(',');
    if (extra !== undefined || !/^\d{1,3}(\.\d{3})*$|^\d+$/.test(whole) || !/^\d+$/.test(fraction))
      return null;
    return `${whole.replaceAll('.', '')}.${fraction}`;
  }
  if (/^\d{1,3}(\.\d{3})+$/.test(value)) return value.replaceAll('.', '');
  if (/^\d+(\.\d{1,2})?$/.test(value)) return value;
  return null;
}

/** "2027-01-19" → "19.01.2027" (no Date object: no browser time zone involved). */
export function formatDate(isoDate: string): string {
  const [year, month, day] = isoDate.split('-');
  return day && month && year ? `${day}.${month}.${year}` : isoDate;
}

/** Turkish possessive suffix after a number: 1'i, 2'si, 3'ü, 6'sı, 9'u, 10'u, 40'ı, 100'ü, 1000'i. */
export function possessive(n: number): string {
  const ones: Record<number, string> = {
    1: 'i',
    2: 'si',
    3: 'ü',
    4: 'ü',
    5: 'i',
    6: 'sı',
    7: 'si',
    8: 'i',
    9: 'u',
  };
  const tens: Record<number, string> = {
    1: 'u',
    2: 'si',
    3: 'u',
    4: 'ı',
    5: 'si',
    6: 'ı',
    7: 'i',
    8: 'i',
    9: 'ı',
  };
  if (n === 0) return `${n}'ı`;
  if (n % 10 !== 0) return `${n}'${ones[n % 10]}`;
  if (n % 100 !== 0) return `${n}'${tens[(n % 100) / 10]}`;
  return `${n}'${n % 1000 === 0 ? 'i' : 'ü'}`;
}
