import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from './auth';

/** Chặn mọi đường dẫn khi chưa đăng nhập, đưa về /dang-nhap kèm chỗ đang định mở để quay lại đúng chỗ. */
export const authGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(Auth);
  const router = inject(Router);

  const current = auth.state() ?? (await auth.load());
  if (current.needsSetup || !current.user) {
    return router.createUrlTree(['/dang-nhap'], { queryParams: { tiep: state.url } });
  }
  return true;
};
