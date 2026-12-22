import {businessDay,formatInstant} from './business-day';
import {erp,type Schemas} from './services';

export type OrderStatus='Tamamlandı'|'Beklemede'|'Gecikti'|'İptal';
export type DashboardOrder={
 id:string;
 number:string;
 company:string;
 description:string;
 date:string;
 amount:number;
 status:OrderStatus
};
export type DashboardData={
 orders:DashboardOrder[];
 total:number;
 revenue:number;
 activeOrders:number;
 criticalStock:number;
 overdueOrders:number;
 orderCounts:Schemas['DashboardOrderCounts'];
 monthlySales:Schemas['MonthlySale'][];
 overdueReceivables:Schemas['OverdueTotal'];
 overduePayables:Schemas['OverdueTotal']
};
const examples:[string,string,number,OrderStatus][]=[
 ['Atlas Endüstri A.Ş.','Endüstriyel ekipman',84500,'Tamamlandı'],
 ['Nova Teknoloji','Elektronik bileşen',32750,'Beklemede'],
 ['Marmara Lojistik','Depo ve ambalaj',18900,'Gecikti'],
 ['Teknik Metal Sanayi','Hammadde tedariği',126400,'Tamamlandı'],
 ['Eksen Otomasyon','Otomasyon ekipmanı',56800,'Beklemede'],
 ['Aras Yapı Malzemeleri','Yapı ve bağlantı elemanı',24350,'Tamamlandı'],
 ['Kuzey Makine','Üretim yedek parçası',67200,'Gecikti'],
 ['Delta Ambalaj','Paketleme malzemesi',14500,'Beklemede'],
 ['Vera Elektrik','Elektrik ekipmanı',41900,'Tamamlandı'],
 ['Anka Kimya','Üretim sarf malzemesi',28950,'Beklemede'],
 ['Kent Endüstri','İş güvenliği ekipmanı',36700,'Tamamlandı'],
 ['Meridyen Tekstil','Teknik tekstil',52800,'Tamamlandı'],
 ['Atlas Endüstri A.Ş.','Bakım sarf malzemesi',17600,'Beklemede'],
 ['Nova Teknoloji','Sensör ve kontrol',94200,'Gecikti'],
 ['Teknik Metal Sanayi','Çelik bağlantı elemanı',48300,'Tamamlandı'],
 ['Eksen Otomasyon','Kontrol panosu',73500,'Beklemede'],
];
const exampleCount=(status:OrderStatus)=>examples.filter(row=>row[3]===status).length;
/** Yalnızca /design önizlemesinde gösterilen örnek panel. */
export const demoDay='2026-11-24';
export const demoData:DashboardData={
 revenue:1248560,activeOrders:38,criticalStock:3,overdueOrders:exampleCount('Gecikti'),total:examples.length,
 orderCounts:{
  completed:exampleCount('Tamamlandı'),
  pending:exampleCount('Beklemede'),
  critical:exampleCount('Gecikti'),
  cancelled:exampleCount('İptal')
 },
 monthlySales:[1090,985,1012,1143,1204,1180,1096,1021,1267,1318,1402,1248.56].map((total,index)=>
  ({month:new Date(Date.UTC(2025,11+index,1)).toISOString().slice(0,10),total:total*1000})),
 overdueReceivables:{count:2,total:41200},
 overduePayables:{count:1,total:18900},
 orders:examples.map(([company,description,amount,status],index)=>({
  id:`demo-${index}`,
  number:`SIP-2026-${1842-index}`,
  company,description,amount,status,
  date:`2026-11-${24-Math.floor(index/3)}`
 }))
};
export function orderStatus(order:Schemas['OrderView'],now=Date.now()):OrderStatus{
 if(order.status===3)return 'İptal';
 if(order.status===1)return 'Beklemede';
 if(order.items.every(item=>item.remainingQuantity<=0))return 'Tamamlandı';
 // Beklenen gün bitmeden sipariş gecikmiş sayılmaz.
 return businessDay(order.expectedAt)<businessDay(now)?'Gecikti':'Beklemede';
}
const statusLabels={completed:'Tamamlandı',pending:'Beklemede',critical:'Gecikti',cancelled:'İptal'} as const;
export function dashboardData(dashboard:Schemas['DashboardView']):DashboardData{
 return {
  revenue:dashboard.monthlyRevenue,
  activeOrders:dashboard.activeOrders,
  criticalStock:dashboard.criticalStock,
  overdueOrders:dashboard.overdueOrders,
  orderCounts:dashboard.orderCounts,
  monthlySales:dashboard.monthlySales,
  overdueReceivables:dashboard.overdueReceivables,
  overduePayables:dashboard.overduePayables,
  total:dashboard.orders.totalCount,
  orders:dashboard.orders.items.map(order=>({
   id:order.id,number:order.number,company:order.accountName,description:order.itemCount+' kalem',
   date:order.expectedAt,amount:order.amount,status:statusLabels[order.status]
  }))
 };
}
export async function loadDashboard(signal:AbortSignal):Promise<DashboardData>{
 return dashboardData(await erp.getDashboard({},{signal}));
}
/** Elektronik tablonun formül sanacağı metnin önüne kesme işareti koyar; metnin kendisi değişmez. */
export const csvCell=(value:string|number)=>'"'+String(value).replace(/^[=+@\-\t\r]/,"'$&").replaceAll('"','""')+'"';
export const currency=(value:number)=>
 new Intl.NumberFormat('tr-TR',{style:'currency',currency:'TRY',maximumFractionDigits:0}).format(value);
export const shortDate=(value:string)=>formatInstant(value,{day:'2-digit',month:'short',year:'numeric'});
