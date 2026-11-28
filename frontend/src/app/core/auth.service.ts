import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, finalize, shareReplay, tap } from 'rxjs';
export interface SignedInUser { id:number; email:string; firstName:string; lastName:string; role:'Admin'|'Teacher'|'Student'; }
interface LoginReply { success:boolean; data:{token:string; expiresAt:string; refreshToken:string; refreshTokenExpiresAt:string; user:SignedInUser}; }
@Injectable({providedIn:'root'})
export class AuthService {
  private http=inject(HttpClient); private base='http://localhost:5080/api'; private refreshRequest:Observable<LoginReply>|null=null;
  login(email:string,password:string):Observable<LoginReply>{return this.http.post<LoginReply>(`${this.base}/auth/login`,{email,password}).pipe(tap(r=>this.saveSession(r)));}
  refreshSession():Observable<LoginReply>{const refreshToken=localStorage.getItem('tuition-refresh-token');if(!refreshToken)throw new Error('No refresh token is available.');if(!this.refreshRequest){this.refreshRequest=this.http.post<LoginReply>(`${this.base}/auth/refresh-token`,{refreshToken}).pipe(tap(r=>this.saveSession(r)),finalize(()=>this.refreshRequest=null),shareReplay({bufferSize:1,refCount:false}));}return this.refreshRequest;}
  private saveSession(reply:LoginReply):void{localStorage.setItem('tuition-token',reply.data.token);localStorage.setItem('tuition-refresh-token',reply.data.refreshToken);localStorage.setItem('tuition-user',JSON.stringify(reply.data.user));}
  get user():SignedInUser|null {const v=localStorage.getItem('tuition-user');return v?JSON.parse(v) as SignedInUser:null;}
  get loggedIn():boolean{return !!localStorage.getItem('tuition-token');}
  logout(revokeServer=true):void{const refreshToken=localStorage.getItem('tuition-refresh-token');if(revokeServer&&refreshToken)this.http.post(`${this.base}/auth/logout`,{refreshToken}).subscribe({error:()=>{}});localStorage.removeItem('tuition-token');localStorage.removeItem('tuition-refresh-token');localStorage.removeItem('tuition-user');}
}
