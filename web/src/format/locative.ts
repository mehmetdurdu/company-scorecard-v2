/**
 * The Turkish locative suffix ("-da / -de / -ta / -te") after a month name or a year, with the apostrophe of a proper
 * noun or a number: "Ocak'ta", "Nisan'da", "Eylül'de", "2026'da", "2027'de", "2030'da" (spec 0007, S-2, S-12; plan A-4).
 * The vowel follows the last vowel as it is read; "t" follows a voiceless last sound (f, s, t, k, ç, ş, h, p).
 */

const back = new Set(['a', 'ı', 'o', 'u']);
const front = new Set(['e', 'i', 'ö', 'ü']);
const voiceless = new Set(['f', 's', 't', 'k', 'ç', 'ş', 'h', 'p']);

/** A number's last word as it is read aloud: 2026 → "altı", 2030 → "otuz", 2000 → "bin", 0 → "sıfır". */
function lastSpokenWord(n: number): string {
  const ones = ['', 'bir', 'iki', 'üç', 'dört', 'beş', 'altı', 'yedi', 'sekiz', 'dokuz'];
  const tens = ['', 'on', 'yirmi', 'otuz', 'kırk', 'elli', 'altmış', 'yetmiş', 'seksen', 'doksan'];
  if (n === 0) return 'sıfır';
  if (n % 10 !== 0) return ones[n % 10] ?? '';
  if (n % 100 !== 0) return tens[(n % 100) / 10] ?? '';
  if (n % 1000 !== 0) return 'yüz';
  if (n % 1_000_000 !== 0) return 'bin';
  return 'milyon';
}

function suffixFor(spoken: string): string {
  const word = spoken.toLocaleLowerCase('tr-TR');
  const vowels = [...word].filter((c) => back.has(c) || front.has(c));
  const vowel = back.has(vowels.at(-1) ?? 'a') ? 'a' : 'e';
  const consonant = voiceless.has(word.at(-1) ?? '') ? 't' : 'd';
  return `${consonant}${vowel}`;
}

/** "Aralık" → "Aralık'ta"; "2026" → "2026'da". */
export function locative(word: string): string {
  const spoken = /^\d+$/.test(word) ? lastSpokenWord(Number(word)) : word;
  return `${word}'${suffixFor(spoken)}`;
}
