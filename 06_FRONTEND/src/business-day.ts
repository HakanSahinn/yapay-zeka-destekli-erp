/**
 * İş günü her zaman Türkiye saatine göre belirlenir. Böylece tarayıcının saat dilimi
 * ne olursa olsun 1 Aralık tarihli bir belge 30 Kasım'a kaymaz. Sunucudaki karşılığı
 * ERP.Business/BusinessCalendar.cs dosyasıdır; ikisi aynı kuralı uygulamalıdır.
 */
const timeZone='Europe/Istanbul';
const offsetFormat=new Intl.DateTimeFormat('en',{timeZone,timeZoneName:'longOffset'});
type Instant=string|number|Date;

const dayFormat=new Intl.DateTimeFormat('sv-SE',{timeZone});
const dateTimeFormat=new Intl.DateTimeFormat('sv-SE',{timeZone,dateStyle:'short',timeStyle:'medium'});

/** Verilen anın Türkiye'deki günü: "2026-12-01". */
export const businessDay=(value:Instant=Date.now())=>dayFormat.format(new Date(value));

/** datetime-local girişine yazılacak Türkiye saati: "2026-12-01T09:30:00". */
export const businessDateTime=(value:Instant=Date.now())=>dateTimeFormat.format(new Date(value)).replace(' ','T');

/** datetime-local girişinden okunan Türkiye saatinin karşılık geldiği an. */
export const instantOf=(local:string)=>{
 const wall=new Date(local+'Z');
 if(!Number.isFinite(wall.getTime()))throw new RangeError('Tarih veya saat geçersiz.');
 // Geçiş gününde iki olası ofsetten geçerli olanı, tekrarlanan saatte son anı kullanır.
 for(const delta of [86400000,-86400000]){
  const offset=offsetFormat.formatToParts(+wall+delta).find(part=>part.type==='timeZoneName')?.value.slice(3);
  if(!offset)continue;
  const instant=new Date(local+offset);
  if(businessDateTime(instant)===wall.toISOString().slice(0,19))return instant.toISOString();
 }
 throw new RangeError('Bu saat Türkiye saat diliminde geçerli değildir.');
};

/** Seçilen günün Türkiye'deki başlangıcı. */
export const startOfDay=(day:string)=>instantOf(day+'T00:00:00');

/** Ekranda gösterilen tarih veya saat, Türkiye saatine göre. */
export const formatInstant=(value:Instant,options:Intl.DateTimeFormatOptions)=>
 new Intl.DateTimeFormat('tr-TR',{...options,timeZone}).format(new Date(value));

const dayMs=86_400_000;

/** "2026-12-22" biçimindeki güne gün ekler; saat dilimi hesaba girmez. */
export const addDays=(day:string,count:number)=>new Date(Date.parse(day)+count*dayMs).toISOString().slice(0,10);

/** İki iş günü arasındaki gün farkı. */
export const daysBetween=(from:string,to:string)=>Math.round((Date.parse(to)-Date.parse(from))/dayMs);

/** Saat taşımayan bir günün ekrandaki yazımı. */
export const formatDay=(day:string,options:Intl.DateTimeFormatOptions={day:'numeric',month:'short'})=>
 new Intl.DateTimeFormat('tr-TR',{...options,timeZone:'UTC'}).format(new Date(day));
