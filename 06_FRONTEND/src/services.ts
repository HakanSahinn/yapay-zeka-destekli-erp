import {requestJson,ApiError} from './api';
import {operations,type OperationArguments,type OperationId,type OperationResponses} from './generated/api-contract';

export type RequestOptions={signal?:AbortSignal;reason?:string;timeoutMs?:number};
export function operationPath<K extends OperationId>(id:K,args:OperationArguments[K]):string{
 const definition=operations[id];
 const input=args as {path?:Record<string,string>;query?:Record<string,unknown>};
 let path:string=definition.path;
 path=path.replace(/\{([^}]+)\}/g,(_,key:string)=>{
  const value=input.path?.[key];
  if(!value)throw new ApiError(400,'Kayıt kimliği zorunludur.');
  return encodeURIComponent(value);
 });
 const query=new URLSearchParams();
 for(const name of definition.query){
  const value=input.query?.[name];
  if(value!==undefined&&value!==null&&value!=='')query.set(name,String(value));
 }
 return path+(query.size?'?'+query.toString():'');
}
export function callOperation<K extends OperationId>(id:K,args:OperationArguments[K],options:RequestOptions={}):Promise<OperationResponses[K]>{
 if(options.reason!==undefined&&options.reason.length>500)
  return Promise.reject(new ApiError(400,'İşlem gerekçesi en fazla 500 karakterdir.'));
 const definition=operations[id];const body=(args as {body?:unknown}).body;
 return requestJson<OperationResponses[K]>(operationPath(id,args),{
  method:definition.method,signal:options.signal,body:body===undefined?undefined:JSON.stringify(body),
  headers:!options.reason?undefined:/^[\x20-\x7e]+$/.test(options.reason)
   ?{'X-Change-Reason':options.reason}:{'X-Change-Reason-Encoded':encodeURIComponent(options.reason)}
 },definition.authenticated,options.timeoutMs).then(result=>{
  if(definition.method!=='GET'&&!id.startsWith('suggest')&&typeof window!=='undefined')
   window.dispatchEvent(new Event('erp-data-changed'));
  return result;
 });
}
type Client={
 [K in OperationId]:{} extends OperationArguments[K]
  ?(args?:OperationArguments[K],options?:RequestOptions)=>Promise<OperationResponses[K]>
  :(args:OperationArguments[K],options?:RequestOptions)=>Promise<OperationResponses[K]>
};
export const erp=Object.fromEntries(Object.keys(operations).map(id=>
 [id,(args={},options={})=>callOperation(id as OperationId,args as OperationArguments[OperationId],options)])) as unknown as Client;
export type {Schemas,OperationArguments,OperationId,OperationResponses} from './generated/api-contract';
