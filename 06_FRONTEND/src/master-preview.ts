import type {Card,Overview,Statement} from './types';
import {range} from './api';

const daily:Record<string,number>={'STK-1001':3,'STK-1002':22,'STK-1003':0.6,'STK-1004':41,'STK-1005':4,'STK-1006':1.5,'STK-1007':2.4};
const productCards:Card[]=[
 {id:'demo-product-1',code:'STK-1001',name:'Endüstriyel kontrol modülü',unit:'ADET',criticalStock:20,currentStock:12,rowVersion:'PREVIEW'},
 {
  id:'demo-product-2',
  code:'STK-1002',
  name:'Paslanmaz bağlantı elemanı',
  unit:'ADET',
  criticalStock:150,
  currentStock:840,
  rowVersion:'PREVIEW'
 },
 {id:'demo-product-3',code:'STK-1003',name:'Hidrolik bağlantı seti',unit:'TAKIM',criticalStock:15,currentStock:8,rowVersion:'PREVIEW'},
 {id:'demo-product-4',code:'STK-1004',name:'Teknik ambalaj filmi',unit:'METRE',criticalStock:200,currentStock:1250,rowVersion:'PREVIEW'},
 {id:'demo-product-5',code:'STK-1005',name:'Üretim bakım yağı',unit:'LİTRE',criticalStock:50,currentStock:172.5,rowVersion:'PREVIEW'},
 {id:'demo-product-6',code:'STK-1006',name:'Optik konum sensörü',unit:'ADET',criticalStock:10,currentStock:0,rowVersion:'PREVIEW'},
 {id:'demo-product-7',code:'STK-1007',name:'Yüksek dayanımlı rulman',unit:'ADET',criticalStock:30,currentStock:96,rowVersion:'PREVIEW'},
 {
  id:'demo-product-8',
  code:'STK-1008',
  name:'Elektrik pano bağlantı kablosu',
  unit:'METRE',
  criticalStock:100,
  currentStock:487.25,
  rowVersion:'PREVIEW'
 },
];
export const previewProducts=productCards.map(card=>{
 const averageDailySales=daily[card.code]??null;
 return {...card,averageDailySales,dailyStock:Array.from({length:30},(_,index)=>card.currentStock!+(averageDailySales??0)*(29-index))};
});
export const previewAccounts:Card[]=[
 {id:'demo-account-1',code:'CAR-1001',name:'Atlas Endüstri A.Ş.',type:1,phone:'0212 555 01 01',currentBalance:84500,rowVersion:'PREVIEW'},
 {id:'demo-account-2',code:'CAR-1002',name:'Nova Teknoloji',type:1,phone:'0216 555 01 02',currentBalance:32750,rowVersion:'PREVIEW'},
 {id:'demo-account-3',code:'CAR-1003',name:'Marmara Lojistik',type:2,phone:'0262 555 01 03',currentBalance:-18900,rowVersion:'PREVIEW'},
 {id:'demo-account-4',code:'CAR-1004',name:'Teknik Metal Sanayi',type:2,phone:'0224 555 01 04',currentBalance:-126400,rowVersion:'PREVIEW'},
 {id:'demo-account-5',code:'CAR-1005',name:'Eksen Otomasyon',type:3,phone:'0232 555 01 05',currentBalance:56800,rowVersion:'PREVIEW'},
 {id:'demo-account-6',code:'CAR-1006',name:'Aras Yapı Malzemeleri',type:1,phone:'0312 555 01 06',currentBalance:0,rowVersion:'PREVIEW'},
];
export const previewOverview:Overview={
 productCount:previewProducts.length,
 accountCount:previewAccounts.length,
 criticalProductCount:previewProducts.filter(p=>p.currentStock!<=p.criticalStock!).length,
 receivables:previewAccounts.reduce((sum,a)=>sum+Math.max(0,a.currentBalance!),0),
 payables:previewAccounts.reduce((sum,a)=>sum+Math.max(0,-a.currentBalance!),0),
 draftInvoiceCount:4,
 postedInvoiceCount:0,
 cancelledInvoiceCount:0,
 postedSalesTotal:0,
 postedPurchasesTotal:0
};
export function previewCards(kind:'products'|'accounts',search:string,sort:string,desc:boolean,critical:boolean|undefined,page:number,size:number){
 const rows=(kind==='products'?previewProducts:previewAccounts).filter(c=>
  `${c.code} ${c.name}`.toLocaleLowerCase('tr-TR').includes(search.toLocaleLowerCase('tr-TR'))
   &&(critical===undefined||(c.currentStock!<=c.criticalStock!)===critical));
 const coverage=(card:Card)=>card.averageDailySales?card.currentStock!/card.averageDailySales:Infinity;
 rows.sort((a,b)=>{
  if(sort==='coverage')return coverage(a)===coverage(b)?a.code.localeCompare(b.code):coverage(a)-coverage(b);
  const comparison=sort==='name'
   ?a.name.localeCompare(b.name,'tr')
   :sort==='stock'
    ?a.currentStock!-b.currentStock!
    :sort==='criticalStock'
     ?a.criticalStock!-b.criticalStock!
     :sort==='balance'?a.currentBalance!-b.currentBalance!:a.code.localeCompare(b.code);
  return desc?-comparison:comparison;
 });
 return {items:rows.slice((page-1)*size,page*size),page,pageSize:size,totalCount:rows.length};
}
export function previewStatement(card:Card,product:boolean,from:string,to:string,page:number):Statement{
 const amounts=product?[25,-8,10,-5,3,-25]:[12000,-3500,8400,-1200,5000,-12000];
 const bounds=range(from,to);
 const rows=amounts.map((delta,i)=>
  ({
   id:`preview-movement-${i}`,
   sourceType:(product
    ?(i%2===0?'GoodsReceipt':'Invoice')
    :(i%2===0?'Invoice':'CashTransaction')) as 'Invoice'|'GoodsReceipt'|'CashTransaction',
   sourceId:`preview-source-${i}`,
   sourceNumber:`${product&&i%2===0?'MK':!product&&i%2===1?'TH':'FAT'}-2026-${1000+i}`,
   occurredAt:`2026-11-${10+i*2}T10:00:00Z`,
   delta,
   reversalOfId:i===5?'preview-original':null
  }));
 rows[5]={...rows[0],id:'preview-movement-5',occurredAt:rows[5].occurredAt,delta:-rows[0].delta,reversalOfId:rows[0].id};
 const start=product?card.currentStock!:card.currentBalance!;
 const opening=start-amounts.reduce((s,v)=>s+v,0)+rows.filter(r=>bounds.from&&r.occurredAt<bounds.from).reduce((s,r)=>s+r.delta,0);
 const selected=rows.filter(r=>(!bounds.from||r.occurredAt>=bounds.from)&&(!bounds.to||r.occurredAt<bounds.to));
 const change=selected.reduce((s,r)=>s+r.delta,0);
 return {
  entityId:card.id,
  from:bounds.from||null,
  to:bounds.to||null,
  opening,
  change,
  closing:opening+change,
  movements:{items:selected.slice((page-1)*20,page*20),page,pageSize:20,totalCount:selected.length}
 } as Statement;
}

