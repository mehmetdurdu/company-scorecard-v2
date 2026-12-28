import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { expenseCategories, problem, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const openDialog = async () => {
  server.use(http.post('*/api/auth/refresh', () => token()));
  renderApp('/giderler');
  const user = userEvent.setup();
  const trigger = await screen.findByRole('button', { name: 'Kategoriler' });
  await user.click(trigger);
  const dialog = screen.getByRole('dialog', { name: 'Kategoriler' });
  await within(dialog).findByText('Kira');
  return { user, dialog, trigger };
};

describe('CategoriesDialog (spec 0007, S-6)', () => {
  it('lists each category with its usage; "Sil" only on an unused one', async () => {
    const { dialog } = await openDialog();

    const items = within(dialog).getAllByRole('listitem');
    expect(items.map((li) => li.querySelector('span')?.textContent)).toEqual([
      'Diğer · kullanılmıyor',
      'Kira · 3 giderde',
      'Maaş · 3 giderde',
      'Ofis · 1 giderde',
      'Pazarlama · 1 giderde',
      'Yazılım · 3 giderde',
    ]);
    expect(within(dialog).getByRole('button', { name: 'Diğer kategorisini sil' })).toBeInTheDocument();
    expect(within(dialog).queryByRole('button', { name: 'Kira kategorisini sil' })).not.toBeInTheDocument();
    expect(
      within(dialog).getByRole('button', { name: 'Kira kategorisini yeniden adlandır' }),
    ).toBeInTheDocument();
  });

  it("adds a category; the list shows the server's answer", async () => {
    let sent: unknown = null;
    server.use(
      http.post('*/api/expense-categories', async ({ request }) => {
        sent = await request.json();
        const window = expenseCategories();
        return HttpResponse.json({
          ...window,
          categories: [...window.categories, { id: 'cat-seyahat', version: 1, name: 'Seyahat', usage: 0 }],
        });
      }),
    );
    const { user, dialog } = await openDialog();

    await user.type(within(dialog).getByLabelText('Yeni kategori'), 'Seyahat');
    await user.click(within(dialog).getByRole('button', { name: 'Ekle' }));

    expect(await within(dialog).findByText('Seyahat')).toBeInTheDocument();
    expect(sent).toEqual({ name: 'Seyahat' });
    expect(within(dialog).getByLabelText('Yeni kategori')).toHaveValue('');
  });

  it('a duplicate name is refused under the field: "Bu adla bir kategori zaten var."', async () => {
    server.use(
      http.post('*/api/expense-categories', () =>
        problem(400, 'expense-category/duplicate', 'Geçersiz alanlar.', {
          name: ['Bu adla bir kategori zaten var.'],
        }),
      ),
    );
    const { user, dialog } = await openDialog();

    const input = within(dialog).getByLabelText('Yeni kategori');
    await user.type(input, 'kira');
    await user.click(within(dialog).getByRole('button', { name: 'Ekle' }));

    await waitFor(() => expect(input).toHaveAttribute('aria-invalid', 'true'));
    expect(input).toHaveAccessibleDescription('Bu adla bir kategori zaten var.');
  });

  it('the 50-category limit is said in the window', async () => {
    server.use(
      http.post('*/api/expense-categories', () =>
        problem(422, 'expense-category/limit', 'Kurum başına en çok 50 kategori olur.'),
      ),
    );
    const { user, dialog } = await openDialog();

    await user.type(within(dialog).getByLabelText('Yeni kategori'), 'Elli birinci');
    await user.click(within(dialog).getByRole('button', { name: 'Ekle' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent(
      'Kurum başına en çok 50 kategori olur.',
    );
  });

  it('renames in place with the version; Escape closes the rename, the focus returns to its button', async () => {
    let sent: unknown = null;
    server.use(
      http.put('*/api/expense-categories/:id', async ({ request, params }) => {
        sent = { id: params.id, ...((await request.json()) as object) };
        const window = expenseCategories();
        return HttpResponse.json({
          ...window,
          categories: window.categories.map((c) =>
            c.id === 'cat-kira' ? { ...c, version: 2, name: 'Ofis kirası' } : c,
          ),
        });
      }),
    );
    const { user, dialog } = await openDialog();

    const renameButton = within(dialog).getByRole('button', { name: 'Kira kategorisini yeniden adlandır' });
    await user.click(renameButton);
    const input = within(dialog).getByLabelText('Kira — yeni ad');
    expect(input).toHaveFocus();
    expect(input).toHaveValue('Kira');
    await user.keyboard('{Escape}');
    expect(within(dialog).queryByLabelText('Kira — yeni ad')).not.toBeInTheDocument();
    expect(screen.getByRole('dialog', { name: 'Kategoriler' })).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Kira kategorisini yeniden adlandır' })).toHaveFocus();

    await user.click(within(dialog).getByRole('button', { name: 'Kira kategorisini yeniden adlandır' }));
    const again = within(dialog).getByLabelText('Kira — yeni ad');
    await user.clear(again);
    await user.type(again, 'Ofis kirası');
    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    expect(await within(dialog).findByText('Ofis kirası')).toBeInTheDocument();
    expect(sent).toEqual({ id: 'cat-kira', version: 1, name: 'Ofis kirası' });
  });

  it('deletes an unused category with the version', async () => {
    let sent: unknown = null;
    server.use(
      http.delete('*/api/expense-categories/:id', async ({ request, params }) => {
        sent = { id: params.id, ...((await request.json()) as object) };
        const window = expenseCategories();
        return HttpResponse.json({
          ...window,
          categories: window.categories.filter((c) => c.id !== 'cat-diger'),
        });
      }),
    );
    const { user, dialog } = await openDialog();

    await user.click(within(dialog).getByRole('button', { name: 'Diğer kategorisini sil' }));

    await waitFor(() => expect(within(dialog).queryByText('Diğer')).not.toBeInTheDocument());
    expect(sent).toEqual({ id: 'cat-diger', version: 1 });
  });

  it('a category used meanwhile is not deleted: the refusal is said', async () => {
    server.use(
      http.delete('*/api/expense-categories/:id', () =>
        problem(422, 'expense-category/in-use', 'Kullanılan kategori silinemez.'),
      ),
    );
    const { user, dialog } = await openDialog();

    await user.click(within(dialog).getByRole('button', { name: 'Diğer kategorisini sil' }));

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Kullanılan kategori silinemez.');
  });

  it('"Kapat" and Escape close the window; the focus returns to "Kategoriler"', async () => {
    const { user, dialog, trigger } = await openDialog();

    expect(within(dialog).getByRole('button', { name: 'Kapat' })).toHaveFocus();
    await user.click(within(dialog).getByRole('button', { name: 'Kapat' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    await waitFor(() => expect(trigger).toHaveFocus());

    await user.keyboard('{Enter}');
    expect(await screen.findByRole('dialog', { name: 'Kategoriler' })).toBeInTheDocument();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    await waitFor(() => expect(trigger).toHaveFocus());
  });
});
