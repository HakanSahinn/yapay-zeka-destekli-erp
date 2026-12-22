import {expect,it} from 'vitest';
import {businessDay,businessDateTime,instantOf,startOfDay} from './business-day';
import {range,date} from './api';
import {orderStatus,shortDate} from './dashboard-data';

it('geçmiş kış saatini ve yaz saati geçişini Türkiye takvimine göre çözer',()=>{
 expect(instantOf('2015-01-10T00:30')).toBe('2015-01-09T22:30:00.000Z');
 expect(instantOf('2015-07-10T00:30')).toBe('2015-07-09T21:30:00.000Z');
 expect(()=>instantOf('2015-03-29T03:30')).toThrow(RangeError);
});

it('gün başlangıcı Türkiye saatine göredir',()=>{
 expect(startOfDay('2026-12-01')).toBe('2026-11-30T21:00:00.000Z');
 expect(businessDay('2026-11-30T21:00:00Z')).toBe('2026-12-01');
 expect(businessDay('2026-11-30T20:59:59Z')).toBe('2026-11-30');
});

it('tarih ve saat girişi kayıpsız geri okunur',()=>{
 expect(businessDateTime('2026-11-30T21:30:15Z')).toBe('2026-12-01T00:30:15');
 expect(instantOf('2026-12-01T00:30:15')).toBe('2026-11-30T21:30:15.000Z');
});

it('ekstre aralığı Türkiye gününün sınırlarını kullanır',()=>{
 expect(range('2026-12-01','2026-12-02')).toEqual({from:'2026-11-30T21:00:00.000Z',to:'2026-12-01T21:00:00.000Z'});
});

it('ekranlar kaydedilen günü bir gün geri göstermez',()=>{
 expect(shortDate('2026-11-30T21:00:00Z')).toContain('01');
 expect(date('2026-11-30T21:00:00Z')).toMatch(/^1 /);
 expect(date('2026-12-20')).toMatch(/^20 /);
});

it('bugün beklenen sipariş gecikmiş sayılmaz, dün beklenen sayılır',()=>{
 const now=Date.parse('2026-12-22T12:00:00Z');
 const order=(expectedAt:string)=>({status:2,expectedAt,items:[{remainingQuantity:1}]}) as never;
 expect(orderStatus(order(startOfDay('2026-12-22')),now)).toBe('Beklemede');
 expect(orderStatus(order(startOfDay('2026-12-21')),now)).toBe('Gecikti');
});
