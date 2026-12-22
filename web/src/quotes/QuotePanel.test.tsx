import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { QuoteDetail } from './api';
import { emptyScorecard, problem, quoteDetail, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const showQuote = (detail: QuoteDetail) =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json(emptyScorecard)),
    http.get('*/api/quotes/:id', () => HttpResponse.json(detail)),
  );

const panel = async () => screen.findByRole('region', { name: /ayrıntısı$/ });

describe('QuotePanel', () => {
  it('S-1: the revision chain, current version marked, validity and owner', async () => {
    showQuote(quoteDetail());
    renderApp('/teklifler');
    const region = await panel();

    const items = within(region).getAllByRole('listitem');
    expect(items.map((li) => li.querySelector('.rev-label')?.textContent)).toEqual(['R0', 'R1', 'R2']);
    expect(items[2]).toHaveTextContent('₺1.840.000 · Ödeme 3 taksit');
    expect(items[2]).toHaveTextContent('26.11.2026 · geçerli sürüm');
    expect(region).toHaveTextContent('Geçerlilik: 04.01.2027');
    expect(region).toHaveTextContent('Sorumlu: Selim Boreas');
  });

  it('S-7: adds a revision with the version it was based on; a non-number is refused locally', async () => {
    let sent: unknown = null;
    showQuote(quoteDetail());
    server.use(
      http.post('*/api/quotes/:id/revisions', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(
          quoteDetail({ version: 8, currentRevision: 'R3', currentAmount: '1800000.00' }),
        );
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Revizyon ekle' }));
    const form = within(region).getByRole('form', { name: 'Revizyon ekle' });
    expect(form).toHaveTextContent('Yeni sürüm: R3 · geçerli R2 ₺1.840.000');
    await user.type(within(form).getByLabelText('Tutar (KDV hariç, ₺)'), 'abc');
    await user.click(within(form).getByRole('button', { name: 'Revizyonu ekle' }));
    expect(within(form).getByRole('alert')).toHaveTextContent('Tutar bir sayı olmalı (ör. 380.000).');
    expect(within(form).getByLabelText('Tutar (KDV hariç, ₺)')).toHaveAttribute('aria-invalid', 'true');
    expect(sent).toBeNull();

    await user.clear(within(form).getByLabelText('Tutar (KDV hariç, ₺)'));
    await user.type(within(form).getByLabelText('Tutar (KDV hariç, ₺)'), '1.800.000');
    await user.type(within(form).getByLabelText('Kapsam notu'), 'Garanti 12 ay');
    await user.click(within(form).getByRole('button', { name: 'Revizyonu ekle' }));

    await screen.findByRole('region', { name: /ayrıntısı$/ });
    expect(sent).toEqual({ version: 7, amount: '1800000', scopeNote: 'Garanti 12 ay' });
  });

  it('S-7: a server field error appears under the field', async () => {
    showQuote(quoteDetail());
    server.use(
      http.post('*/api/quotes/:id/revisions', () =>
        problem(400, 'validation', 'Girdi doğrulanamadı.', {
          amount: ['Tutar en fazla 999.999.999.999 olabilir.'],
        }),
      ),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Revizyon ekle' }));
    await user.type(within(region).getByLabelText('Tutar (KDV hariç, ₺)'), '1.000.000.000.000');
    await user.click(within(region).getByRole('button', { name: 'Revizyonu ekle' }));

    expect(await within(region).findByText('Tutar en fazla 999.999.999.999 olabilir.')).toBeInTheDocument();
  });

  it('S-8: "Kaybedildi" requires a reason; the reason is sent', async () => {
    let sent: unknown = null;
    showQuote(quoteDetail());
    server.use(
      http.post('*/api/quotes/:id/transitions', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(
          quoteDetail({ status: 'Lost', lossReason: 'Competitor', canEdit: false, canReassign: false }),
        );
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Sonuçlandır' }));
    await user.click(within(region).getByLabelText('Kaybedildi'));
    await user.click(within(region).getByRole('button', { name: 'Sonucu kaydet' }));
    expect(within(region).getByRole('alert')).toHaveTextContent('Kaybedilen teklif için neden seçin.');
    expect(sent).toBeNull();

    await user.selectOptions(within(region).getByLabelText(/Kayıp nedeni/), 'Competitor');
    await user.click(within(region).getByRole('button', { name: 'Sonucu kaydet' }));

    expect(await within(await panel()).findByText('KAYBEDİLDİ · rakip')).toBeInTheDocument();
    expect(sent).toEqual({ version: 7, action: 'Lose', lossReason: 'Competitor' });
  });

  it('S-8: "Kazanıldı" shows "İş açılışı bekliyor"; "Vazgeçildi" asks first', async () => {
    showQuote(quoteDetail({ status: 'Won', canEdit: false, canReassign: false }));
    renderApp('/teklifler');

    const region = await panel();
    expect(region).toHaveTextContent(
      'İş açılışı bekliyor. Sözleşme tutarı son sürümün tutarı: ₺1.840.000 (R2).',
    );
  });

  it('S-8: abandoning asks for confirmation before it is sent', async () => {
    let sent: unknown = null;
    showQuote(
      quoteDetail({ status: 'Draft', revisions: quoteDetail().revisions.slice(0, 1), currentRevision: 'R0' }),
    );
    server.use(
      http.post('*/api/quotes/:id/transitions', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(quoteDetail({ status: 'Abandoned', canEdit: false, canReassign: false }));
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Sonuçlandır' }));
    expect(within(region).queryByLabelText('Kazanıldı')).not.toBeInTheDocument(); // a draft can only be abandoned
    await user.click(within(region).getByRole('button', { name: 'Sonucu kaydet' }));
    const dialog = within(region).getByRole('alertdialog');
    expect(dialog).toHaveTextContent(
      "TKF-2026-003'den vazgeçilsin mi? Kazanma oranına girmez; geri alınamaz.",
    );
    expect(sent).toBeNull();
    await user.click(within(dialog).getByRole('button', { name: 'Vazgeçildi olarak kapat' }));

    expect(await within(await panel()).findByText('VAZGEÇİLDİ')).toBeInTheDocument();
    expect(sent).toEqual({ version: 7, action: 'Abandon', lossReason: null });
  });

  it('S-9: a conflict says so and "Güncel hali göster" reloads the quote', async () => {
    let loads = 0;
    showQuote(quoteDetail());
    server.use(
      http.get('*/api/quotes/:id', () => {
        loads += 1;
        return HttpResponse.json(loads > 1 ? quoteDetail({ version: 9 }) : quoteDetail());
      }),
      http.post('*/api/quotes/:id/transitions', () =>
        problem(409, 'quote/conflict', 'Bu teklif siz bakarken değişti. Güncel hali görüp yeniden deneyin.'),
      ),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Gönder' }));
    const alert = await within(region).findByRole('alert');
    expect(alert).toHaveTextContent('Bu teklif siz bakarken değişti.');
    expect(within(region).queryByRole('group', { name: 'Teklif eylemleri' })).not.toBeInTheDocument();
    await user.click(within(alert).getByRole('button', { name: 'Güncel hali göster' }));

    expect(await screen.findByText(/geçerli sürüm/)).toBeInTheDocument();
    expect(loads).toBeGreaterThanOrEqual(2);
    expect(within(await panel()).queryByRole('alert')).not.toBeInTheDocument();
  });

  it.each([
    [
      "Finance (or another Sales user's quote)",
      quoteDetail({ canEdit: false, canReassign: false }),
      'Bu teklifi yalnız sorumlusu ve sahip değiştirebilir.',
    ],
    [
      'a final quote',
      quoteDetail({ status: 'Lost', lossReason: 'Price', canEdit: false, canReassign: false }),
      'Teklif sonuçlanmış, değiştirilemez.',
    ],
  ])('S-10: read-only for %s — no action buttons', async (_, detail, note) => {
    showQuote(detail);
    renderApp('/teklifler');
    const region = await panel();

    expect(within(region).queryByRole('group', { name: 'Teklif eylemleri' })).not.toBeInTheDocument();
    expect(within(region).queryByRole('button', { name: 'Sorumluyu değiştir' })).not.toBeInTheDocument();
    expect(region).toHaveTextContent(note);
  });

  it('the Owner changes the responsible user with the version it saw', async () => {
    let sent: unknown = null;
    showQuote(quoteDetail());
    server.use(
      http.put('*/api/quotes/:id/owner', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(
          quoteDetail({ version: 8, ownerUserId: 'u-sales', ownerName: 'Aslı Demir' }),
        );
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.selectOptions(await within(region).findByLabelText(/Sorumlu:/), 'Aslı Demir');
    await user.click(within(region).getByRole('button', { name: 'Sorumluyu değiştir' }));

    expect(await within(await panel()).findByText(/Sorumlu: Aslı Demir/)).toBeInTheDocument();
    expect(sent).toEqual({ version: 7, ownerUserId: 'u-sales' });
  });
});
