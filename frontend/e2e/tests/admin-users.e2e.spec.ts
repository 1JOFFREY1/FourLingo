import {
  test,
  expect,
  createConfirmedStudent,
  loginViaApi,
  setUserRoleInDb,
  apiGet,
  apiPatch,
} from '../fixtures/auth';

test.describe('Админка: пользователи, роли и права доступа (TC-ADM-UI-01, TC-ADM-UI-03)', () => {
  test('TC-ADM-UI-01: гость редиректится на /login, студент видит «Недостаточно прав» и не видит меню админки', async ({
    guestPage,
    studentPage,
  }) => {
    await guestPage.goto('/admin/users');
    await expect(guestPage).toHaveURL(/\/login/, { timeout: 15000 });

    const nav = studentPage.getByRole('navigation', { name: 'Основная навигация' });
    await expect(nav.getByRole('link', { name: 'Пользователи' })).toHaveCount(0);
    await expect(nav.getByRole('link', { name: 'Админка' })).toHaveCount(0);
    await expect(nav.getByRole('link', { name: 'Статистика' })).toHaveCount(0);

    await studentPage.goto('/admin/users');
    await expect(studentPage.getByText('Недостаточно прав')).toBeVisible({ timeout: 15000 });
  });

  test('TC-ADM-UI-03: валидация границ page/pageSize, пустая страница за пределами и смена роли с диалогом', async ({
    adminPage,
    request,
  }) => {
    const targetStudent = await createConfirmedStudent(request, 'qa_role_target');

    await adminPage.goto('/admin/users');
    await expect(adminPage.locator('h1')).toHaveText('Пользователи', { timeout: 15000 });
    await expect(adminPage.getByText(/Всего пользователей:/i)).toBeVisible({ timeout: 15000 });

    let networkRequests = 0;
    adminPage.on('request', (req) => {
      if (req.url().includes('/api/v1/admin/users?')) {
        networkRequests++;
      }
    });

    await adminPage.locator('#users-page-input').fill('0');
    await adminPage.locator('#users-page-input').blur();
    await adminPage.locator('#users-pagesize-input').fill('101');
    await adminPage.locator('#users-pagesize-input').blur();
    await adminPage.getByRole('button', { name: 'Показать' }).click();

    await expect(adminPage.getByText('Номер страницы должен быть не меньше 1.')).toBeVisible();
    await expect(adminPage.getByText('Размер страницы должен быть от 1 до 100.')).toBeVisible();
    expect(networkRequests).toBe(0);

    await adminPage.locator('#users-page-input').fill('9999');
    await adminPage.locator('#users-page-input').blur();
    await adminPage.locator('#users-pagesize-input').fill('20');
    await adminPage.locator('#users-pagesize-input').blur();
    await adminPage.getByRole('button', { name: 'Показать' }).click();

    await expect(adminPage.getByText('На этой странице никого нет')).toBeVisible({ timeout: 15000 });
    await expect(adminPage.getByText(/всего записей:\s*\d+/i)).toBeVisible();

    await adminPage.goto(`/admin/users/${targetStudent.userId}`);
    await expect(adminPage.locator('[data-testid="user-current-role"]')).toHaveText('Student', { timeout: 15000 });

    await adminPage.locator('#user-role-select').selectOption('Admin');
    await adminPage.getByRole('button', { name: 'Сохранить роль' }).click();

    await expect(adminPage.getByText('Назначить администратором?')).toBeVisible();
    await adminPage.getByRole('button', { name: 'Подтвердить назначение Admin' }).click();

    await expect(adminPage.locator('[data-testid="user-current-role"]')).toHaveText('Admin', { timeout: 15000 });
    await expect(adminPage.getByText('Роль пользователя сохранена: Admin.')).toBeVisible();

    await adminPage.getByRole('button', { name: 'Сохранить роль' }).click();
    await expect(adminPage.getByText('Роль пользователя сохранена: Admin.')).toBeVisible({ timeout: 15000 });

    await adminPage.locator('#user-role-select').selectOption('Student');
    await adminPage.getByRole('button', { name: 'Сохранить роль' }).click();
    await expect(adminPage.locator('[data-testid="user-current-role"]')).toHaveText('Student', { timeout: 15000 });
  });

  test('TC-ADM-UI-03 (last_admin): попытка снять роль с последнего администратора возвращает 409 и сохраняет Admin', async ({
    browser,
    request,
  }) => {
    const soloAdmin = await createConfirmedStudent(request, 'qa_solo_admin');
    setUserRoleInDb(soloAdmin.email, 'Admin');

    const context = await browser.newContext();
    const page = await context.newPage();

    try {
      await loginViaApi(page, soloAdmin.email, soloAdmin.password);

      const demotedOthers: string[] = [];
      let currentPage = 1;
      while (true) {
        const body = await apiGet<{
          items: Array<{ id: string; email: string; role: string }>;
          totalCount: number;
        }>(page, `/admin/users?page=${currentPage}&pageSize=100`);

        if (body.items.length === 0) {
          break;
        }

        for (const u of body.items) {
          if (u.role === 'Admin' && u.email.toLowerCase() !== soloAdmin.email.toLowerCase()) {
            try {
              await apiPatch(page, `/admin/users/${u.id}/role`, { role: 'Student' });
              demotedOthers.push(u.id);
            } catch {
              // Пропускаем, если это последний системный администратор
            }
          }
        }

        if (currentPage * 100 >= body.totalCount) {
          break;
        }
        currentPage++;
      }

      try {
        await page.goto(`/admin/users/${soloAdmin.userId}`);
        await expect(page.locator('[data-testid="user-current-role"]')).toHaveText('Admin', { timeout: 15000 });

        await page.locator('#user-role-select').selectOption('Student');
        await page.getByRole('button', { name: 'Сохранить роль' }).click();

        await expect(page.getByText('Нельзя снять роль с последнего администратора.')).toBeVisible({ timeout: 15000 });
        await expect(page.locator('[data-testid="user-current-role"]')).toHaveText('Admin');
      } finally {
        for (const otherId of demotedOthers) {
          await apiPatch(page, `/admin/users/${otherId}/role`, { role: 'Admin' });
        }
      }
    } finally {
      await context.close();
    }
  });
});
