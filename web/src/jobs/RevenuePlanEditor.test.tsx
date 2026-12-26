import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { delay, http, HttpResponse } from 'msw';
import { formatTry } from '../format/money';
import type { Role } from '../scorecard/useScorecard';
import { emptyScorecard, jobDetail, planLine, problem, samplePlan, server, token } from '../test/handlers';
import { renderApp } from '../test/render';
import type { JobDetail, PlanLineInput, RevenuePlanPreview } from './api';

const contract = '285000.00';
const cents = (amount: string) => Math.round(Number(amount) * 100);
const decimal = (c: number) => (c / 100).toFixed(2);

/**
 * The server's judgement, as a fake: the real rules live in the API (AD-6), this only answers like it.
 * A line amount that is not a number, or 0, is a line error; the total is compared with the contract amount.
 */
function judge(lines: PlanLineInput[]): RevenuePlanPreview {
  const errors: Record<string, string[]> = {};
  let total = 0;
  lines.forEach((line, i) => {
    if (!/^\d+(\.\d{1,2})?$/.test(line.amount)) errors[`lines[${i}].amount`] = ['Tutar bir sayı olmalı.'];
    else if (cents(line.amount) === 0) errors[`lines[${i}].amount`] = ['Satır tutarı en az ₺0,01 olmalı.'];
    else total += cents(line.amount);
  });
  const difference = total - cents(contract);
  return {
    lines: lines.map((l) => ({ period: l.period, amount: l.amount })),
    total: decimal(total),
    difference: decimal(difference),
    equal: difference === 0 && Object.keys(errors).length === 0,
    message:
      difference === 0
        ? null
        : `Satırların toplamı sözleşme tutarından ${formatTry(decimal(Math.abs(difference)))} ${difference > 0 ? 'fazla' : 'eksik'}.`,
    errors,
    remaining: contract, // no collected line in these plans (spec 0005)
  };
}

const threeOf285 = (first: string, second: string, third: string): RevenuePlanPreview => ({
  ...judge([
    { period: first, amount: '95000.00' },
    { period: second, amount: '95000.00' },
    { period: third, amount: '95000.00' },
  ]),
});

type Sent = { previews: unknown[]; saved: unknown };

function world(detail: JobDetail, role: Role = 'Owner', saved?: () => Response | Promise<Response>) {
  const sent: Sent = { previews: [], saved: null };
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    http.get('*/api/jobs/:id', () => HttpResponse.json(detail)),
    http.post('*/api/jobs/:id/revenue-plan/preview', async ({ request }) => {
      const body = (await request.json()) as { lines?: PlanLineInput[]; installments?: number | null };
      sent.previews.push(body);
      if (body.lines) return HttpResponse.json(judge(body.lines));
      if (body.installments !== undefined && body.installments !== null && body.installments > 120)
        return problem(400, 'validation', 'Doğrulama hatası.', {
          installments: ['Taksit sayısı 2 ile 120 arasında olmalı.'],
        });
      return HttpResponse.json(threeOf285('2026-11', '2026-12', '2027-01'));
    }),
    http.put('*/api/jobs/:id/revenue-plan', async ({ request }) => {
      sent.saved = await request.json();
      if (saved) return saved();
      const written = jobDetail({
        contractAmount: contract,
        hasRevenuePlan: true,
        revenuePlan: samplePlan(),
        version: 12,
      });
      server.use(http.get('*/api/jobs/:id', () => HttpResponse.json(written)));
      return HttpResponse.json(written);
    }),
  );
  return sent;
}

const noPlan = () => jobDetail({ contractAmount: contract });
const withPlan = () =>
  jobDetail({ contractAmount: contract, hasRevenuePlan: true, revenuePlan: samplePlan() });

const openEditor = async (button: 'Gelir planı kur' | 'Planı düzenle' = 'Gelir planı kur') => {
  const user = userEvent.setup();
  const region = await screen.findByRole('region', { name: /ayrıntısı$/ }, { timeout: 3000 });
  await user.click(within(region).getByRole('button', { name: button }));
  const editor = screen.getByRole('form', { name: /^(Gelir planı kur|Planı düzenle) — İŞ-004/ });
  return { user, editor: within(editor) };
};

const save = (editor: ReturnType<typeof within>) => editor.getByRole('button', { name: 'Planı kaydet' });
const total = (editor: ReturnType<typeof within>) => editor.getByRole('status');

describe('RevenuePlanEditor', () => {
  it('S-3: N eşit taksit — the server makes the lines, the total is equal, the plan is saved with its version', async () => {
    const sent = world(noPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor();

    expect(save(editor)).toBeDisabled();
    await user.click(editor.getByRole('radio', { name: 'N eşit taksit' }));
    await user.type(editor.getByLabelText('Taksit sayısı (2–120)'), '3');
    await user.selectOptions(editor.getByLabelText('İlk dönem'), '2026-11');
    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));

    expect(await editor.findByLabelText('3. satır tutarı')).toHaveValue('95.000,00');
    expect(editor.getByLabelText('1. satır dönemi')).toHaveDisplayValue('Kasım 2026');
    expect(editor.getByLabelText('3. satır dönemi')).toHaveDisplayValue('Ocak 2027');
    expect(total(editor)).toHaveTextContent('Toplam ₺285.000Sözleşme tutarına eşit');
    expect(sent.previews).toEqual([
      { template: 'EqualInstallments', installments: 3, firstPeriod: '2026-11' },
    ]);
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    const region = await screen.findByRole('region', { name: 'Gelir planı' });
    expect(region).toHaveTextContent('Gelir planı · 3 eşit taksit');
    expect(sent.saved).toEqual({
      version: 11,
      template: 'EqualInstallments',
      installments: 3,
      firstPeriod: '2026-11',
      lines: [
        { period: '2026-11', amount: '95000.00' },
        { period: '2026-12', amount: '95000.00' },
        { period: '2027-01', amount: '95000.00' },
      ],
    });
    expect(screen.queryByText('Gelir planı kurulmadı.')).not.toBeInTheDocument();
  });

  it('S-3 elle: one line with the whole amount; add, edit, remove, the same period twice; the server judges every change', async () => {
    const sent = world(noPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor();

    await user.click(editor.getByRole('radio', { name: 'Elle' }));
    expect(editor.getByLabelText('1. satır dönemi')).toHaveDisplayValue('Kasım 2026');
    expect(editor.getByLabelText('1. satır tutarı')).toHaveValue('285.000,00');
    await waitFor(() => expect(total(editor)).toHaveTextContent('Sözleşme tutarına eşit'));

    await user.click(editor.getByRole('button', { name: '+ Satır ekle' }));
    await user.click(editor.getByRole('button', { name: '+ Satır ekle' }));
    expect(editor.getByLabelText('2. satır dönemi')).toHaveDisplayValue('Aralık 2026');
    await user.selectOptions(editor.getByLabelText('3. satır dönemi'), '2026-11');
    await user.clear(editor.getByLabelText('1. satır tutarı'));
    await user.type(editor.getByLabelText('1. satır tutarı'), '185.000');
    await user.type(editor.getByLabelText('2. satır tutarı'), '50000');
    await user.type(editor.getByLabelText('3. satır tutarı'), '50.000,00');
    await user.click(editor.getByRole('button', { name: '+ Satır ekle' }));
    await user.click(editor.getByRole('button', { name: '4. satırı sil' }));

    await waitFor(() => expect(total(editor)).toHaveTextContent('Toplam ₺285.000Sözleşme tutarına eşit'));
    await waitFor(() => expect(save(editor)).toBeEnabled());
    await user.click(save(editor));

    await screen.findByRole('region', { name: 'Gelir planı' });
    expect(sent.saved).toEqual({
      version: 11,
      template: 'Manual',
      installments: null,
      firstPeriod: null,
      lines: [
        { period: '2026-11', amount: '185000' },
        { period: '2026-12', amount: '50000' },
        { period: '2026-11', amount: '50000.00' },
      ],
    });
    // Debounced: the server is asked about settled lines, not about every keystroke.
    expect(sent.previews.length).toBeLessThan(10);
  });

  it('S-4: the total is off — the server\'s difference is shown and "Planı kaydet" stays disabled', async () => {
    world(withPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.clear(editor.getByLabelText('1. satır tutarı'));
    await user.type(editor.getByLabelText('1. satır tutarı'), '100.000');

    expect(save(editor)).toBeDisabled(); // at once: the old answer no longer counts
    await waitFor(() =>
      expect(total(editor)).toHaveTextContent(
        'Toplam ₺290.000 · Satırların toplamı sözleşme tutarından ₺5.000 fazla.',
      ),
    );
    expect(save(editor)).toBeDisabled();

    await user.clear(editor.getByLabelText('1. satır tutarı'));
    await user.type(editor.getByLabelText('1. satır tutarı'), '94.999,99');
    await waitFor(() => expect(total(editor)).toHaveTextContent('₺0,01 eksik.'));
    expect(save(editor)).toBeDisabled();
  });

  it('S-5: re-applying the template asks first; "Vazgeç" keeps the lines, "Yeniden oluştur" replaces them', async () => {
    world(withPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await user.clear(editor.getByLabelText('1. satır tutarı'));
    await user.type(editor.getByLabelText('1. satır tutarı'), '1');

    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));
    const dialog = editor.getByRole('alertdialog', { name: 'Satırlar yeniden oluşturulsun mu?' });
    expect(dialog).toHaveTextContent('Editördeki 3 satır silinip seçilen şablonla yeniden oluşturulur.');
    expect(within(dialog).getByRole('button', { name: 'Yeniden oluştur' })).toHaveFocus();
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeç' }));
    expect(editor.getByLabelText('1. satır tutarı')).toHaveValue('1');

    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));
    await user.keyboard('{Escape}');
    expect(editor.queryByRole('alertdialog')).not.toBeInTheDocument();

    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));
    await user.click(editor.getByRole('button', { name: 'Yeniden oluştur' }));
    await waitFor(() => expect(editor.getByLabelText('1. satır tutarı')).toHaveValue('95.000,00'));
  });

  it('S-6: line and field errors from the server sit under their field', async () => {
    world(noPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor();

    await user.click(editor.getByRole('radio', { name: 'N eşit taksit' }));
    await user.type(editor.getByLabelText('Taksit sayısı (2–120)'), '150');
    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));
    const installments = editor.getByLabelText('Taksit sayısı (2–120)');
    expect(await editor.findByText('Taksit sayısı 2 ile 120 arasında olmalı.')).toBeInTheDocument();
    expect(installments).toHaveAttribute('aria-invalid', 'true');
    expect(installments).toHaveAccessibleDescription('Taksit sayısı 2 ile 120 arasında olmalı.');

    await user.click(editor.getByRole('radio', { name: 'Elle' }));
    await user.click(editor.getByRole('button', { name: '+ Satır ekle' }));
    await user.type(editor.getByLabelText('2. satır tutarı'), '0');
    const amount = editor.getByLabelText('2. satır tutarı');
    await waitFor(() => expect(amount).toHaveAccessibleDescription('Satır tutarı en az ₺0,01 olmalı.'));
    expect(amount).toHaveAttribute('aria-invalid', 'true');
    expect(save(editor)).toBeDisabled();
  });

  it('S-7: the job changed meanwhile — "Bu iş siz bakarken değişti", then the latest plan', async () => {
    world(withPlan(), 'Owner', () => problem(409, 'job/conflict', 'Bu iş siz bakarken değişti.'));
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    const alert = await editor.findByRole('alert');
    expect(alert).toHaveTextContent('Bu iş siz bakarken değişti. Plan kaydedilmedi.');
    await user.click(within(alert).getByRole('button', { name: 'Güncel hali göster' }));
    expect(screen.queryByRole('form', { name: /Planı düzenle/ })).not.toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Gelir planı' })).toBeInTheDocument();
  });

  it('S-9: no right — "Bu işlem için yetkiniz yok. Gelir planı değişmedi."', async () => {
    world(withPlan(), 'Finance', () => problem(403, 'forbidden', 'Bu işlem için yetkiniz yok.'));
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    expect(await editor.findByRole('alert')).toHaveTextContent(
      'Bu işlem için yetkiniz yok. Gelir planı değişmedi.',
    );
    expect(save(editor)).toBeDisabled();
  });

  it('S-10: the job was closed while editing — "İş sonuçlanmış, değiştirilemez."', async () => {
    world(withPlan(), 'Owner', () => problem(422, 'job/closed', 'İş sonuçlanmış, değiştirilemez.'));
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    expect(await editor.findByRole('alert')).toHaveTextContent(
      'İş sonuçlanmış, değiştirilemez. Plan kaydedilmedi.',
    );
    expect(save(editor)).toBeDisabled();
  });

  it('S-3 kaydediliyor: while saving, the buttons are disabled', async () => {
    world(withPlan(), 'Owner', async () => {
      await delay('infinite');
      return HttpResponse.json(null);
    });
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    expect(await editor.findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
    expect(editor.getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(editor.getByRole('button', { name: '+ Satır ekle' })).toBeDisabled();
  });

  it('"Vazgeç" closes the editor and changes nothing', async () => {
    const sent = world(withPlan());
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');

    await user.click(editor.getByRole('button', { name: 'Vazgeç' }));

    expect(screen.queryByRole('form', { name: /Planı düzenle/ })).not.toBeInTheDocument();
    expect(sent.saved).toBeNull();
  });
});

describe('RevenuePlanEditor — tahsil edilmiş satırlar (spec 0005, S-6)', () => {
  /** Ekim collected (₺95.000); Kasım and Aralık pending. */
  const collected = () =>
    jobDetail({
      contractAmount: contract,
      startDate: '2026-10-01',
      hasRevenuePlan: true,
      canCollect: true,
      revenuePlan: samplePlan({
        template: 'Manual',
        installments: null,
        firstPeriod: null,
        lines: [
          planLine({ id: 'l-1', period: '2026-10', collectedOn: '2026-10-30' }),
          planLine({ id: 'l-2', period: '2026-11', overdue: true }),
          planLine({ id: 'l-3', period: '2026-12' }),
        ],
        collected: '95000.00',
        overdue: '95000.00',
        remaining: '190000.00',
      }),
    });

  /** The server plans the remaining ₺190.000: 2 × ₺63.333,33 + ₺63.333,34 (BR-9 on what is left). */
  const onRemaining = (sent: { previews: unknown[] }) =>
    server.use(
      http.post('*/api/jobs/:id/revenue-plan/preview', async ({ request }) => {
        const body = (await request.json()) as { lines?: PlanLineInput[] };
        sent.previews.push(body);
        if (body.lines) return HttpResponse.json(judge(body.lines));
        return HttpResponse.json({
          lines: [
            { period: '2027-01', amount: '63333.33' },
            { period: '2027-02', amount: '63333.33' },
            { period: '2027-03', amount: '63333.34' },
          ],
          total: '285000.00',
          difference: '0.00',
          equal: true,
          message: null,
          errors: {},
          remaining: '190000.00',
        } satisfies RevenuePlanPreview);
      }),
    );

  it("a collected line is read-only and cannot be removed; the remaining amount is the server's", async () => {
    world(collected());
    renderApp('/isler');
    const { editor } = await openEditor('Planı düzenle');

    const lockedRow = editor.getByRole('group', { name: '1. satır, tahsil edildi' });
    expect(lockedRow).toHaveTextContent('Ekim 2026₺95.000TAHSİL EDİLDİ');
    expect(within(lockedRow).queryByRole('button')).not.toBeInTheDocument();
    expect(within(lockedRow).queryByRole('textbox')).not.toBeInTheDocument();
    expect(editor.queryByLabelText('1. satır tutarı')).not.toBeInTheDocument();
    expect(editor.queryByRole('button', { name: '1. satırı sil' })).not.toBeInTheDocument();
    expect(editor.getByLabelText('2. satır tutarı')).toHaveValue('95.000,00');
    expect(editor.getByText(/^Tahsil edilen ₺95\.000/)).toHaveTextContent(
      'Tahsil edilen ₺95.000 · dağıtılacak kalan ₺190.000',
    );
    await waitFor(() => expect(save(editor)).toBeEnabled());
  });

  it('a template plans the rest: the collected line stays first, unchanged, and goes back with its id', async () => {
    const sent = world(collected());
    onRemaining(sent);
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');

    await user.click(editor.getByRole('radio', { name: 'N eşit taksit' }));
    expect(
      editor.getByText('Şablon kalan tutara uygulanır; tahsil edilmiş satırlar değişmez.'),
    ).toBeInTheDocument();
    await user.type(editor.getByLabelText('Taksit sayısı (2–120)'), '3');
    await user.selectOptions(editor.getByLabelText('İlk dönem'), '2027-01');
    await user.click(editor.getByRole('button', { name: 'Satırları oluştur' }));
    const confirm = editor.getByRole('alertdialog', { name: 'Satırlar yeniden oluşturulsun mu?' });
    expect(confirm).toHaveTextContent(
      'Editördeki 2 satır silinip seçilen şablonla yeniden oluşturulur. Tahsil edilmiş satırlar olduğu gibi kalır.',
    );
    await user.click(within(confirm).getByRole('button', { name: 'Yeniden oluştur' }));

    expect(await editor.findByLabelText('4. satır tutarı')).toHaveValue('63.333,34');
    expect(editor.getByRole('group', { name: '1. satır, tahsil edildi' })).toHaveTextContent(
      'Ekim 2026₺95.000',
    );
    expect(editor.getByLabelText('2. satır tutarı')).toHaveValue('63.333,33');
    expect(sent.previews).toContainEqual({
      template: 'EqualInstallments',
      installments: 3,
      firstPeriod: '2027-01',
    });
    await waitFor(() => expect(save(editor)).toBeEnabled());
    await user.click(save(editor));

    await waitFor(() =>
      expect(sent.saved).toEqual({
        version: 11,
        template: 'EqualInstallments',
        installments: 3,
        firstPeriod: '2027-01',
        lines: [
          { period: '2026-10', amount: '95000.00', id: 'l-1' },
          { period: '2027-01', amount: '63333.33' },
          { period: '2027-02', amount: '63333.33' },
          { period: '2027-03', amount: '63333.34' },
        ],
      }),
    );
  });

  it('a save that touches a collected line is refused by the server: "Tahsil edilmiş satır değiştirilemez."', async () => {
    world(collected(), 'Owner', () =>
      problem(422, 'job/collected-line-locked', 'Tahsil edilmiş satır değiştirilemez.'),
    );
    renderApp('/isler');
    const { user, editor } = await openEditor('Planı düzenle');
    await waitFor(() => expect(save(editor)).toBeEnabled());

    await user.click(save(editor));

    expect(await editor.findByRole('alert')).toHaveTextContent('Tahsil edilmiş satır değiştirilemez.');
  });
});
