import {expect,it,vi} from 'vitest';
import {User} from 'oidc-client-ts';
import {auth} from './auth';
it('OIDC tokenları yalnızca bellekte; PKCE callback ve kendiliğinden yenileme açık',async()=>{
 localStorage.clear();
 sessionStorage.clear();
 vi.stubGlobal(
  'fetch',
  vi.fn(async()=>new Response(JSON.stringify({authority:'https://localhost:8443/realms/ERP-demo',clientId:'erp-web'})))
 );
 const manager=await auth();
 expect(manager.settings.response_type).toBe('code');
 expect(manager.settings.disablePKCE).toBe(false);
 expect(manager.settings.automaticSilentRenew).toBe(true);
 expect(manager.settings.accessTokenExpiringNotificationTimeInSeconds).toBeGreaterThanOrEqual(90);
 expect(manager.settings.redirect_uri).toBe(location.origin+'/auth/callback');
 await manager.storeUser(new User({
  access_token:'SECRET_ACCESS',
  id_token:'SECRET_ID',
  token_type:'Bearer',
  profile:{sub:'subject',iss:'https://localhost:8443/realms/ERP-demo',aud:'erp-web',exp:9999999999,iat:1},
  expires_at:9999999999
 }));
 expect((await manager.getUser())?.access_token).toBe('SECRET_ACCESS');
 expect(JSON.stringify(localStorage)).not.toContain('SECRET');
 expect(JSON.stringify(sessionStorage)).not.toContain('SECRET');
 await manager.removeUser();
 expect(await manager.getUser()).toBeNull();
});

it('bilinmeyen redirect state ile oturum oluşturmaz',async()=>{
 const manager=await auth();
 await expect(manager.signinRedirectCallback(location.origin+'/auth/callback?code=untrusted&state=unknown')).rejects.toThrow();
 expect(await manager.getUser()).toBeNull();
});
