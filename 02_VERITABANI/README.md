# Veritabanı

| Dosya | Ne yapar |
|---|---|
| `Create_Database.sql` | Boş bir SQL Server'da veritabanını oluşturur, aşağıdaki iki dosyayı sırayla çalıştırır. |
| `Database_Design_and_Scripts.sql` | 16 iş tablosunu, anahtarları, kısıtları ve indeksleri kurar. EF Core migration'larından üretilir. |
| `Sample_Data.sql` | Birkaç cari, ürün ve belgeden oluşan küçük bir örnek firma ekler. |

Bu klasörde:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i Create_Database.sql
```

Varsayılan ad `ERP_Ornek`'tir ve uygulamanın demo veritabanından (`ERP_Development`) ayrıdır. Betikler yeniden çalıştırılabilir; var olan veritabanını veya kaydı silmez. Yalnızca şema gerekiyorsa hedef veritabanını seçip ikinci dosyayı tek başına çalıştırın.

Tabloların ilişkileri [ER diyagramında](../01_DOKUMANTASYON/UML_ve_ER_Diyagramlari.pdf), şemanın sürüm geçmişi `03_BACKEND_SOURCE_CODE/ERP.DataAccess/Migrations` klasöründedir.
