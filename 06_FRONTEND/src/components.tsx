import {useEffect,useRef,useState,type ReactNode} from 'react';
import {X} from 'lucide-react';
import {Badge as Pill,type BadgeTone} from '@/components/ui/badge';
import {Button} from '@/components/ui/button';
import {Sheet,SheetContent,SheetDescription,SheetFooter,SheetHeader,SheetTitle} from '@/components/ui/sheet';
import {callOperation,type OperationArguments,type OperationId,type OperationResponses} from './services';
import {LoadingRows,WorkbenchNotice} from './Workbench';

export function useEndpoint<K extends OperationId>(operation:K,args:OperationArguments[K],revision=0,enabled=true){
 const [state,set]=useState<{data?:OperationResponses[K];error?:string;loading:boolean}>({loading:true});const [retry,setRetry]=useState(0);
 const key=JSON.stringify([operation,args]);
 useEffect(()=>{
  if(!enabled){set({loading:false});return;}
  const controller=new AbortController();
  const [id,input]=JSON.parse(key) as [K,OperationArguments[K]];
  set({loading:true});
  callOperation(id,input,{signal:controller.signal}).then(data=>{if(!controller.signal.aborted)set({data,loading:false});}).catch(error=>{
   if(!controller.signal.aborted)set({error:error instanceof Error?error.message:'İşlem tamamlanamadı.',loading:false});
  });
  return()=>controller.abort();
 },[
  key,
  revision,
  retry,
  enabled
 ]);
 return {...state,reload:()=>setRetry(value=>value+1)};
}

export function useAction(){
 const [busy,setBusy]=useState(false),[error,setError]=useState('');
 const lock=useRef(false);
 async function run(action:()=>Promise<void>){
  if(lock.current)return;
  lock.current=true;
  setBusy(true);
  setError('');
  try{await action();}catch(e){setError(e instanceof Error?e.message:'İşlem tamamlanamadı.');}finally{lock.current=false;setBusy(false);}
 }
 return{busy,error,run};
}

/** Bir isteğin yükleniyor, hata ve sonuç durumlarını aynı yerde gösterir. */
export function Result({state,children}:{state:{loading:boolean;error?:string;reload:()=>void};children:ReactNode}){
 if(state.loading)return <LoadingRows/>;
 if(state.error)return <div className="p-5"><WorkbenchNotice error message={state.error} retry={state.reload}/></div>;
 return <>{children}</>;
}

const documentStates:Record<number,[string,BadgeTone]>={1:['Taslak','warn'],2:['Onaylı','good'],3:['İptal','neutral']};
export function Badge({status}:{status:number}){
 const [label,tone]=documentStates[status]??['Bilinmiyor','neutral'];
 return <Pill variant={tone} className="badge">{label}</Pill>;
}

/** Geniş belgeler için tarayıcının kendi iletişim kutusu. */
export function Dialog({title,close,children}:{title:string;close:()=>void;children:ReactNode}){
 const ref=useRef<HTMLDialogElement>(null);
 useEffect(()=>{const d=ref.current!;d.showModal();return()=>d.close();},[]);
 return <dialog ref={ref} onCancel={e=>{e.preventDefault();close();}} aria-labelledby="dialog-title">
  <div className="dialog-head">
   <h2 id="dialog-title">{title}</h2>
   <button type="button" className="icon-button" onClick={close} aria-label="Pencereyi kapat"><X size={18} aria-hidden/></button>
  </div>
  <div className="dialog-body">{children}</div>
 </dialog>;
}

/** Kısa formlar ve onaylar için yan panel; işlem sürerken kapanmaz, kapanınca odak eski yerine döner. */
export function Editor({title,description,close,action,submit,submitLabel,busyLabel='İşleniyor…',danger=false,children,reload}:{
 title:string;description:string;close:()=>void;action:ReturnType<typeof useAction>;submit?:(form:HTMLFormElement)=>void;
 submitLabel?:string;busyLabel?:string;danger?:boolean;children?:ReactNode;reload?:()=>void;
}){
 const opener=useRef(document.activeElement);
 return <Sheet open onOpenChange={open=>{if(!open&&!action.busy)close();}}>
  <SheetContent showCloseButton={false} className="sm:max-w-xl"
   onCloseAutoFocus={event=>{
    if(opener.current instanceof HTMLElement&&opener.current.isConnected){event.preventDefault();opener.current.focus();}
   }}
   onEscapeKeyDown={event=>{if(action.busy)event.preventDefault();}}
   onInteractOutside={event=>{if(action.busy)event.preventDefault();}}>
   <SheetHeader><SheetTitle>{title}</SheetTitle><SheetDescription>{description}</SheetDescription></SheetHeader>
   <form className="flex min-h-0 flex-1 flex-col" onSubmit={event=>{event.preventDefault();if(!action.busy)submit?.(event.currentTarget);}}>
    <div className="min-h-0 flex-1 overflow-y-auto p-5">
     {action.error&&<WorkbenchNotice message={action.error} error/>}
     <fieldset disabled={action.busy} className="space-y-5">{children}</fieldset>
    </div>
    <SheetFooter>
     {action.error&&reload&&<Button type="button" variant="outline" disabled={action.busy} onClick={reload}>Belgeyi yenile</Button>}
     <Button type="button" variant="outline" disabled={action.busy} onClick={close}>{submitLabel?'Vazgeç':'Kapat'}</Button>
     {submitLabel&&<Button type="submit" variant={danger?'destructive':'default'} disabled={action.busy}>
      {action.busy?busyLabel:submitLabel}
     </Button>}
    </SheetFooter>
   </form>
   <button type="button" className="icon-button absolute! top-3 right-3" aria-label="Pencereyi kapat" disabled={action.busy} onClick={close}>
    <X size={18} aria-hidden/>
   </button>
  </SheetContent>
 </Sheet>;
}
