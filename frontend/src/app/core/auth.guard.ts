import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanMatchFn = () => {
  const auth = inject(AuthService);
  return auth.loggedIn || inject(Router).parseUrl('/');
};

export function roleGuard(role: 'Admin' | 'Teacher' | 'Student'): CanMatchFn {
  return () => {
    const router = inject(Router);
    const actual = inject(AuthService).user?.role;
    return actual === role || router.parseUrl(actual ? `/${actual.toLowerCase()}` : '/');
  };
}
