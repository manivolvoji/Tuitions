import { HttpInterceptorFn } from '@angular/common/http';
import { catchError, switchMap, throwError } from 'rxjs';
import { inject } from '@angular/core';
import { AuthService } from './auth.service';
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth=inject(AuthService);
  const token = localStorage.getItem('tuition-token');
  const authorized=token?req.clone({setHeaders:{Authorization:`Bearer ${token}`}}):req;
  return next(authorized).pipe(catchError(error=>{
    if(error.status!==401||req.url.includes('/api/auth/'))return throwError(()=>error);
    try{return auth.refreshSession().pipe(switchMap(session=>next(req.clone({setHeaders:{Authorization:`Bearer ${session.data.token}`}}))),catchError(refreshError=>{auth.logout(false);return throwError(()=>refreshError);}));}
    catch{return throwError(()=>error);}
  }));
};
