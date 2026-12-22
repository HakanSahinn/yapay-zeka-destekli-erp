-- Boş bir sunucuda veritabanını, tabloları ve küçük bir örnek firmayı kurar.
-- Bu klasörün içinden, sqlcmd ile çalıştırılır (SSMS'te: Query > SQLCMD Mode):
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i Create_Database.sql
-- Başka bir ad için: -v DatabaseName="ERP_Baska" ekleyin ve aşağıdaki setvar satırını silin.
-- Var olan veritabanını silmez; şema ve örnek veri yeniden çalıştırılabilir.
:on error exit
:setvar DatabaseName ERP_Ornek
IF DB_ID(N'$(DatabaseName)') IS NULL CREATE DATABASE [$(DatabaseName)];
GO
USE [$(DatabaseName)];
GO
:r Database_Design_and_Scripts.sql
:r Sample_Data.sql
