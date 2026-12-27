import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyTargets, problem, sampleTargets, server, token } from '../test/handlers';
import { renderApp } from '../test/render';
import type { SaveTargetsInput, Targets } from './api';

const field = (name: string) => screen.getByRole<HTMLInputElement>('textbox', { name });

/**
 * Records every PUT body; answers with `answer` (default: like the server — the saved values in a new version, which
 * the next read returns too).
 */
function captureSaves(answer?: (body: SaveTargetsInput) => Response | Promise<Response>) {
  const bodies: SaveTargetsInput[] = [];
  let saved: Targets | null = null;
  server.use(
    http.get('*/api/targets', () => HttpResponse.json(saved ?? sampleTargets())),
    http.put('*/api/targets', async ({ request }) => {
      const body = (await request.json()) as SaveTargetsInput;
      bodies.push(body);
      if (answer) return answer(body);
      const base = sampleTargets();
      saved = {
        ...base,
        version: 6,
        months: base.months.map((m, i) => ({ ...m, target: body.months[i] ?? null })),
      };
      return HttpResponse.json(saved);
    }),
  );
  return bodies;
}

describe('TargetsPage', () => {
  beforeEach(() => server.use(http.post('*/api/auth/refresh', () => token())));

  it("S-1: the year, 12 month fields, last year's actuals, quarter rows with the difference, the year row", async () => {
    renderApp('/hedefler');

    expect(await screen.findByRole('heading', { name: 'Hedefler' })).toBeInTheDocument();
    // VERIFY 0006 L-1: the subtitle says what BR-7 says.
    expect(screen.getByText(/çeyrek = elle hedef ya da ayların toplamı/)).toBeInTheDocument();
    const years = screen.getByRole('group', { name: 'Yıl' });
    expect(within(years).getByRole('button', { name: '2026' })).toHaveAttribute('aria-pressed', 'true');
    expect(
      within(years)
        .getAllByRole('button')
        .map((b) => b.textContent),
    ).toEqual(['2025', '2026', '2027']);
    expect(field('Ocak 2026 hedefi')).toHaveValue('80.000,00');
    expect(field('Kasım 2026 hedefi')).toHaveValue('70.000,00');
    expect(field('Q4 2026 elle çeyrek hedefi')).toHaveValue('240.000,00');
    expect(field('Q1 2026 elle çeyrek hedefi')).toHaveValue('');
    expect(screen.getByRole('columnheader', { name: '2025 GERÇEKLEŞEN' })).toBeInTheDocument();
    expect(screen.getByRole('row', { name: /Aralık/ })).toHaveTextContent('₺71.666,66');
    expect(screen.getByText('Aylar toplamı ₺230.000 · fark ₺10.000')).toBeInTheDocument();
    expect(screen.getByRole('row', { name: /2026 hedefi/ })).toHaveTextContent('₺960.000');
    // VERIFY 0006 M-1: each amount sits in its column — the quarter's target under HEDEF, last year's actual under
    // "2025 GERÇEKLEŞEN" (the quarter's and the year's totals of the months).
    const [q4Target, q4LastYear] = within(screen.getByRole('row', { name: /^Q4 hedefi/ })).getAllByRole(
      'cell',
    );
    expect(q4Target).toHaveTextContent('hedef ₺240.000');
    expect(q4LastYear).toHaveTextContent('₺71.666,66');
    expect(q4LastYear).not.toHaveTextContent('240.000');
    const [, q1LastYear] = within(screen.getByRole('row', { name: /^Q1 hedefi/ })).getAllByRole('cell');
    expect(q1LastYear).toHaveTextContent('₺0');
    const [yearTarget, yearLastYear] = within(screen.getByRole('row', { name: /2026 hedefi/ })).getAllByRole(
      'cell',
    );
    expect(yearTarget).toHaveTextContent('₺960.000');
    expect(yearLastYear).toHaveTextContent('₺71.666,66');
    const [, decemberLastYear] = within(screen.getByRole('row', { name: /^Aralık/ })).getAllByRole('cell');
    expect(decemberLastYear).toHaveTextContent('₺71.666,66');
    // G1: only the period changed after its first entry carries the mark.
    expect(screen.getAllByRole('button', { name: /değişti, tarihçeyi göster/ })).toHaveLength(1);
    expect(
      screen.getByRole('button', { name: 'Kasım 2026 hedefi değişti, tarihçeyi göster' }),
    ).toBeInTheDocument();
  });

  it("VERIFY 0006 L-1: an empty month means no target, an empty manual quarter means the months' total", async () => {
    renderApp('/hedefler');

    expect(await screen.findByRole('heading', { name: 'Hedefler' })).toBeInTheDocument();
    expect(field('Ocak 2026 hedefi')).toHaveAttribute('placeholder', 'hedef yok');
    expect(field('Q1 2026 elle çeyrek hedefi')).toHaveAttribute('placeholder', 'aylar toplamı');
    expect(field('Q4 2026 elle çeyrek hedefi')).toHaveAttribute('placeholder', 'aylar toplamı');
  });

  it("VERIFY 0006 M-1: last year's quarter and year totals add up to the kuruş", async () => {
    const base = sampleTargets();
    server.use(
      http.get('*/api/targets', () =>
        HttpResponse.json({
          ...base,
          months: base.months.map((m, i) => ({
            ...m,
            lastYearActual: i < 3 ? ['0.10', '0.20', '1000000.05'][i] : '0.00',
          })),
        }),
      ),
    );
    renderApp('/hedefler');

    const row = await screen.findByRole('row', { name: /^Q1 hedefi/ });
    expect(within(row).getAllByRole('cell')[1]).toHaveTextContent('₺1.000.000,35');
    const year = screen.getByRole('row', { name: /2026 hedefi/ });
    expect(within(year).getAllByRole('cell')[1]).toHaveTextContent('₺1.000.000,35');
  });

  it('A-2: saves every field at once — thousands separators read, an empty field sent as null, bad text as typed', async () => {
    const bodies = captureSaves();
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.clear(await screen.findByRole('textbox', { name: 'Ocak 2026 hedefi' }));
    await user.clear(field('Aralık 2026 hedefi'));
    await user.type(field('Aralık 2026 hedefi'), '1.250.000,50');
    await user.clear(field('Şubat 2026 hedefi'));
    await user.type(field('Şubat 2026 hedefi'), '0');
    await user.clear(field('Mayıs 2026 hedefi'));
    await user.type(field('Mayıs 2026 hedefi'), '-0,01');
    await user.click(screen.getByRole('button', { name: 'Hedefleri kaydet' }));

    await waitFor(() => expect(bodies).toHaveLength(1));
    expect(bodies[0]?.year).toBe(2026);
    expect(bodies[0]?.version).toBe(5);
    expect(bodies[0]?.months[0]).toBeNull(); // cleared: no target
    expect(bodies[0]?.months[1]).toBe('0'); // ₺0 is a target
    expect(bodies[0]?.months[11]).toBe('1250000.50');
    expect(bodies[0]?.months[2]).toBe('80000.00');
    expect(bodies[0]?.months[4]).toBe('-0.01'); // review 0006 L-1: a negative tr-TR amount is read, the server says why
    expect(bodies[0]?.quarters).toEqual([null, null, null, '240000.00']);
    expect(await screen.findByDisplayValue('1.250.000,50')).toBeInTheDocument();
  });

  it('S-3: field errors under their fields, in one answer; bad text goes to the server as typed', async () => {
    const bodies = captureSaves(() =>
      problem(400, 'validation', 'Girilen bilgiler geçersiz.', {
        'months[2]': ['Hedef bir sayı olmalı.'],
        'months[3]': ["Hedef ₺0'dan küçük olamaz."],
        'quarters[0]': ['Hedef en fazla iki ondalık hane içerebilir.'],
      }),
    );
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.clear(await screen.findByRole('textbox', { name: 'Mart 2026 hedefi' }));
    await user.type(field('Mart 2026 hedefi'), 'doksan bin');
    await user.clear(field('Nisan 2026 hedefi'));
    await user.type(field('Nisan 2026 hedefi'), '-5.000');
    await user.type(field('Q1 2026 elle çeyrek hedefi'), '10,555');
    await user.click(screen.getByRole('button', { name: 'Hedefleri kaydet' }));

    expect(await screen.findByText('Hedef bir sayı olmalı.')).toBeInTheDocument();
    expect(bodies[0]?.months[2]).toBe('doksan bin');
    expect(bodies[0]?.months[3]).toBe('-5000'); // R-02 (b), MehmetDurdu25, 2026-12-27: a negative tr-TR amount is read (L-1)
    expect(bodies[0]?.quarters[0]).toBe('10.555');
    expect(field('Mart 2026 hedefi')).toHaveAttribute('aria-invalid', 'true');
    expect(field('Mart 2026 hedefi')).toHaveAccessibleDescription('Hedef bir sayı olmalı.');
    expect(field('Nisan 2026 hedefi')).toHaveAccessibleDescription("Hedef ₺0'dan küçük olamaz.");
    expect(field('Q1 2026 elle çeyrek hedefi')).toHaveAccessibleDescription(
      'Hedef en fazla iki ondalık hane içerebilir.',
    );
    expect(field('Ocak 2026 hedefi')).toHaveAttribute('aria-invalid', 'false');
    expect(field('Mart 2026 hedefi')).toHaveValue('doksan bin'); // what was typed stays
  });

  it('S-2: while saving, the fields and buttons are disabled', async () => {
    captureSaves(() => new Promise(() => {}));
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.click(await screen.findByRole('button', { name: 'Hedefleri kaydet' }));

    expect(await screen.findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(field('Ocak 2026 hedefi')).toBeDisabled();
    expect(field('Q4 2026 elle çeyrek hedefi')).toBeDisabled();
  });

  it('"Vazgeç" drops the unsaved changes and sends nothing', async () => {
    const bodies = captureSaves();
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.clear(await screen.findByRole('textbox', { name: 'Ocak 2026 hedefi' }));
    await user.type(field('Ocak 2026 hedefi'), '5');
    await user.click(screen.getByRole('button', { name: 'Vazgeç' }));

    expect(field('Ocak 2026 hedefi')).toHaveValue('80.000,00');
    expect(bodies).toHaveLength(0);
  });

  it('choosing another year loads it; an empty year shows empty fields', async () => {
    const asked: (string | null)[] = [];
    server.use(
      http.get('*/api/targets', ({ request }) => {
        const year = new URL(request.url).searchParams.get('year');
        asked.push(year);
        return HttpResponse.json(year === '2027' ? emptyTargets(2027) : sampleTargets());
      }),
    );
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.click(await screen.findByRole('button', { name: '2027' }));

    expect(await screen.findByRole('textbox', { name: 'Ocak 2027 hedefi' })).toHaveValue('');
    expect(screen.getByRole('button', { name: '2027' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('row', { name: /2027 hedefi/ })).toHaveTextContent('—');
    expect(asked).toEqual([null, '2027']);
  });

  it('S-5: a conflict says so; "Güncel hali göster" brings the latest values', async () => {
    let latest = false;
    captureSaves(() => {
      latest = true;
      return problem(
        409,
        'target/conflict',
        'Hedefler siz bakarken değişti. Güncel hali görüp yeniden deneyin.',
      );
    });
    server.use(
      http.get('*/api/targets', () =>
        HttpResponse.json(
          latest
            ? sampleTargets({
                version: 9,
                months: sampleTargets().months.map((m) => ({ ...m, target: '85000.00' })),
              })
            : sampleTargets(),
        ),
      ),
    );
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.clear(await screen.findByRole('textbox', { name: 'Ocak 2026 hedefi' }));
    await user.type(field('Ocak 2026 hedefi'), '1');
    await user.click(screen.getByRole('button', { name: 'Hedefleri kaydet' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Hedefler siz bakarken değişti.');
    await user.click(within(alert).getByRole('button', { name: 'Güncel hali göster' }));

    await waitFor(() => expect(field('Ocak 2026 hedefi')).toHaveValue('85.000,00'));
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('S-4: the mark opens the history newest first; Escape closes it and the focus returns to the mark', async () => {
    const user = userEvent.setup();
    renderApp('/hedefler');

    const mark = await screen.findByRole('button', { name: 'Kasım 2026 hedefi değişti, tarihçeyi göster' });
    await user.click(mark);

    const dialog = screen.getByRole('dialog', { name: 'Kasım 2026 hedefi tarihçesi' });
    const entries = within(dialog).getAllByRole('listitem');
    expect(entries).toHaveLength(2);
    expect(entries[0]).toHaveTextContent('₺80.000 → ₺70.000');
    expect(entries[0]).toHaveTextContent('GEÇMİŞ DÖNEM DÜZELTMESİ');
    expect(entries[0]).toHaveTextContent('20.12.2026 14:05 · Selim Boreas');
    expect(entries[1]).toHaveTextContent('— → ₺80.000');
    expect(entries[1]).toHaveTextContent('(ilk giriş)');
    expect(entries[1]).not.toHaveTextContent('GEÇMİŞ DÖNEM DÜZELTMESİ');
    expect(within(dialog).getByRole('button', { name: 'Kapat' })).toHaveFocus();

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(mark).toHaveFocus();
  });

  it('"Kapat" closes the history', async () => {
    const user = userEvent.setup();
    renderApp('/hedefler');

    await user.click(
      await screen.findByRole('button', { name: 'Kasım 2026 hedefi değişti, tarihçeyi göster' }),
    );
    await user.click(screen.getByRole('button', { name: 'Kapat' }));

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it("keyboard: the months in order, then the quarter's manual target", async () => {
    const user = userEvent.setup();
    renderApp('/hedefler');

    (await screen.findByRole('textbox', { name: 'Ocak 2026 hedefi' })).focus();
    await user.tab();
    expect(field('Şubat 2026 hedefi')).toHaveFocus();
    await user.tab();
    expect(field('Mart 2026 hedefi')).toHaveFocus();
    await user.tab();
    expect(field('Q1 2026 elle çeyrek hedefi')).toHaveFocus();
    await user.tab();
    expect(field('Nisan 2026 hedefi')).toHaveFocus();
  });

  it('shows a loading state, and a failed load offers "Tekrar dene"', async () => {
    let fail = true;
    server.use(
      http.get('*/api/targets', () =>
        fail ? new HttpResponse(null, { status: 500 }) : HttpResponse.json(sampleTargets()),
      ),
    );
    const user = userEvent.setup();
    renderApp('/hedefler');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Hedefler yüklenemedi');
    fail = false;
    await user.click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByRole('textbox', { name: 'Ocak 2026 hedefi' })).toHaveValue('80.000,00');
  });

  it('shows "Hedefler yükleniyor…" while loading', async () => {
    server.use(http.get('*/api/targets', () => new Promise(() => {})));
    renderApp('/hedefler');

    expect(await screen.findByRole('status')).toHaveTextContent('Hedefler yükleniyor…');
  });
});
