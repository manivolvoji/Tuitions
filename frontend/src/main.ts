import 'zone.js';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app/app.component';
import { authInterceptor } from './app/core/auth.interceptor';
import { authGuard, roleGuard } from './app/core/auth.guard';
bootstrapApplication(AppComponent, { providers: [provideHttpClient(withInterceptors([authInterceptor])), provideRouter([
  { path: '', component: AppComponent },
  { path: 'login', component: AppComponent },
  { path: 'reset-password', component: AppComponent },
  { path: 'admin', component: AppComponent, canMatch: [authGuard, roleGuard('Admin')] },
  { path: 'teacher', component: AppComponent, canMatch: [authGuard, roleGuard('Teacher')] },
  { path: 'student', component: AppComponent, canMatch: [authGuard, roleGuard('Student')] },
  { path: '**', redirectTo: '' }
])] }).catch(err => console.error(err));

