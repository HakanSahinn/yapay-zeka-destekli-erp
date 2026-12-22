import {expect,it,vi} from 'vitest';
import {fireEvent,render,screen,within} from '@testing-library/react';
import {coverDays,coverText,Demand,MonthlySales,StockRunout} from './Charts';

const months=Array.from({length:12},(_,i)=>({month:`2026-${String(i+1).padStart(2,'0')}-01`,total:(i+1)*100000}));
const series=(count:number,day:number,quantity:number)=>
 Array.from({length:count},(_,i)=>({date:new Date(Date.UTC(2026,9,day+i)).toISOString().slice(0,10),quantity}));

it('stoğun yeteceği gün, mevcut stok ile günlük ortalama satıştan aşağı yuvarlanır',()=>{
 expect(coverText(coverDays(3,18),3)).toBe('1 günden az');
 expect(coverDays(100,18)).toBe(5);
 expect(coverDays(0,18)).toBe(0);
 expect(coverDays(100,0)).toBeNull();
 expect(coverDays(100,null)).toBeNull();
 expect([coverText(5),coverText(0),coverText(null),coverText(250)]).toEqual(['5 gün','Bitti','Satış yok','99+ gün']);
});
it('aylık satış grafiği on iki ayı okunabilir tabloyla birlikte verir',()=>{
 render(<MonthlySales months={months} today="2026-12-22"/>);
 expect(screen.getByRole('img',{name:'Aylık satışlar, Ocak 2026 – Aralık 2026'})).toBeInTheDocument();
 const table=screen.getByRole('table',{name:'Aylık satışlar'});
 expect(within(table).getAllByRole('row')).toHaveLength(13);
 expect(within(table).getByRole('row',{name:/Aralık 2026/})).toHaveTextContent('₺1.200.000');
});
it('sütunun üzerine gelince ayın tutarı ve kaç günlük olduğu görünür',()=>{
 const {container}=render(<MonthlySales months={months} today="2026-12-22"/>);
 const bars=container.querySelectorAll('g[data-month]');
 fireEvent.pointerMove(bars[11],{clientX:200,clientY:200});
 expect(container.querySelector('.chart-tip')).toHaveTextContent('Aralık 2026İlk 22 günSatış ₺1.200.000');
 fireEvent.pointerMove(bars[10],{clientX:200,clientY:200});
 expect(container.querySelector('.chart-tip')).not.toHaveTextContent('İlk');
 fireEvent.pointerLeave(bars[10]);
 expect(container.querySelector('.chart-tip')).toBeNull();
});
it('dar ekranda yalnızca son ayın tutarı yazılır ve grafiğin dışına taşmaz',()=>{
 const size=vi.spyOn(HTMLElement.prototype,'clientWidth','get').mockReturnValue(320);
 const {container}=render(<MonthlySales months={months} today="2026-12-22"/>);
 size.mockRestore();
 expect(container.querySelector('g[data-month="2026-11-01"]')).not.toHaveTextContent('mn');
 const label=[...container.querySelectorAll('g[data-month="2026-12-01"] text')].find(text=>text.textContent==='1,2 mn')!;
 expect(label).toHaveAttribute('text-anchor','end');
 expect(Number(label.getAttribute('x'))).toBeLessThanOrEqual(320);
});
it('stok grafiği bitiş gününü ve emniyet stoğunu yazar',()=>{
 const {container}=render(<StockRunout name="A4 kâğıt" unit="PAKET" stock={100} limit={40} average={18}
  history={Array.from({length:30},(_,i)=>390-i*10)} today="2026-12-22"/>);
 expect(screen.getByRole('img',{name:'A4 kâğıt: mevcut stok 100 paket, emniyet stoğu 40, 5 gün yeter'})).toBeInTheDocument();
 expect(container).toHaveTextContent('27 Ara: stok biter');
 expect(container).toHaveTextContent('Emniyet stoğu 40');
 expect(container).toHaveTextContent('Bugün');
});
it('satışı olmayan ürün için bitiş günü uydurulmaz',()=>{
 const {container}=render(<StockRunout name="Defter" unit="ADET" stock={100} limit={40} average={null} history={Array(30).fill(100)} today="2026-12-22"/>);
 expect(screen.getByRole('img',{name:/Defter.*son 30 günde satış yok/})).toBeInTheDocument();
 expect(container).not.toHaveTextContent('stok biter');
 expect(container.querySelector('.dashed')).toBeNull();
});
it('küçük stok grafiği eksen yazısı taşımaz',()=>{
 const {container}=render(<StockRunout small name="Defter" unit="ADET" stock={100} limit={40} average={2} history={Array(30).fill(100)} today="2026-12-22"/>);
 expect(container.querySelectorAll('text')).toHaveLength(0);
 expect(container.querySelector('.limit-line')).not.toBeNull();
});
it('tahmin grafiği gerçekleşen satış ile tahmini ayırır ve test sapmasını gösterir',()=>{
 const {container}=render(<Demand name="Toner" unit="ADET" sales={series(60,1,10)} forecast={series(30,61,12)} deviation={3.25}/>);
 expect(screen.getByRole('img',{name:'Toner: son 60 günün satışı ve 30 günlük tahmin, toplam 360 adet'})).toBeInTheDocument();
 expect(container).toHaveTextContent('Gerçekleşen satış');
 const svg=container.querySelector('svg')!;
 fireEvent.pointerMove(svg,{clientX:5000,clientY:50});
 expect(container.querySelector('.chart-tip')).toHaveTextContent('29 AraTahmin 12± 3,25 test sapması');
 fireEvent.pointerMove(svg,{clientX:0,clientY:50});
 expect(container.querySelector('.chart-tip')).toHaveTextContent('1 EkiSatış 10');
});
it('dar ekranda talep grafiğinin tarih etiketleri üst üste binmez',()=>{
 const size=vi.spyOn(HTMLElement.prototype,'clientWidth','get').mockReturnValue(300);
 const {container}=render(<Demand name="A4 kâğıt" unit="PAKET" sales={series(60,1,20)} forecast={series(30,61,22)} deviation={4}/>);
 size.mockRestore();
 const places=[...container.querySelectorAll('text[y="280"]')].map(text=>Number(text.getAttribute('x')));
 expect(places.length).toBeGreaterThan(2);
 places.slice(1).forEach((place,index)=>expect(place-places[index]).toBeGreaterThan(70));
});
