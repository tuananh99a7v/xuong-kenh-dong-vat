import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Auth } from './auth';

/** 401 giữa chừng (phiên hết hạn, hay bị người khác khóa) thì đưa về trang đăng nhập, giữ nguyên bản nháp
 * đang có trong bộ nhớ vì đây chỉ là điều hướng trong ứng dụng, không tải lại trang. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const router = inject(Router);
  const auth = inject(Auth);

  if (request.url.startsWith('/api/auth/')) return next(request);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !router.url.startsWith('/dang-nhap')) {
        auth.state.set({ needsSetup: false, user: null });
        void router.navigate(['/dang-nhap'], { queryParams: { tiep: router.url } });
      }
      return throwError(() => error);
    }),
  );
};
