import {ErrorResponse,InMemoryWebStorage,UserManager,WebStorageStateStore} from 'oidc-client-ts';

let manager:UserManager;

export async function auth(){
 if(!manager){
  const response=await fetch('/ui/config',{cache:'no-store'});
  if(!response.ok)throw new Error('Arayüz yapılandırması alınamadı.');
  const config=await response.json();
  manager=new UserManager({
   authority:config.authority,
   client_id:config.clientId,
   redirect_uri:location.origin+'/auth/callback',
   post_logout_redirect_uri:location.origin+'/',
   response_type:'code',
   scope:'openid profile',
   // Erişim anahtarı 5 dakika geçerlidir; form doldururken oturum düşmesin diye önceden yenilenir.
   // Arka plandaki sekmelerde zamanlayıcılar geciktiği için pay geniş tutulur.
   automaticSilentRenew:true,
   accessTokenExpiringNotificationTimeInSeconds:120,
   monitorSession:false,
   loadUserInfo:false,
   // Anahtarlar yalnızca bellekte durur, tarayıcı deposuna hiç yazılmaz.
   userStore:new WebStorageStateStore({store:new InMemoryWebStorage()}),
   stateStore:new WebStorageStateStore({store:sessionStorage}),
   staleStateAgeInSeconds:300,
  });
  await manager.clearStaleState();
 }
 return manager;
}

/** Oturum sürüyorsa yeni erişim anahtarını, kimlik sunucusu oturumu bitirmişse undefined döndürür. */
export async function renewAccessToken(){
 const current=await auth();
 if(!(await current.getUser())?.refresh_token)return undefined;
 try{return (await current.signinSilent())?.access_token;}
 catch(error){
  if(error instanceof ErrorResponse)return undefined;
  throw error;
 }
}
