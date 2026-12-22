"""Local demo backup and disposable restore drill. Never restores over an existing database."""
import argparse
from contextlib import closing
from datetime import datetime, timezone
import hashlib
import json
from decimal import Decimal
from pathlib import Path
import re
import subprocess
from uuid import uuid4
import pyodbc

ROOT=Path(__file__).resolve().parents[1]
SQL=r'(localdb)\MSSQLLocalDB'
SOURCE='ERP_Development'
BASE=f'Driver={{ODBC Driver 18 for SQL Server}};Server={SQL};Trusted_Connection=yes;Encrypt=yes;TrustServerCertificate=yes;'
def quote(value):return "N'"+str(value).replace("'","''")+"'"
def run(database,sql):
    subprocess.run(['sqlcmd','-S',SQL,'-E','-b','-d',database,'-Q',sql],check=True,capture_output=True,text=True,timeout=180)
def backup():
    directory=ROOT/'.local/backups'/('automatic-'+datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S')+'-'+uuid4().hex[:8])
    directory.mkdir(parents=True,exist_ok=False)
    path=directory/(SOURCE+'.bak')
    run('master',f'BACKUP DATABASE [{SOURCE}] TO DISK={quote(path)} WITH COPY_ONLY,CHECKSUM; RESTORE VERIFYONLY FROM DISK={quote(path)} WITH CHECKSUM;')
    metadata={'source':SOURCE,'createdAtUtc':datetime.now(timezone.utc).isoformat(),'backup':str(path),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'checksumVerified':True}
    (directory/'backup.json').write_text(json.dumps(metadata,indent=2),encoding='utf-8')
    return path
def inspect(database):
    with closing(pyodbc.connect(BASE+'Database='+database+';',autocommit=True,timeout=10)) as conn:
        conn.timeout=180
        cur=conn.execute('DBCC CHECKDB WITH NO_INFOMSGS, ALL_ERRORMSGS, TABLERESULTS, MAXDOP=1')
        while True:
            if cur.description and cur.fetchall():raise AssertionError('DBCC CHECKDB findings')
            if not cur.nextset():break
        cur=conn.execute('DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS')
        while True:
            if cur.description and cur.fetchall():raise AssertionError('Constraint findings')
            if not cur.nextset():break
        for card,ledger,key,value,delta in [('Products','StockMovements','ProductId','CurrentStock','Quantity'),('Accounts','AccountMovements','AccountId','CurrentBalance','Amount')]:
            count=conn.execute(f'SELECT COUNT(*) FROM [{card}] p WHERE p.[{value}]<>COALESCE((SELECT SUM(l.[{delta}]) FROM [{ledger}] l WHERE l.TenantId=p.TenantId AND l.[{key}]=p.Id),0)').fetchone()[0]
            if count:raise AssertionError('Ledger mismatch in '+card)
        tables=[row[0] for row in conn.execute("SELECT name FROM sys.tables WHERE name<>'__EFMigrationsHistory' ORDER BY name").fetchall()]
        return {t:conn.execute('SELECT COUNT(*) FROM ['+t+']').fetchone()[0] for t in tables}
def snapshot(database,columns=None):
    with closing(pyodbc.connect(BASE+'Database='+database+';',autocommit=True)) as c:
        if columns is None:
            columns={}
            for table,column,kind in c.execute("SELECT TABLE_NAME,COLUMN_NAME,DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='dbo' AND TABLE_NAME<>'__EFMigrationsHistory' ORDER BY TABLE_NAME,ORDINAL_POSITION").fetchall():columns.setdefault(table,[]).append((column,kind))
        hashes={}
        for table,fields in columns.items():
            selected=','.join(f'CONVERT(nvarchar(50),[{name}],127)' if kind=='datetimeoffset' else '['+name+']' for name,kind in fields)
            rows=[list(row) for row in c.execute(f'SELECT {selected} FROM [{table}] ORDER BY Id').fetchall()]
            data=json.dumps(rows,default=lambda value: value.hex() if isinstance(value,bytes) else str(value),separators=(',',':'))
            hashes[table]={'count':len(rows),'sha256':hashlib.sha256(data.encode()).hexdigest()}
        return columns,hashes
def restore_drill(path,migration_script=None):
    path=path.resolve(strict=True)
    if not path.is_relative_to((ROOT/'.local/backups').resolve()) or path.suffix!='.bak':raise ValueError('Only this project backup directory is accepted')
    manifest=json.loads((path.parent/'backup.json').read_text(encoding='utf-8'))
    if manifest['sha256']!=hashlib.sha256(path.read_bytes()).hexdigest():raise ValueError('Backup SHA mismatch')
    target='ERP_Restore_Test_'+uuid4().hex
    assert re.fullmatch(r'ERP_Restore_Test_[a-f0-9]{32}',target)
    folder=ROOT/'.local/restores'/target;folder.mkdir(parents=True,exist_ok=False)
    created=False
    evidence={'source':SOURCE,'target':target,'backup':str(path),'passed':False,'removed':False,'startedAtUtc':datetime.now(timezone.utc).isoformat()}
    try:
        with closing(pyodbc.connect(BASE+'Database=master;',autocommit=True)) as c:
            if c.execute('SELECT DB_ID(?)',target).fetchone()[0] is not None:raise ValueError('Restore target already exists')
            files=c.execute(f'RESTORE FILELISTONLY FROM DISK={quote(path)}').fetchall()
        if any(row[2] not in ('D','L') for row in files):raise ValueError('Unsupported backup file type')
        moves=[f'MOVE {quote(row[0])} TO {quote(folder/(str(index)+(".ldf" if row[2]=="L" else ".mdf")))}' for index,row in enumerate(files)]
        created=True
        run('master',f'RESTORE DATABASE [{target}] FROM DISK={quote(path)} WITH CHECKSUM,'+','.join(moves)+';')
        evidence['tableCounts']=inspect(target)
        if migration_script:
            columns,before=snapshot(target)
            subprocess.run(['sqlcmd','-S',SQL,'-E','-b','-d',target,'-i',str(migration_script.resolve(strict=True))],check=True,capture_output=True,text=True,timeout=180)
            _,after=snapshot(target,columns)
            if before!=after:raise AssertionError('Migration changed existing row values')
            evidence['migrationRehearsal']=True;evidence['existingRowsPreserved']=True;evidence['afterMigrationCounts']=inspect(target)
        evidence['passed']=True
    finally:
        if created:
            run('master',f"IF DB_ID(N'{target}') IS NOT NULL BEGIN ALTER DATABASE [{target}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{target}]; END")
            with closing(pyodbc.connect(BASE+'Database=master;',autocommit=True)) as c:evidence['removed']=c.execute('SELECT DB_ID(?)',target).fetchone()[0] is None
        evidence['finishedAtUtc']=datetime.now(timezone.utc).isoformat()
        (folder/'result.json').write_text(json.dumps(evidence,indent=2),encoding='utf-8')
        if created and not evidence['removed']:raise RuntimeError('Restore drill DB could not be removed')
    return evidence
def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('action',choices=['backup','drill']);p.add_argument('--backup',type=Path);a=p.parse_args()
    path=a.backup if a.backup else backup()
    if a.action=='drill':print(json.dumps(restore_drill(path),indent=2))
    else:print('Verified local backup: '+str(path))
if __name__=='__main__':main()

